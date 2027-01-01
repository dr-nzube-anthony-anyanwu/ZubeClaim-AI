# 16 Costs and dependencies

## Costs
| What | Price | Needed? |
|---|---|---|
| .NET, MAUI, Java, Android SDK | Free | Yes |
| OpenIddict and the packages below | Free, open source | Yes |
| GitHub checks | Free for a public repository | Yes |
| Android phone | The owner's own | Yes |
| Google Play account | One payment, 25 US dollars when last known | **No,** not for this phase |
| Google's notice service | Free, needs an account | No |
| Apple account and a Mac | Paid | No |
| Language model | Stays off | No |

**Cost of this plan: nothing.** Each step says again if something would cost money, and then stops.

## Packages
Exact versions and licences are checked on the official page in the step that needs them, then pinned.

| Package | For | Licence | Confirmed in planning? |
|---|---|---|---|
| Microsoft.Maui.Controls 11 | Screens | MIT | Version and support dates yes |
| CommunityToolkit.Mvvm | View models | MIT | To check in M01 |
| OpenIddict 7 (server, token check, storage) | Sign-in | Apache 2.0 | Licence yes; exact version in M02 |
| Xamarin.AndroidX.Biometric, from Microsoft | Fingerprint and face | MIT | Yes; support for MAUI 11 to check in M02 |
| xUnit v3 | Tests | Already in use | Yes |
| Appium or Android's own test tools | Screen tests | Open source | Trial in M01 |
| A scanner package | Only for the card with a code | Open | Not chosen |

**Written by ourselves with Android's own functions:** document viewer, picture preparation, printing, secure window. This means more work, but fewer foreign parts in an app that shows health data.

## Installing on other phones
- Installing over the cable with `adb` stays possible without any registration.
- Google is introducing a check of developers for apps that are installed without the store. It began in four countries in September 2026 and is announced for all countries during 2027. There is a free account for a small number of devices, and a slower way for experienced users.
- For this phase the cable is enough. To give the app to others, decide again in M17.

## Upkeep
| What | When |
|---|---|
| MAUI 11 to its successor | Before 9 May 2028 |
| Updates of packages | At every step |
| Required Android version for the store | Only if published. Google raises it every year |
| Local certificate | Once a year |

## Sources
- https://dotnet.microsoft.com/en-us/platform/support/policy/maui
- https://github.com/openiddict/openiddict-core
- https://www.nuget.org/packages/Xamarin.AndroidX.Biometric/
- https://developer.android.com/developer-verification/guides/faq
- https://support.google.com/googleplay/android-developer/answer/11926878
