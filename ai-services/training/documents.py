"""Makes pretend bills as PDFs and pictures, together with the right answers. Three layouts, clean and scanned."""

import io
import random
from dataclasses import dataclass
from datetime import date
from decimal import Decimal

from PIL import Image, ImageFilter
from reportlab.lib.pagesizes import A4
from reportlab.pdfgen.canvas import Canvas

DOCUMENTS_VERSION = "documents-1"
NAMES = {"CONSULT": "Eye consultation", "REFRACT": "Refraction test", "LABTEST": "Laboratory test", "XRAY": "X-ray", "PHYSIO": "Physiotherapy",
         "CATARACT": "Cataract surgery"}
# The reader knows the label words of all three layouts, so none of them shows how it does on an unknown layout.
LABELS = {"A": ("Clinic", "Member number", "Date of service", "Total"), "B": ("Provider", "Membership No", "Visit date", "Amount due"),
          "C": ("Facility", "Insurance no.", "Treatment date", "Grand total")}
DATES = {"A": "%Y-%m-%d", "B": "%d/%m/%Y", "C": "%d %B %Y"}


@dataclass(frozen=True)
class Bill:
    clinic: str
    member: str
    day: date
    items: tuple[tuple[str, int, Decimal], ...]  # code, quantity, price for one
    layout: str = "A"
    leave_out: str | None = None
    extra: str | None = None

    @property
    def total(self) -> Decimal:
        return sum((q * p for _, q, p in self.items), Decimal(0))

    def answers(self) -> dict[str, str | None]:
        found = {"ClinicName": self.clinic, "MemberNumber": self.member, "ServiceDate": self.day.isoformat(), "Total": f"{self.total:.2f}"}
        return {k: None if k == self.leave_out else v for k, v in found.items()}


def make_bills(count: int, seed: int = 42, layouts: str = "ABC") -> list[Bill]:
    rng = random.Random(seed)
    bills = []
    for n in range(count):
        items = tuple((c, rng.choice((1, 1, 1, 2)), Decimal(rng.randrange(80, 900) * 50)) for c in rng.sample(list(NAMES), rng.randint(1, 3)))
        bills.append(Bill(f"ZC-Fictional {rng.choice(('Eye Clinic', 'General Hospital', 'Care Centre'))} {rng.randint(1, 40)}",
                          f"SYN-MEM-{rng.randint(1, 1000):04}", date(2026, rng.randint(1, 12), rng.randint(1, 28)), items, layouts[n % len(layouts)],
                          rng.choice((None,) * 7 + ("ClinicName", "MemberNumber", "ServiceDate"))))
    return bills


def pdf(bill: Bill, pages: int = 1) -> bytes:
    target = io.BytesIO()
    canvas = Canvas(target, pagesize=A4, invariant=1)  # invariant: the same bill gives the same file
    canvas.setTitle("Fictional bill")
    for page in range(pages):
        canvas.setFont("Helvetica-Bold", 16)
        canvas.drawString(60, 790, "BILL FOR TREATMENT")
        canvas.setFont("Helvetica", 9)
        canvas.drawString(60, 772, "FICTIONAL DOCUMENT - made by a program, no real person or clinic")
        canvas.setFont("Helvetica", 12)
        if page == 0:
            _content(canvas, bill)
        else:
            canvas.drawString(60, 700, f"Page {page + 1}, no further information")
        canvas.showPage()
    canvas.save()
    return target.getvalue()


def _content(canvas: Canvas, bill: Bill) -> None:
    clinic, member, day, total = LABELS[bill.layout]
    high = 730
    for name, label, value in (("ClinicName", clinic, bill.clinic), ("MemberNumber", member, bill.member),
                               ("ServiceDate", day, bill.day.strftime(DATES[bill.layout]))):
        if name != bill.leave_out:
            canvas.drawString(60, high, f"{label}: {value}")
        high -= 24
    high -= 16
    canvas.drawString(60, high, "Code   Service   Quantity   Price   Amount")
    for code, quantity, price in bill.items:
        high -= 24
        canvas.drawString(60, high, f"{code} {NAMES[code]} {quantity} {price:,.2f} {price * quantity:,.2f}")
    high -= 40
    canvas.drawString(60, high, f"{total}: NGN {bill.total:,.2f}")
    if bill.extra:
        canvas.drawString(60, high - 60, bill.extra)


def scan(content: bytes, seed: int, tilt: float = 0.6, blur: float = 0.5, dots: int = 150) -> Image.Image:
    """Prints and "scans" the bill: a slightly turned, slightly unsharp, grey picture."""
    import pypdfium2

    rng = random.Random(seed)
    page = pypdfium2.PdfDocument(content)[0].render(scale=dots / 72).to_pil().convert("L")
    page = page.rotate(rng.uniform(-tilt, tilt), fillcolor=250, resample=Image.Resampling.BICUBIC).filter(ImageFilter.GaussianBlur(blur))
    specks = page.load()
    for _ in range(page.width * page.height // 400):
        specks[rng.randrange(page.width), rng.randrange(page.height)] = rng.randrange(256)
    return page


def scanned_pdf(content: bytes, seed: int) -> bytes:
    target = io.BytesIO()
    scan(content, seed).save(target, "PDF", resolution=150)
    return target.getvalue()


def picture(content: bytes, seed: int, kind: str = "PNG") -> bytes:
    target = io.BytesIO()
    scan(content, seed).save(target, kind)
    return target.getvalue()
