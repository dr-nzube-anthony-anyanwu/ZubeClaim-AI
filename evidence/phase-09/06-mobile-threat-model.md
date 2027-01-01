# 06 Mobile threat model

## What is new
| New border | Why it matters |
|---|---|
| The phone | We do not control it. It can be lost, old, shared or changed |
| Other apps on it | They can read the clipboard, pretend to be us, or lie on top of our screen |
| The phone's browser | It shows our sign-in page |
| A second way to sign in | Two doors must have the same lock |
| The cable and the test certificate | They exist only for development |

**What must be protected:** health and money information, the session, the right to decide or pay, documents, and the trust that a screen tells the truth.

## Threats
The numbers continue the [threat register](../../docs/21-THREAT-REGISTER.md) when a step is built.

| Draft | Threat | Control | Negative test | Step |
|---|---|---|---|---|
| MT-01 | Another app catches the one-time code | PKCE, good for one minute and once | Code without its secret, a second use, a wrong return address: all refused | M02 |
| MT-02 | A stolen renewal token is used | Changes at each use; the old one ends the session | Use an old token: both sides are signed out | M02 |
| MT-03 | The app becomes a second, weaker door | One `Actor`, same policies, same database rules | The access list is tried with cookie and with token for every role | M02 |
| MT-04 | A suspended person keeps working in the app | Rights are read at each request | Suspend while the app is open: next step refused | M02, M14 |
| MT-05 | Somebody picks up an unlocked phone | App lock, covered screen, short session | Return after the time: content hidden, unlock needed | M02 |
| MT-06 | A fake app asks for the password | The password is only typed in the browser, on our address. Learning note for users | Review: no password field in the app | M02 |
| MT-07 | Data stays on the phone | No database, no backup, temporary files deleted | Inspect the app's folder after use, after a crash and after sign-out | Every step |
| MT-08 | Data of one organization or child stays on screen after switching | All screens are emptied first | Switch quickly while loading; the late answer is thrown away | M03, M04 |
| MT-09 | A screenshot, recording or the list of open apps shows health data | Protected windows in the release version | Look at the list of open apps; try a screenshot | M02 |
| MT-10 | A notice on the lock screen says too much | Base plan has none. Later: only "There is news" | Read the text of every notice | M15 |
| MT-11 | A link or another app opens a record directly | Links carry only an ID; the API decides; no step is done by a link | Links with a stranger's ID, and links that try to act | M15 |
| MT-12 | A payment or decision is sent twice after a lost connection | Once-only keys, never repeated by itself, state asked first | Cut the connection at the worst moment | M07 to M12 |
| MT-13 | The one who prepared also authorizes, because the app shows a button | The server refuses, as today | Call the address directly with the app's token | M10 |
| MT-14 | The app reveals an open second review to the clinic | Same words and buttons in both states | The existing comparison test, extended by the app's screens | M07, M08 |
| MT-15 | A prepared file attacks the viewer on the phone | Only scanned files; Android's own viewer parts; size and page limits | Broken and huge files | M07 |
| MT-16 | A photo carries the clinic's place | Place and device data are removed | Read the sent file | M07 |
| MT-17 | A saved or shared document leaves our control | Warning, no default, recorded as opened | Cancel leaves no file | M07 |
| MT-18 | Another app covers ours and steals a press | Presses through a covering window are ignored on final steps | Test with a covering window | M16 |
| MT-19 | Somebody reads or changes the traffic | HTTPS only, no exception in the release version | Release version refuses a foreign certificate and plain HTTP | M02, M16 |
| MT-20 | The test certificate is misused | Valid for `localhost` only, its secret key is destroyed | Try to make a certificate for another name | M00 |
| MT-21 | USB debugging stays on | Checklist: switch it off and unplug after work | Part of the daily guide | M00 |
| MT-22 | A harmful package comes with the app | Exact versions, lock files, scans, few packages, own decision for each | Existing scans also cover `mobile/` | Every step |
| MT-23 | The signing key leaks, and somebody publishes "our" app | Key outside the project, in the private folder, with a backup | Secret scan; the key is never on GitHub | M17 |
| MT-24 | Secrets in the app package | There are none: it is a public client | Unpack the app and search | M17 |
| MT-25 | An old app version talks to a newer server | The server names the oldest allowed version | An old version gets a clear message and nothing else | M02 |
| MT-26 | A copied membership card is used by a stranger | Base plan: the card shows only what My cover shows. A code needs its own decision | See [10](10-mobile-exclusive-features.md) | M15 |
| MT-27 | Many phones share one address, and the limit for wrong passwords blocks honest people, or is raised too far | Limits for each account stay; limits for each address are looked at before any public use | Load test with one address | M16 |
| MT-28 | Crash reports send data away | No crash service. A crash shows a number without data | Cause a crash and read what is written | M01 |

## Measured against
OWASP MASVS, the standard for mobile apps: storage, cryptography, authentication, network, platform, code, resilience and privacy. M16 goes through every chapter and reports honestly what does not apply. This is a self-check, not a certificate.

## Remaining risks
- A phone that is fully controlled by an attacker shows what the person sees. No app can prevent this.
- Whoever knows the phone's PIN can unlock the app during an open session.
- Without a store and a public server, updates are installed by hand.
