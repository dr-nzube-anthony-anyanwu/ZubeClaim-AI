# 04 Mobile architecture

## Overview
```mermaid
flowchart TB
  subgraph Phone
    V[Screens, XAML] --> VM[View models] --> C[API client]
    VM --> T[Texts and display rules]
    C --> S[Session and keys] --> K[Android Keystore]
  end
  C -->|HTTPS, existing addresses| W[Website front door] --> A[Existing API, .NET 10] --> D[(PostgreSQL)]
```
Nothing behind the front door is rebuilt. The API and the database stay the only place where rules are decided.

## Projects
| Project | Holds | Builds with |
|---|---|---|
| `mobile/src/ZubeClaim.Mobile.Core` | View models, API client, session logic, texts, display rules. No screen and no Android code | Plain .NET, so it is tested in seconds on any computer |
| `mobile/src/ZubeClaim.Mobile` | Screens, styles, navigation, and the Android parts: keys, camera, files, printing, biometrics | MAUI, Android |
| `mobile/tests/ZubeClaim.Mobile.Tests` | Tests for Core | Plain .NET |
| `contract/` | Example answers of the API as JSON, written by a backend test and read by a mobile test | Both |

The folder `mobile/` has its own version file and its own package list, so the backend does not change its versions.

## Patterns
- **MVVM** (screen, view model, model): the screen shows, the view model decides what to show, and tests need no phone. We use Microsoft's free CommunityToolkit.Mvvm.
- **Dependency injection,** as in the API: each part gets what it needs through its constructor.
- **Navigation:** MAUI Shell with a table of routes. A route carries only an ID, never data of a person.
- **One view model state for every list and detail:** loading, empty, problem, content. This mirrors the website's `State` part.
- **One form part** that shows progress, prevents a second press and keeps typed text after a problem.

## What the app may know
| Allowed | Not allowed |
|---|---|
| Words for a state, colours, order of fields | Whether a service is covered |
| Which buttons are sensible for a role and state | Whether a step is allowed: the API answers that |
| "This is not a number" | What a patient pays, what is left |
| Money as text with exact decimals, for display | Any sum that counts |

One exception exists on the website too: "Not matched to a claim" in the form for money that arrived. It is a help while typing, and the server calculates again.

## Keeping website and app the same
The website's words and button rules are in `frontend/lib`. The app needs the same in C#. Two copies can drift apart, so a small list of cases in `contract/` (role, state, expected buttons) is checked by both test suites. The project already does this for the hint rules in C# and Python.

Answers of the API are also compared: a backend test writes one example of each answer, and the app must read every field. If somebody renames a field, a test fails before a phone does.

## Requests
- One client with a time limit, and a header that names the app version.
- Reading may be repeated. **Changing is never repeated by itself.** Where the API has a once-only key, the same key is used again when the person presses again.
- After a lost answer the app asks for the current state first and then offers the step again.
- 401 leads to sign-in, 403 to "not for your role", 404 to "not found", 409 to "changed by somebody else, look again", 429 to "please wait", 503 to "no answer".

## Memory and storage
| Data | Where | Until |
|---|---|---|
| Refresh token | Encrypted with a key in the Android Keystore | Sign-out, or the end of the session |
| Access token | Memory | Five minutes |
| Records, documents, typed forms | Memory | The screen closes, the app locks, or the role changes |
| A document that Android's print or view function needs as a file | Private folder without backup | Deleted directly after closing, and again at every start |
| Settings such as the theme | Normal settings | Never holds a person's data |

No database on the phone. No automatic Android backup.

## Considered and not chosen
| Idea | Why not |
|---|---|
| Blazor Hybrid (web screens inside an app) | Close to a WebView wrapper, which the owner excluded |
| Using the `Domain` project in the app | It would put the rules on the device, where they could be changed or grow apart |
| Generating the client from an OpenAPI description | The API has none yet. It can be added later; the contract files give the same safety with no new package |
| A separate backend for mobile | A second place with access rules |
