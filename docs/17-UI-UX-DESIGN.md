# UI and UX design

ZubeClaim AI | Master Blueprint v1.0 | 28 December 2026

Original visual identity, provisional palette deep navy #101B31, violet #6950D8, teal #0F766E, neutral off-white; final logo/brand approval separate. Accessible contrast, responsive layouts, keyboard focus, clear labels, empty/loading/error states; don't copy existing insurer interfaces.
## Screens
Landing: problem, workflows, capabilities, sign-in/request demo; no invented testimonials, uptime or approval rates. Provider: dashboard, eligibility, claim builder, uploads, status, responses, reports. Insurer: queue with scoped filters, review detail/evidence side-by-side, decisions, appeals, settlements, policy versions, analytics. Member: coverage, claim timeline and support/appeals. Command: organization metadata, security events, usage and operational health. AI panel: source evidence, status, confidence/uncertainty, human action, run cost/time; no hidden chain-of-thought.
## Interaction rules
Action confirmations for irreversible transitions; optimistic edits only for drafts, handle conflicts; show actual backend state, no fake success. No real patient data or payment processing; identify synthetic demo in appropriate context (not a banner on every panel). Distinguish submitted vs approved vs payable. Exports audited and scoped. Error messages safe and useful. 
## Tests
Mobile and desktop widths 360/768/1440, accessible names, contrast, keyboard flows, upload errors, role navigation, stale versions, no unauthorized API access even if UI route manually entered.
