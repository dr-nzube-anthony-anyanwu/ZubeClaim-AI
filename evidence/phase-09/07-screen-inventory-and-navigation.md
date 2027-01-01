# 07 Screens and navigation

## Shape of the app
- **Phone:** a bar at the bottom with at most four places and **More**. The bell, the organization and the account stand at the top.
- **Tablet, or a phone held sideways:** the same places in a column at the left. List and detail stand side by side.
- **Back** always goes one step back and never loses typed text without asking.
- The menu comes from the same rules as on the website. It is only a comfort; the API decides.

## Menu for each workspace
| Workspace | Bottom bar | Under More |
|---|---|---|
| Front desk | Home, Work, Check cover, Visits | Account |
| Insurance desk | Home, Work, Visits, Claims | Check cover, Authorizations, Outside insurers, Account |
| Billing | Home, Work, Claims, Money | Account |
| Clinic administrator with all duties | Home, Work, Visits, Claims | Check cover, Authorizations, Outside insurers, Money, Questions, Activity, Staff, Account |
| Insurer administrator | Home, Claims, Plans, Members | Authorizations, Clinics, Payments, Questions, Activity, Staff, Settings, Account |
| Claims reviewer | Home, Authorizations, Claims, Plans | Account |
| Settlement officer | Home, Payments, Claims | Account |
| Auditor | Home, Claims, Payments, Activity | Authorizations, Plans, Questions, Account |
| Member | My cover, Claims, Card (M15), Account | Requests, estimates, who asked |
| Parent or guardian | As a member, with the child's name to choose at the top | The child's pages |
| Platform operator | Requests, Organizations, Health, Activity | Staff, Account |

A clinic employee with two duties sees both sets. Members with a job at a clinic see **My cover** as a place of its own.

## Screens
| Group | Screens | Step |
|---|---|---|
| Start | Welcome, for clinics, for insurers, for members, privacy, terms, security, accessibility, no connection, app too old | M01, M02 |
| Joining | How to join, ask for access, request received, signing in (browser), locked | M02 |
| Frame | Dashboard, notices, all work, hand over, account, switch organization, not for your role, session ended | M03 |
| Member | My cover, plan, benefits, services, claims, claim, appeal, requests, estimates, who asked, children, child | M04 |
| Cover and visits | Check cover, answer, visits, visit, edit services, cover again, close | M05 |
| Benefits and estimates | All benefits, estimates, make one, compare, choose, print | M06 |
| Authorizations | List, request, new request, answer, treated, files, decide, second approval, take back | M07 |
| Files | Camera, choose a file, sending, viewer | M07 |
| Claims, clinic | List, claim, edit services, link an authorization, complete?, send, accept, appeal | M08 |
| Claims, review | Take, ask, decide, second approval, hints, document beside claim, summary | M09 |
| Payments | Ready to pay, payments, payment, reversal, ledger, compare | M10 |
| Outside insurers | Answers, new answer, record, proof, check, doubt, end, own list | M11 |
| Money | Sums inside, sums outside, differences, unpaid, note money, notes, bills | M12 |
| Insurer administration | Plans, version, benefit, service, copy, publish, clinics, contract, members, member, enroll, accounts, guardians, settings | M13 |
| Organization and platform | Staff, invite, duties, questions, activity, requests, organizations, add, health | M14 |
| Only on a phone | Card, lock settings, appearance | M02, M15 |

About 110 screens. Each line of the [parity matrix](02-mobile-feature-parity-matrix.md) belongs to one of them.

## Hard screens, and how they become easy
| On the website | On a phone | On a tablet |
|---|---|---|
| Claim with documents, hints and decision side by side | Sections with a fixed line at the bottom that shows the next step | Claim at the left, document or decision at the right |
| Plan table with 6 columns | Plan, then benefit, then its services | The table |
| Benefit with 11 settings | Three short steps and a sentence that says what it means | One page |
| Money that arrived for many claims | First the amount, then ticks; "not matched" stays in view | One page |
| Comparing two estimates | Swipe, with the difference in one sentence | Side by side |

## A day at the front desk
1. Unlock with a fingerprint. Home says "2 visits open".
2. **Check cover:** insurer, member number, birth date, day.
3. The answer fills the screen: word, colour and reason.
4. **Start a visit,** add two services, **Save**.
5. **Cost estimate,** turn the phone to the patient, **The patient agrees**.
6. **Hand over** to the insurance desk.
