# 12 Testing and acceptance criteria

## Kinds of tests
| Kind | Tool | Where it runs | What it proves |
|---|---|---|---|
| Existing tests | As today | Ubuntu, GitHub | The website and the rules are unchanged |
| Core tests | xUnit | Ubuntu, GitHub | View models, texts, buttons, problems, lost connections |
| Contract tests | xUnit on both sides | Ubuntu, GitHub | The app understands every answer |
| Real API tests | The app's client against the real API with the test database | Ubuntu, GitHub | Sign-in, rights and refusals, for every role |
| Screen tests | Appium or Android's own tools; decided in M01 after a trial | Real phone; an emulator on GitHub if it proves stable | The most important way of each step |
| Accessibility | Automatic checks and TalkBack by hand | Phone | Names, sizes, contrast, order |
| Security | Scans, refusals, and a look into the app's folder | Ubuntu and phone | Nothing stays, nothing leaks |
| Deliberate faults | As today | Copy of the project | The tests notice broken protection |

What needs a real phone cannot run on GitHub. Each report says which checks ran where, and **NOT RUN** for the others.

## For every step
"Step" means each part M00 to M17. Points 1 to 6 are checked after each part, points 7 to 10 once at the end of each stage.

1. Each feature of the step is *verified* in the matrix, with the name of a test.
2. For each role that may use it: it works. For one role, one duty and one other organization that may not: the API refuses it with the app's token.
3. Amounts and entries equal the website for the same person.
4. Connection cut before, during and after sending: nothing twice, and a clear message.
5. TalkBack, 200% text, small phone, tablet size, held sideways.
6. After sign-out the app's folder holds no record, no document and no token.
7. All existing tests pass unchanged, in two clean builds. All scans pass, also over `mobile/`.
8. New protections are broken on purpose, and a test notices each.
9. One threat, one control and one negative test for each new ability, in the register.
10. Made-up examples and steps in START-HERE.md, a report with honest gaps, and learning notes.

## In addition
| Step | Accepted when |
|---|---|
| M00 | An empty app starts on the real phone, reads the health address over the cable, and its browser opens the sign-in page without a warning. Storage is measured. Nothing else on the computer changed |
| M01 | Colours, words and contract files are compared with the website by tests. The Core builds without Android tools |
| M02a | Refused: wrong, repeated and late codes, a missing or wrong secret, foreign return addresses, an old renewal token, a token after sign-out, cookie and token together. The access list gives the same result for both ways, for all 184 addresses |
| M02b | No password field in the app. Lock after the time. The recovery way works after changing fingerprints |
| M03 | The menu of all 11 workspaces equals the website. Quick switching never mixes organizations |
| M04 | On the 18th birthday, the child disappears also from an open app |
| M05, M06 | Same answer, reason and amount as the website for all demo members |
| M07, M08 | The clinic cannot notice a second reviewer. A document sent by camera passes the whole way: lock, scan, open |
| M09 | No decision without a person. The model stays off |
| M10 | One officer alone cannot pay, also not by calling the address directly |
| M11, M12 | No link between outside records and claims. Sums equal to the kobo |
| M13 | The server calculates a plan made on the phone exactly like one made on the website |
| M14 | A suspended person loses the app at the next request |
| M15 | Dark theme reaches the same contrast. Links never act |
| M16 | See below |
| M17 | The release version refuses test certificates, blocks screenshots and holds no secret |

## Full parity (M16)
- The script that built the matrix runs again over the newest code: every page, address and named button belongs to a line.
- Every line is tried by hand on a phone, and the hard ones on a tablet.
- Each line is *verified*, or the owner has approved leaving it out. Nothing is *almost*.
- One story runs completely on the app: cover, visit, estimate, authorization, claim, decision, second approval, payment, appeal.

## Speed
Goals, not results: a screen with an answer within 1 second over the cable, the app starts within 3 seconds on the test phone. M16 measures and reports the real numbers and the phone.
