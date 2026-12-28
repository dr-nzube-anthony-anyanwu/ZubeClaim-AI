# Phase 01 learning notes

For Dr. Tony. Each part covers what was built, why, the C# and .NET ideas, the security principle, its use in a real company, and how to test it yourself.

## 1. The solution
- **What:** four projects and a test project.
- **Why:** business rules (Domain) should survive a change of database or website, so they depend on nothing.
- **.NET ideas:** a *solution* (`.slnx`) groups *projects* (`.csproj`); each project compiles to one *assembly* (`.dll`). `Directory.Build.props` applies settings to all of them. `packages.lock.json` records the exact packages and their hashes.
- **Security:** a changed package no longer matches its lock file, so the restore stops.
- **In a company:** teams use these boundaries to review and change parts independently.
- **Try it:** add a reference from Domain to Infrastructure. The build stops because the reference becomes circular. Remove it afterwards.

## 2. Default deny
- **What:** every address needs a signed-in user unless it is explicitly public.
- **Why:** people forget security attributes. Here, forgetting one closes the door instead of opening it.
- **C# and .NET ideas:** *Middleware* is a chain of steps every request passes through, so the order in `Program.cs` matters. *Authentication* asks "who are you?" (401 when unknown); *authorization* asks "may you do this?" (403 when not allowed). `ClosedAuthenticationHandler` *inherits* from a .NET base class and *overrides* one method.
- **Security:** secure by default, least privilege.
- **In a company:** Phase 02 replaces the reject-all handler with real sign-in, and the policy stays.
- **Try it:** `curl -i http://127.0.0.1:8071/api/v1/foundation/protected` returns 401. Read `DefaultDenyTests.cs`.

## 3. Safe errors, logs and health
- **What:** one error format, one log line per request, and a request ID linking them.
- **Why:** support staff need to trace a problem; attackers should learn nothing from it.
- **C# and .NET ideas:** *dependency injection* means a class lists what it needs in its constructor and .NET supplies it. An *interface* such as `IDatabaseProbe` lets tests swap the real database for a fake. `async`/`await` frees the thread while waiting. `[LoggerMessage]` generates fast logging code at build time.
- **Security:** the log keeps `/claims/{id}`, never the real ID, because an address can identify a patient.
- **In a company:** *live* tells a platform whether to restart the program; *ready* tells it whether to send traffic. That is why a database outage must not stop the API: restarting it would not help.
- **Try it:** run `docker stop zubeclaim-postgres`, then call `/health/live` (200) and `/health/ready` (503). Start it again with `docker start zubeclaim-postgres`.

## 4. Settings and the database
- **What:** wrong settings stop startup with a clear message; an outage does not.
- **C# and .NET ideas:** the *options pattern* turns settings into a typed class, and `IValidateOptions` checks it. `NpgsqlDataSource` keeps a *pool* of open connections to reuse. `await using` closes resources even after an error.
- **Security:** the API's login can connect and nothing more. If the API were compromised, the attacker would still not be an administrator.
- **In a company:** separate accounts for running, changing and administering a database are standard audit requirements.
- **Try it:** read the refused commands in `RealDatabaseTests.cs`, such as `CREATE ROLE`.

## 5. The website
- **What:** a start page that shows the real state of the API.
- **Why:** it says "unavailable" unless the API clearly says "healthy".
- **Ideas:** *server components* run on the web server, so internal addresses never reach the browser. A *nonce* is a random value for one page load; the browser runs only scripts that carry it.
- **Security:** the website never decides who may see what. Several past Next.js advisories let attackers skip its request handling, so access rules belong only in the API.
- **Try it:** in the browser, press F12, open Network, select the page and read `content-security-policy`. Reload and see the nonce change.

## 6. Scans and the commit check
- **What:** automatic checks for secrets, vulnerable packages and risky code.
- **Idea:** a test proves what you thought of; a scanner looks for known mistakes you did not think of. Neither proves the code is safe.
- **In a company:** the same commands run on every pull request (CI), and a failure blocks the merge.
- **Try it:** `scripts/scan.sh`.

## Words to remember
| Term | Meaning |
|---|---|
| `record` | A short way to write a class that only carries data |
| `sealed` | This class cannot be inherited from |
| `partial` | The class is completed by generated code |
| `CancellationToken` | A signal to stop work, for example when the caller disconnects |
| `[Theory]` | One test run with several inputs |
