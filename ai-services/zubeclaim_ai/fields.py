"""Finds values in the text of a document. It copies what is written and never guesses: anything else is "NotFound"."""

import re
from dataclasses import dataclass
from datetime import date, datetime
from decimal import Decimal, InvalidOperation

READER_VERSION = "reader-1"
LONGEST_QUOTE = 200
LEAST_CONFIDENCE = 0.6  # a doubtful word is reported as unclear, because a wrong value is worse than none


@dataclass(frozen=True)
class Line:
    page: int
    text: str
    confidence: float  # 1.0 for text stored in the file, otherwise that of the least certain word in the line


LABELS = {
    "ClinicName": r"clinic|hospital|provider|facility|issued by",
    "MemberNumber": r"member(?:ship)? (?:number|no\.?|id)|patient id|insurance (?:number|no\.?)|enrollee (?:number|no\.?|id)",
    "ServiceDate": r"(?:service|visit|treatment) date|date of (?:service|visit|treatment)|date seen",
    "Total": r"total(?: amount)?(?: due)?|amount due|grand total|total charge",
}
AMOUNT = r"(?:NGN|N|₦)?\s?(\d{1,3}(?:,\d{3})+(?:\.\d{2})?|\d+(?:\.\d{2})?)"
ITEM = re.compile(rf"^([A-Z][A-Z0-9-]{{2,29}})\s+(\S.*?)\s+(\d{{1,4}})\s+{AMOUNT}\s+{AMOUNT}$")
DATE_FORMATS = ("%Y-%m-%d", "%d/%m/%Y", "%d-%m-%Y", "%d %B %Y", "%d %b %Y", "%B %d, %Y")  # day first, as in Nigeria


def _amount(text: str) -> str | None:
    match = re.fullmatch(AMOUNT, text.strip())
    if not match:
        return None
    try:
        return f"{Decimal(match.group(1).replace(',', '')):.2f}"
    except InvalidOperation:
        return None


def _date(text: str) -> str | None:
    for pattern in DATE_FORMATS:
        try:
            found: date = datetime.strptime(text.strip(), pattern).date()  # noqa: DTZ007 (a calendar day has no time zone)
        except ValueError:
            continue
        return found.isoformat() if 1900 <= found.year <= 2200 else None
    return None


def _name(text: str) -> str | None:
    value = " ".join(text.split())
    return value if 2 <= len(value) <= 200 and any(c.isalpha() for c in value) else None


def _number(text: str) -> str | None:
    value = re.sub(r"\s+", "", text.upper())
    return value if re.fullmatch(r"[A-Z0-9][A-Z0-9-]{3,39}", value) and any(c.isdigit() for c in value) else None


READ = {"ClinicName": _name, "MemberNumber": _number, "ServiceDate": _date, "Total": _amount}


def _found(name: str, value: str, line: Line) -> dict:
    return {"name": name, "status": "Found", "value": value, "page": line.page,
            "quote": line.text[:LONGEST_QUOTE], "confidence": round(line.confidence, 2)}


def find_fields(lines: list[Line]) -> list[dict]:
    result = []
    for name, labels in LABELS.items():
        pattern = re.compile(rf"^(?:{labels})\s*(?::|\s{{2,}}|\s-\s)\s*(\S.*)$", re.IGNORECASE)
        found: dict[str, Line] = {}
        for line in lines:
            match = pattern.match(line.text)
            value = READ[name](match.group(1)) if match else None
            if value is not None:
                found.setdefault(value, line)
        if len(found) == 1 and next(iter(found.values())).confidence >= LEAST_CONFIDENCE:
            value, line = next(iter(found.items()))
            result.append(_found(name, value, line))
        else:
            # Two different totals in one document: we do not choose, a person must look.
            result.append({"name": name, "status": "Unclear" if found else "NotFound",
                           "value": None, "page": None, "quote": None, "confidence": None})
    return result


def find_items(lines: list[Line]) -> list[dict]:
    items = []
    for line in lines:
        match = ITEM.match(line.text)
        if match and line.confidence >= LEAST_CONFIDENCE and len(items) < 50:
            items.append({"code": match.group(1), "description": match.group(2)[:200], "quantity": int(match.group(3)),
                          "amount": _amount(match.group(5)), "page": line.page, "quote": line.text[:LONGEST_QUOTE],
                          "confidence": round(line.confidence, 2)})
    return items
