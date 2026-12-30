# EC-02: what ZubeClaim AI can already do

Checked on 30 December 2026 against the code at commit `8f5734f`: 115 API addresses, 56 tables, 24 migrations, the pages, and the tests. Last complete run: 591 tests passed in two clean builds.

**The main message:** the hard part exists. Of nine proposed workstreams, two are mostly built, five are partly built, and only the insurers outside ZubeClaim and the integrations are really new.

## Built and tested
| Ability | Where | Proof |
|---|---|---|
| Clinics and insurers request access; a person checks them | `AccessRequestService` | `AccessRequestTests` |
| Seven roles with two-step sign-in; one person can work in several organizations | `Roles.cs` | `SeparationTests` |
| Dated plans, price limits, shares, waiting periods up to 730 days, exclusions | `InsurancePlan.cs` | `CoverageRuleTests` |
| Benefits with a money limit and "pieces in months", also across renewals | `PlanBenefit.cs`, `benefit_room` | `BenefitLimitTests` |
| Contracts between insurer and clinic, checked for the date of care | `ProviderContract.cs` | `EligibilityTests` |
| Coverage check and full overview, with a record of every look; the patient sees who asked | `EligibilityService` | `BenefitOverviewTests` |
| Authorization: ask, question, approve, part, refuse, second person, late request, cancel, expiry, benefit set aside | `AuthorizationService` | `AuthorizationTests`, `AuthorizationSafetyTests` |
| Claims with versions, documents, questions, decisions, acceptance and appeals | `ClaimService` | `ClaimLifeTests` |
| Payments by two officers, ledger, reversal, comparison with the payment service (all simulated) | `SettlementService` | `SettlementTests`, `ReconciliationTests` |
| Dashboards, activity record, questions about totals | `InsightService`, `SafeQuestion` | `InsightTests`, `QuestionTests` |
| Reading bills, hints, summaries. No decision by a computer | `ai-services`, `HintRules` | `ClaimCheckTests`, `SummaryTests` |

## Built, but smaller than it looks
These are the limits I found by reading the code. Two of them come from my own recent work.

| # | Limit today | Why it matters |
|---|---|---|
| L1 | **A claim can use only one authorization** (`claims.authorization_id`) | If the doctor orders another scan during the visit, the clinic needs a second claim |
| L2 | **A service belongs to at most one benefit** | "Eye care 15,000, of which glasses 5,000" cannot be written down |
| L3 | **Money limits start again with each plan version** | "7,500 every two years" would be paid every year |
| L4 | **Pieces are counted one by one** | A frame and two lenses are three pieces. "One pair of glasses every two years" cannot be said simply |
| L5 | **No line says which eye** | Two scans, one per eye, look like a repeated bill |
| L6 | **One price per plan for all clinics** | Contracts hold only dates. Different agreed prices are impossible |
| L7 | **The clinic types services again** on the claim, although the plan and the authorization already hold them | Exactly the repeated typing we want to remove |
| L8 | Nothing connects a check, a request and a claim as **one visit** | Staff must remember what belongs together |
| L9 | Family members are separate people without a link | The parent cannot see a child's cover |
| L10 | No clock for waiting requests, and nobody is warned | The one-hour rule cannot be followed |
| L11 | Requests before treatment take no attached files; an insurer cannot withdraw an approval | Known limits of EC-01c |
| L12 | Clinics have two roles: administrator and clerk. Every clerk can do everything | An insurance desk and a receptionist cannot be separated |
| L13 | A clinic sees "paid", but cannot record what really arrived in its account | A difference stays invisible to the clinic |
| L14 | **Every insurer must use ZubeClaim** | In real life none does yet. This is the biggest gap between demonstration and daily work |
| L15 | Lists show the newest 200 | Too few for a busy hospital |

## What must not be touched
Accepted phases and their reports, published plans, submitted claims, decisions and ledger entries. Tenant separation in the API and the database, the design system, the ports, and the rule that people decide.
