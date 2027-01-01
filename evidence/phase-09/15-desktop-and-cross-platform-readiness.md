# 15 iPhone, Windows and Mac later

Android is the only target of this phase. Nothing for other systems is built or tested. The structure only avoids closing doors.

| Part | Android | iPhone, iPad | Windows | Mac |
|---|---|---|---|---|
| Core: view models, client, texts | Built | Reusable | Reusable | Reusable |
| Screens | Built | Mostly reusable, needs a look at each | Reusable from the tablet layout | Reusable from the tablet layout |
| Sign-in in the browser | Custom Tab | Apple's own sign-in window | Browser with a local return address | As iPhone |
| Key storage | Keystore | Keychain | Windows' own protection | Keychain |
| Camera, print, viewer, lock | Own small parts | New small parts | Partly not needed | Partly not needed |
| Needed to build | This computer | **A Mac and, for installing widely, a paid Apple account** | Windows with more storage | **A Mac** |

## What we do now for later
- Every Android part stands behind a small interface in Core, with a pretend version for tests.
- The tablet layout is made with care, because a desktop window is a large tablet.
- No package that works only on Android, if one exists for all. Exceptions are written down.
- Keyboard use is tested with a tablet keyboard.

## What we do not do
- No promise that another system "just works". Each needs its own plan, tests and approval.
- No Windows version in parallel: staff with a computer have the website, which can do everything.
