# 03 Environment readiness

Looked at on 1 January 2027, reading only. Nothing was installed or changed. Exact readings of the owner's computer are in a private note, because this repository is public.

## Answer first
**Possible on this computer, with one condition: more free storage on the internal drive.** An emulator beside Docker would be too heavy. A real Android phone over USB is the better way.

| Question | Finding | Judgement |
|---|---|---|
| Operating system | Windows 10 with Ubuntu 22.04 in WSL 2 | Works. Windows 10 itself is out of normal support since 14 October 2025; Microsoft offers extended security updates until 12 October 2027, if the computer is enrolled. Please check this |
| Memory | 16 GB, half of it for Ubuntu and Docker | Enough to build. Not enough for an emulator, Docker and builds together |
| Processor | Two cores | Builds will be slow. Only one heavy task at a time |
| Storage | The internal drive is more than 90% full | **The main risk.** See below |
| Android tools on Windows | Android Studio, the Android SDK with `adb`, and an emulator image already exist | Nothing to install for the cable connection |
| .NET for the app | .NET 10 exists for the API. The app needs .NET 11 beside it | To install in M00 |
| Java | The app needs Java 21 or 25 in Ubuntu | To install in M00 |
| Phone | The owner has a phone that was named after the plan was written. Its Android version is still to be read | Checked in M00 |
| scrcpy | Not found | Optional, for showing the phone on the computer screen |

## Which version of .NET MAUI
| Version | Released | Supported until |
|---|---|---|
| MAUI 10 | 11 November 2025 | 11 May 2027 |
| **MAUI 11** | 10 November 2026 | **9 May 2028** |

MAUI has its own, shorter support time than .NET. With MAUI 10 we would have to change after four months, in the middle of building. **Recommendation:** MAUI 11 for the app, while the API stays on .NET 10, which has long-term support. Each folder names its own version, so they do not disturb each other. About once a year the app needs an upgrade to the next MAUI version.

Consequences of MAUI 11: it runs from Android 7 (API 24) on, and building needs Java 21 or 25. We propose Android 10 as the oldest version, because earlier versions protect files and connections less well.

## Where to build
| | In Ubuntu (recommended) | In Windows |
|---|---|---|
| Source code | Same folder and same Git as today | A second copy on the full drive, or slow access across the border |
| GitHub | Same system as the checks there | Different |
| Official support | Microsoft lists Android as the only target on Linux, which is what we need | Full |
| Comfort | No live preview of screens | Live preview |
| Later iPhone | Needs a Mac in both cases | Needs a Mac |

**Risk:** Ubuntu's own .NET package may not be able to add the Android part. Therefore M00 installs Microsoft's own .NET 11 into a separate folder, without administrator rights and without touching the .NET 10 of the API. M00 proves this with an empty app before anything else is built. If it fails, Windows is the second choice.

## How the phone reaches the system
```mermaid
flowchart LR
  P[Phone, app and browser] -->|localhost:3071 over the USB cable| B[adb on Windows]
  B -->|127.0.0.1:3071| W[Website in Ubuntu] --> A[API on 8071]
```
- The command `adb reverse tcp:3071 tcp:3071` lets the phone use the computer's own address through the cable. Nothing listens on the network, and the port list (ADR-014) does not change.
- When the cable is pulled out, the connection ends.
- **Not chosen:** Wi-Fi, a tunnel service or a public address. Each would open the system to others.

**To be proven in M00: the certificate.** The website uses HTTPS with a certificate that only this computer trusts. The app can trust it in its test version only. The phone's browser, which shows the sign-in page, must trust it too, and today's certificate is probably not accepted for that. Proposal: a small certificate authority that is valid for `localhost` only, whose secret key is destroyed directly after use. The owner installs its public part on the phone and can remove it at any time.

**To be proven in M00: the way from the cable into Ubuntu.** It uses the same path as the browser on Windows, so it should work.

## Storage
Estimates, to be measured in M00:

| Part | About |
|---|---|
| .NET 11 and the Android part | 3 to 4 GB |
| Java | 0.4 GB |
| Android SDK in Ubuntu | 1 GB |
| Packages and build results | 4 to 6 GB |
| **Together** | **8 to 12 GB** |

Ubuntu's storage grows on the same internal drive, and it does not shrink by itself. **Rule for M00:** start only with at least 40 GB free, and stop if less than 20 GB is left. The owner frees the space. Claude can list candidates, but deletes nothing of other projects, Docker or personal files. The damaged external drive is not used.

## What M00 would install, after approval
| What | Where | Administrator rights |
|---|---|---|
| .NET SDK 11 from Microsoft | Own folder in Ubuntu | No |
| The workload `maui-android` | Same folder | No |
| Java 21 | Ubuntu package | Yes, the owner types the password |
| Android SDK: platform 36 or 37, build tools, `adb` | Own folder in Ubuntu | No; the owner accepts Google's licence |
| scrcpy, optional | Windows, from the official GitHub page only | No |

On the phone: developer options and USB debugging, turned on by the owner, and off again after work.

## Could not be confirmed
Microsoft's pages could not be opened directly during planning, only through search results. To check again in M00: the exact Java version, whether the chosen packages support .NET 11, and the licence of scrcpy.

## Sources
- MAUI support dates: https://dotnet.microsoft.com/en-us/platform/support/policy/maui
- Installation: https://learn.microsoft.com/en-us/dotnet/maui/get-started/installation
- Changes in MAUI 11: https://learn.microsoft.com/en-us/dotnet/maui/whats-new/dotnet-11
- Lowest Android version: https://learn.microsoft.com/en-us/dotnet/core/compatibility/maui/11/android-minimum-api-level
- Test certificates in an app: https://developer.android.com/training/articles/security-config
- `adb reverse`: https://developer.android.com/develop/ui/views/layout/webapps/access-local-server
- scrcpy: https://github.com/Genymobile/scrcpy
- Windows 10: https://www.microsoft.com/en-us/windows/extended-security-updates
