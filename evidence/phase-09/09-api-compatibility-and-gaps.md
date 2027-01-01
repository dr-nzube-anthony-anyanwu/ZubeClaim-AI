# 09 API: what fits and what is missing

## Result
The API has 184 addresses, and all work of the app goes through them. **No feature needs a new business rule, and none needs a new address for parity.** What is missing concerns signing in and living with an app.

## Why it fits
- The website already talks only to the API, with plain JSON.
- Money travels as text with decimals, so no phone can round it.
- Once-only keys, version checks and clear refusals exist already. They are what a weak connection needs.
- Member pages have their own addresses that return only own records.

## Gaps
| ID | Gap | Proposal | Size | Step | Approval |
|---|---|---|---|---|---|
| G1 | No standard sign-in for apps | OpenIddict, see [05](05-authentication-and-security.md) | Large | M02 | ADR-045, two migrations |
| G2 | The API knows only the cookie | Second way with the same `Actor` | Medium | M02 | ADR-045 |
| G3 | The front door passes on only `/api/` | Also the sign-in addresses | Small | M02 | ADR-045 |
| G4 | Nobody can tell an old app to update | One public address with the oldest allowed version | Small | M02 | ADR-045 |
| G5 | No fixed description of the answers | Contract files that both sides test | Medium | M01 | ADR-046 |
| G6 | The list of addresses is tried only with a cookie | The same test also with a token | Medium | M02 | No |
| G7 | The setup page shows a long key | A button that opens the authenticator app on the same phone; the API sends this link already | Small | M02 | No |
| G8 | The local certificate is not fit for a phone's browser | Small local authority | Small | M00 | ADR-044 |

## Not needed for parity, possible later
| ID | Idea | Why not now |
|---|---|---|
| G9 | Notices for members | The website has none |
| G10 | More than the newest 200 entries of a list | The website has the same limit |
| G11 | Real notices on a locked phone | Needs the internet, see [10](10-mobile-exclusive-features.md) |
| G12 | A code for the membership card | Changes a rule about privacy, see [10](10-mobile-exclusive-features.md) |
| G13 | A list of "my devices" | Useful, but new |
| G14 | Limits for each device instead of each address | Needed before public use |

## Effects on what exists
| Part | Effect |
|---|---|
| Website | One more rule in the front door, one button on the setup page. Otherwise unchanged |
| Database | New tables for signing in only, beside the accounts. No accepted table changes for parity |
| Existing tests | All must pass unchanged. None is removed or weakened |
| Other projects, ports | None |
| Time limits | The front door waits 15 seconds without news. Sending 10 MB over a slow connection must be tried in M07 |

## Data use
The app loads what a screen needs, when it is opened. M03 measures the size of each answer and the number of requests for the most frequent ways. Compression of answers is possible, but it needs a security look first, because compression and secrets in one answer can reveal something.
