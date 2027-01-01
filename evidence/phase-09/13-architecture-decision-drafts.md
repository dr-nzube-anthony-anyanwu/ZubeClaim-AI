# 13 Architecture decision drafts

Drafts only. They enter ARCHITECTURE-DECISIONS.md when the step that needs them is approved. They complete ADR-007, which chose MAUI and left the sign-in open.

| ADR | Decision | Why | Price |
|---|---|---|---|
| **044** Tools and connection | MAUI 11 for the app, .NET 10 for the API. Built in Ubuntu. A real phone over USB with `adb reverse`. A local certificate authority for `localhost` only, its key destroyed | MAUI 10 ends in May 2027. Nothing is opened to a network | Two .NET versions. A yearly MAUI upgrade |
| **045** Sign-in for apps | OpenIddict in our API: Authorization Code with PKCE, tokens without content, tied to the existing session. Anti-forgery stays for everybody | A standard, with our accounts, free, ended at once | The API becomes a sign-in server; new tables |
| **046** Shared contract | Example answers and button cases as files, tested on both sides. The app does not use the project `Domain` | No rules on the device, no quiet drift | Shapes of data are written twice |
| **047** Structure of the app | MVVM, a Core without Android code, Shell navigation, few packages | Quick tests, ready for other systems | More files |
| **048** Nothing stored | No records, no database, no offline work. Only the session's key in the Keystore | Lost phones, outdated answers | Needs a connection |
| **049** Password pages in the browser | Five pages open in the phone's browser | The app never sees a password | A visible change between app and browser |
| **050** App lock | Fingerprint, face or the phone's PIN opens the session's key; the server's times stay | Comfort without a weaker sign-in | A full sign-in at least every 8 hours |
| **051** Documents | Open inside the app; a copy only after a warning; photos lose place data | Files stay in our control by default | An own viewer |
| **052** Notices | A bell inside the app; no Google service | Nothing leaves the computer | No news on a locked phone |

A tenth decision, the card with a code, is written only if the owner wants it in M15, because it changes ADR-019.

## Alternatives
They are in [03](03-environment-readiness.md) for the tools, [04](04-mobile-architecture.md) for the structure and [05](05-authentication-and-security.md) for signing in.
