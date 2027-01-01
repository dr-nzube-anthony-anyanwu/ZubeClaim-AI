# 01 Mobile product requirements

## In one sentence
One Android app in which everybody who uses ZubeClaim today can do all their work, with the same rights, the same rules and the same words as on the website.

## Who uses it
| Workspace | What matters most on a phone |
|---|---|
| Clinic front desk | Check cover while the patient stands there; open a visit; show a cost estimate |
| Clinic insurance desk | Ask the insurer, photograph a document, see the clock, send a claim |
| Clinic billing | See what is unpaid, note money that arrived |
| Clinic administrator | Staff, duties, totals, activity |
| Insurer administrator | Plans, clinics, members, settings. Mostly reading on a phone, writing on a tablet |
| Claims reviewer | New requests and claims, documents, hints, decisions |
| Settlement officer | Prepare, authorize and compare pretend payments |
| Auditor | Read everything, change nothing |
| Insured member | Cover, what is left, claims, appeals, who asked |
| Parent or guardian | The same for a linked child |
| Platform operator | Requests for access, organizations, health |

A person with several roles switches between them in one app.

## Must
| ID | Requirement | Proof |
|---|---|---|
| MR-01 | Every line of the [parity matrix](02-mobile-feature-parity-matrix.md) works, or the owner has approved leaving it out | M16 |
| MR-02 | The server decides. The app calculates no cover, share, limit or right | Tests and a search through the code |
| MR-03 | The same person sees the same records and amounts as on the website | Comparison tests |
| MR-04 | Standard sign-in with Authorization Code and PKCE, two steps as today | M02 |
| MR-05 | Records are not stored on the phone | Inspection of the app's folder |
| MR-06 | Works with TalkBack, text at 200%, on small phones and tablets | Every step |
| MR-07 | A lost connection never loses typed text without a word, and never does something twice | Every step |
| MR-08 | Signing out, suspending or ending a link takes effect at the next request | M02, M04, M14 |
| MR-09 | Made-up data and pretend money, visible on every signed-in screen | Every step |
| MR-10 | The website keeps working exactly as before | All existing tests at every step |

## Must not
- Show the website in a frame (WebView). The only pages from the website are the password pages, and they open in the phone's own browser.
- Approve, refuse, pay or change a benefit by itself.
- Contact a real insurer, bank, email or SMS service.
- Be published in a store, or reachable from the internet, without a separate approval.

## Honest limits of this phase
- The app reaches the system only through a USB cable to this computer. Nothing is opened to a network.
- Real notices on a locked phone need a service on the internet. They are not part of the base plan (see [10](10-mobile-exclusive-features.md)).
- Large forms, such as plan benefits, will work on a phone, but they are more comfortable on a tablet.
- The app is proven on the phone models that we test, not on every Android phone.
