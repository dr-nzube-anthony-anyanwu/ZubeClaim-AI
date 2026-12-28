# Phase 02 learning notes

For Dr. Tony. Each part gives one threat, the control, a test that tries to break it, and something to try.

## 1. Signing in
- **Threat:** someone guesses or steals a password.
- **Control:** long passwords, a lock after 5 failures, a code from your phone, and the same answer for every failure so an attacker cannot learn which emails exist.
- **C# and .NET:** `AccountService` uses `UserManager` from ASP.NET Core Identity. We never write our own password hashing. `EncryptedUserStore` *overrides* two methods of a .NET class to encrypt secrets.
- **Test:** `SignInTests.Two_step_codes_are_required_and_work_once`.
- **Try it:** enter a wrong password, then a made-up email. Both messages are the same.

## 2. Sessions
- **Threat:** a copied cookie keeps working after you sign out.
- **Control:** the cookie is only a ticket number. The real session is in the database and is checked every time.
- **C# and .NET:** `OnValidatePrincipal` is an *event*: .NET calls our method at the right moment.
- **In a company:** when someone leaves, access must end now, not in 8 hours.
- **Test:** `Sign_in_sets_a_protected_cookie_and_sign_out_ends_it` replays a stolen cookie.

## 3. Keeping organizations apart
- **Threat:** Hospital A changes an ID in the address and reads Hospital B's data. This is the most common serious API flaw.
- **Control:** the API checks, then the database checks again. PostgreSQL calls this *row-level security*: it adds a hidden filter to every query.
- **C# and .NET:** `ActorTransaction` takes a function (`Func<...>`) and runs it inside a transaction that knows who is asking.
- **Test:** `RowSecurityTests` skips our API and talks to the database as an attacker would. We also deleted the API's check in a copy: the database still showed the attacker nothing.
- **Try it:** sign in as the eye clinic administrator. You cannot see the hospital anywhere.

## 4. Requests from other websites
- **Threat:** you are signed in, and another site makes your browser send a change (CSRF).
- **Control:** every change needs a token that only our pages can read.
- **C# and .NET:** `RequestForgeryMiddleware` covers every address, so no feature can forget it.
- **Test:** `A_change_without_a_valid_token_is_refused_even_when_signed_in`.

## 5. Database changes
- **What:** a *migration* is a numbered change to the tables, kept in Git, so every computer gets the same database.
- **Why two accounts:** the API can use the tables but cannot change them. A flaw in the API cannot remove the rules.
- **Read:** `Migrations/..._RowSecurity.cs`. The comments explain each rule.

## Words to remember
| Term | Meaning |
|---|---|
| Authentication | Who are you? (401 if unknown) |
| Authorization | May you do this? (403 if not) |
| Tenant | One organization in a shared system |
| Entity Framework Core | Turns C# objects into database rows and back |
| `switch` expression | A compact way to choose a value, used for the role rules |
| TOTP | The 6-digit code that changes every 30 seconds |
