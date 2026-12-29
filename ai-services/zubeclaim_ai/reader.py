"""Reads one document from standard input and writes JSON. Always started as a separate process with hard limits,
so a hostile file can at most end its own process."""

import csv
import io
import json
import logging
import resource
import subprocess
import sys

from .fields import READER_VERSION, Line, find_fields, find_items

MOST_PAGES = 50
MOST_PIXELS = 12_000_000
MOST_LINES = 5_000
LONGEST_LINE = 400
SCALE = 200 / 72  # 200 dots per inch is enough for printed text


class Refused(Exception):
    """The document cannot be read. The reason is one fixed word, never text from the file."""


def set_limits() -> None:
    for kind, value in ((resource.RLIMIT_AS, 900 * 2**20), (resource.RLIMIT_CPU, 90), (resource.RLIMIT_FSIZE, 40 * 2**20),
                        (resource.RLIMIT_NOFILE, 64), (resource.RLIMIT_CORE, 0)):
        resource.setrlimit(kind, (value, value))


def _clean(text: str) -> str:
    return "".join(c if c.isprintable() else " " for c in text).strip()[:LONGEST_LINE]


def _read_image(image, page: int) -> list[Line]:
    from PIL import ImageFilter, ImageOps

    picture = io.BytesIO()
    grey = ImageOps.autocontrast(image.convert("L").filter(ImageFilter.MedianFilter(3)), cutoff=1)  # removes the dust of a scan
    grey.save(picture, "PNG")
    answer = subprocess.run(  # noqa: S603 (fixed program and arguments; the picture goes through standard input)
        ["/usr/bin/tesseract", "stdin", "stdout", "-l", "eng", "--psm", "6", "tsv"],
        input=picture.getvalue(), capture_output=True, timeout=60, check=False)
    if answer.returncode != 0:
        raise Refused("Unreadable")
    lines: dict[tuple, list[tuple[str, float]]] = {}
    for row in csv.DictReader(io.StringIO(answer.stdout.decode("utf-8", "replace")), delimiter="\t", quoting=csv.QUOTE_NONE):
        if row.get("text") and row["text"].strip() and float(row["conf"]) >= 0:
            lines.setdefault((row["block_num"], row["par_num"], row["line_num"]), []).append((row["text"], float(row["conf"])))
    return [Line(page, _clean(" ".join(w for w, _ in words)), min(c for _, c in words) / 100)
            for words in lines.values()]


def _pdf_lines(content: bytes) -> tuple[list[Line], int, bool]:
    import pypdfium2
    from pypdf import PdfReader
    from pypdf.errors import PyPdfError

    try:
        document = PdfReader(io.BytesIO(content), strict=False)
        if document.trailer.get("/Encrypt") is not None:  # protected with a password
            raise Refused("Locked")
        count = len(document.pages)
    except (PyPdfError, ValueError, KeyError, TypeError, AttributeError, IndexError, RecursionError) as error:
        raise Refused("Unreadable") from error
    if count == 0:
        raise Refused("Unreadable")
    if count > MOST_PAGES:
        raise Refused("TooManyPages")

    lines: list[Line] = []
    used_ocr = False
    pictures = pypdfium2.PdfDocument(content)
    for number in range(count):
        page = pictures[number]
        text = page.get_textpage().get_text_bounded()
        found = [Line(number + 1, _clean(part), 1.0) for part in text.splitlines() if part.strip()]
        if sum(len(line.text) for line in found) < 20:  # a scan: a picture of text
            width, height = page.get_size()
            if not 0 < width * height * SCALE**2 <= MOST_PIXELS:
                raise Refused("TooLarge")
            found = _read_image(page.render(scale=SCALE).to_pil(), number + 1)
            used_ocr = True
        lines.extend(found)
        if len(lines) > MOST_LINES:
            raise Refused("TooLarge")
    return lines, count, used_ocr


def _picture_lines(content: bytes) -> tuple[list[Line], int, bool]:
    from PIL import Image

    Image.MAX_IMAGE_PIXELS = MOST_PIXELS * 2
    try:
        with Image.open(io.BytesIO(content), formats=("PNG", "JPEG")) as image:
            if image.width * image.height > MOST_PIXELS * 2:
                raise Refused("TooLarge")
            if image.width * image.height > MOST_PIXELS:
                image.thumbnail((3400, 3400))
            return _read_image(image, 1), 1, True
    except (OSError, SyntaxError, ValueError, Image.DecompressionBombError, Image.DecompressionBombWarning) as error:
        raise Refused("Unreadable") from error


def read(content: bytes) -> dict:
    lines, pages, used_ocr = _pdf_lines(content) if content.startswith(b"%PDF-") else _picture_lines(content)
    fields = find_fields(lines)
    items = find_items(lines)
    nothing = not items and all(f["status"] != "Found" for f in fields)
    return {"readerVersion": READER_VERSION, "status": "NothingFound" if nothing else "Read", "pages": pages,
            "usedOcr": used_ocr, "fields": fields, "items": items}


def refusal(reason: str) -> dict:
    return {"readerVersion": READER_VERSION, "status": reason, "pages": 0, "usedOcr": False, "fields": [], "items": []}


def main() -> None:
    set_limits()
    logging.disable(logging.CRITICAL)  # library messages can repeat text from the file
    content = sys.stdin.buffer.read()
    try:
        answer = read(content)
    except Refused as error:
        answer = refusal(str(error))
    except Exception:  # any fault in a library must not reveal text from the file
        answer = refusal("Unreadable")
    json.dump(answer, sys.stdout)


if __name__ == "__main__":
    main()
