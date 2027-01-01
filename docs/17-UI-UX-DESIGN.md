# UI and UX design

ZubeClaim AI | Master Blueprint v1.0 | 28 December 2026

Original visual identity, provisional palette deep navy #101B31, violet #6950D8, teal #0F766E, neutral off-white; final logo/brand approval separate. Accessible contrast, responsive layouts, keyboard focus, clear labels, empty/loading/error states; don't copy existing insurer interfaces.
## Screens
Landing: problem, workflows, capabilities, sign-in/request demo; no invented testimonials, uptime or approval rates. Provider: dashboard, eligibility, claim builder, uploads, status, responses, reports. Insurer: queue with scoped filters, review detail/evidence side-by-side, decisions, appeals, settlements, policy versions, analytics. Member: coverage, claim timeline and support/appeals. Command: organization metadata, security events, usage and operational health. AI panel: source evidence, status, confidence/uncertainty, human action, run cost/time; no hidden chain-of-thought.
## Interaction rules
Action confirmations for irreversible transitions; optimistic edits only for drafts, handle conflicts; show actual backend state, no fake success. No real patient data or payment processing; identify synthetic demo in appropriate context (not a banner on every panel). Distinguish submitted vs approved vs payable. Exports audited and scoped. Error messages safe and useful. 
## Tests
Mobile and desktop widths 360/768/1440, accessible names, contrast, keyboard flows, upload errors, role navigation, stale versions, no unauthorized API access even if UI route manually entered.
## Design since UX-01 (replaces the palette and screens above where they differ)
- **Tokens** are in `frontend/app/globals.css`: midnight #101B31, teal #087F79 for actions, violet #6950D8 for intelligence and highlights, cloud #F4F8FB, slate #475569. Text on tinted backgrounds uses the deeper shades, because plain teal is too light there. On dark backgrounds the logo and accents use lighter shades.
- **Status colours** are separate from the brand: good, warning, danger, info, neutral. A label always has words.
- **Font:** Plus Jakarta Sans, SIL Open Font License, served by us.
- **Files:** `site.css` for public pages, `workspace.css` for signed-in pages. The security policy refuses inline styles, so depth and movement come from CSS classes only.
- **Shared parts** in `frontend/components`: `Brand`, `Icon`, `Pill`, `Tabs`, `Table`, `Form`, `Notices`, `EyeField`, `files`, `money-note`, `confirmFirst`, `AppFrame`, `SiteFrame`, `AuthFrame`.
- **Honest wording:** what is not built must be called "planned". Since EC-01c the website shows nothing that is not built. Examples are called examples. No invented customers, numbers, reviews or certificates. Clinics have no list of patients (ADR-019).
- **Eyes** are named in plain words first: Right eye (OD), Left eye (OS), Both eyes (OU), Not applicable. Never ask for prescription values.
- **Say a limit once:** what is left of a benefit stands once per page, not beside every service.
- **Pictures:** the clinic photo and the eye mark were generated for this project; the people do not exist. The photo is cropped so that no real place can be recognized. The originals are not in Git.
- **Checked widths:** 360, 390, 768, 1280 and 1440. To take pictures of every page, set `ZUBECLAIM_PICTURES` to a folder when running `scripts/test-browser.sh`.
