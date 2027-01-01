# 05 Authentication and security

## The problem
The website signs in with a cookie that never leaves the browser. An app needs something else. Our rules forbid tokens of our own making and asking for the password inside the app by a "password grant".

## Recommendation
**Add the free, open-source OpenIddict to the existing API.** It is a tested implementation of the standards OAuth 2.0 and OpenID Connect, with an Apache 2.0 licence. It does not replace our accounts: passwords, two steps, lockout and sessions stay as they are. No external service gets to know who signs in.

| Option | Judgement |
|---|---|
| **OpenIddict in our API** | Standard, free, no new container, keeps our accounts. Our own server becomes more important, so it needs careful tests |
| Keycloak in a container | Standard and free, but about 1 GB more memory and all accounts would have to move |
| Auth0, Microsoft Entra or similar | An account elsewhere, personal data leaves the computer, later costs |
| Token addresses of ASP.NET Identity | Not Authorization Code with PKCE. Microsoft describes them for simple cases |
| The website's cookie inside the app | The app would have to ask for the password. Refused |

## How signing in works
```mermaid
sequenceDiagram
  participant App
  participant Browser as Phone's browser
  participant Server as Our sign-in server
  App->>App: makes a random secret, keeps it
  App->>Browser: opens the sign-in page with a fingerprint of the secret
  Browser->>Server: email, password, code from the authenticator
  Server-->>Browser: one-time code, good for one minute
  Browser-->>App: hands over the one-time code
  App->>Server: one-time code and the secret
  Server-->>App: short-lived access, and a renewal token
```
If another app steals the one-time code, it is useless without the secret. That is PKCE.

**The app never sees a password.** Therefore these pages open in the phone's own browser (a Custom Tab), and not in the app: signing in, accepting an invitation, finishing a reset, setting up two steps, changing the password. The international rule for native apps (RFC 8252) asks for exactly this. This is no WebView: the app cannot read what happens there.

## Tokens
| Rule | Choice |
|---|---|
| Kind | Random references without content. Their meaning is only in our database |
| Access token | 5 minutes |
| Renewal token | Changes at every use. An old one that appears again ends the whole session |
| Tied to | The same session record that the website uses. Ending it ends both at once |
| Session time | As on the website: 30 minutes without use, 8 hours in total |
| Rights | Never in the token. Read from the database at every request, as today |
| Two steps | The session knows whether two steps were used, exactly as now |
| Browser | The browser's own session ends as soon as the app has its code, so nobody stays signed in there |

Checking for news in the background must not keep a session alive. The app asks only while a screen is open and used.

## Anti-forgery
Today **no** address may change something without an anti-forgery token, and we promised that nothing can opt out. The app can follow this rule without a change: it fetches the token like the website does. It costs one small extra request for each change. **Recommendation:** keep the rule. If it proves too slow, a change is a separate decision with its own test.

A request that carries both a cookie and a token is refused, so that nobody can mix two identities.

## On the phone
| Protection | How |
|---|---|
| Biometric lock | Fingerprint or face opens the renewal token's key in the Keystore. It only unlocks; it never replaces signing in |
| Without a screen lock on the phone | The token is not stored, so the person signs in every time |
| App goes to the background | Content is covered at once; locked after 1 minute, adjustable up to 5 |
| Screenshots and screen recording | Blocked in the release version. The demonstration version allows them, because scrcpy would probably show a black picture |
| Final steps | Payments, suspending, publishing a plan and large decisions ask for the phone's lock once more. This is a local check; the server's own rules stay the real ones |
| Backups | Off |
| Logs | No data of a person, no token, no address of a record |
| Clipboard | Recovery codes and links are never copied by the app. Codes of an authorization can be copied on purpose |
| Certificate | Android checks it. The test version also trusts our local certificate; the release version cannot |
| Pinning a certificate | Not now: there is no public server. Decide before publishing |
| Changed phones (root) | A hint, no lock. Such checks can be bypassed and block honest people. The server protects the data |
| Google's Play Integrity | Not used. It needs a Google account and the store |

## Documents
- Camera pictures are scaled, and place and device data are removed before sending.
- The server checks content, scans and encrypts, as today. The app's checks are only a comfort.
- Opening happens inside the app. "Save a copy" exists only after a warning, because the file then leaves our control.

## Changes on the server (M02)
1. OpenIddict, with PKCE required, one known app, and fixed return addresses.
2. A second way to recognize a person: the token leads to the same `Actor` as the cookie.
3. Two database migrations for its tables, after a tested backup.
4. The front door passes the new sign-in addresses on.
5. New rules in `access-rules.txt`; the test that tries every address then does it twice, by cookie and by token.

## Sources
- OpenIddict: https://documentation.openiddict.com/introduction and https://github.com/openiddict/openiddict-core
- PKCE there: https://documentation.openiddict.com/configuration/proof-key-for-code-exchange
- RFC 8252: https://www.rfc-editor.org/rfc/rfc8252
- Browser sign-in in MAUI: https://learn.microsoft.com/en-us/dotnet/maui/platform-integration/communication/authentication
- Secure storage: https://learn.microsoft.com/en-us/dotnet/maui/platform-integration/storage/secure-storage
