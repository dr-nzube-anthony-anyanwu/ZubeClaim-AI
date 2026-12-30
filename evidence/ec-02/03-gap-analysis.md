# EC-02: gap analysis

**States:** *Built*, *Partly*, *Missing*, *Redundant* (exists in another form, or not worth building), *Partner* (needs a contract with an outside organization).
**For whom:** *Portfolio* shows the idea convincingly now. *Commercial* matters only with real customers.
**L** numbers are the limits in [02](02-existing-capabilities.md), **S** numbers the proposed parts in [08](08-implementation-roadmap.md).

## Overview
| Workstream | State | My recommendation |
|---|---|---|
| EC-02a Organizations, staff, branches, queues | Partly | Duties and one work list. Leave branches for later |
| EC-02b Check-in, dependants, visits | Partly | **Build the visit.** It removes repeated typing |
| EC-02c Benefits and tariffs | Mostly built | **Build three missing optical rules** |
| EC-02d Authorization | Mostly built | A clock, a warning, a withdrawal, several per claim |
| EC-02e Quotations | Partly | One simple quotation with one alternative |
| EC-02f Several HMOs | Native built, external missing | **Build external insurers.** The most useful new idea |
| EC-02g Money overview | Partly | A page for clinics, mostly from data we have |
| EC-02h Integrations | Missing | Do not build yet. Keep a mapping table |
| EC-02i AI assistance | Partly | Readiness by plain rules now. AI later, if at all |

## EC-02a: organizations and work
| Feature | State | For whom | Part or reason |
|---|---|---|---|
| Clinic, insurer and platform separated | Built | Portfolio | — |
| Small clinic where one person does everything | Built | Portfolio | — |
| One person in several organizations | Built | Portfolio | — |
| Duties inside a clinic: front desk, insurance desk, billing | Missing (L12) | Portfolio | S4 |
| Work list for the clinic: what to do next, for whom | Partly: tiles only | Portfolio | S4 |
| Work lists for insurers | Built: take, hand back, tiles | Portfolio | — |
| Passing work to a colleague | Partly: only insurers | Commercial | S4 |
| Branches with a combined view | Partly: one organization per branch | Commercial | Later |
| Freely designed roles and workflows per customer | Missing | Commercial | **Avoid.** Fixed duties are safer and testable |
| Operating model as a setting ("small", "hospital") | Redundant | — | Duties already give this. A small clinic gives one person all duties |

## EC-02b: arrival and membership
| Feature | State | For whom | Part or reason |
|---|---|---|---|
| Confirm a member by number and birth date | Built | Portfolio | — |
| Protection against guessing members | Built | Portfolio | — |
| Patient sees own number and plan, instead of a card | Built (**My cover**) | Portfolio | — |
| Contract with the clinic checked | Built | Portfolio | — |
| Insurance visit that holds check, requests and claim together | Missing (L8) | Portfolio | **S2** |
| Services taken over instead of typed again | Missing (L7) | Portfolio | **S2** |
| Dependants linked to the main member | Missing (L9) | Portfolio | S2 |
| Patient checks in with a phone or QR code | Missing | Commercial | Later, with Phase 09 |
| Search by name, phone number or NIN | Missing on purpose | — | **Avoid.** It would let clinics browse people. NIN is forbidden here |
| Referral noted on a visit | Missing | Portfolio | S2, one optional field |

## EC-02c: benefits and prices
| Feature | State | For whom | Part or reason |
|---|---|---|---|
| Plan versions, price limits, percentage or fixed share | Built | Portfolio | — |
| Yearly limit, benefit limit, pieces per months, waiting, exclusions | Built | Portfolio | — |
| Limit inside a limit: eye care and, inside it, glasses | Missing (L2) | Portfolio | **S1** |
| Money limit per number of months | Missing (L3) | Portfolio | **S1** |
| "One pair of glasses" counted once | Missing (L4) | Portfolio | **S1** |
| Right eye, left eye, both | Missing (L5) | Portfolio | **S1** |
| Different price for each clinic | Missing (L6) | Commercial | Left out. Owner's assumption: the same price for every clinic (D3). Can be added later |
| Waiting period per service | Built | Portfolio | — |
| Limit shared by a family | Missing | — | **Avoid.** Published plans give limits per person |
| Import of a real HMO's plan | Missing | Commercial | **Avoid** without that HMO's permission |

## EC-02d: authorization
| Feature | State | For whom | Part or reason |
|---|---|---|---|
| Request, question, partial approval, refusal, second person | Built | Portfolio | — |
| Expiry, cancellation, benefit set aside, messages | Built | Portfolio | — |
| Late request after urgent care | Built, fixed at 14 days | Portfolio | S4 makes it a setting |
| Several authorizations for one claim | Missing (L1) | Portfolio | **S2** |
| Clock with a one-hour target and a warning | Missing (L10) | Portfolio | S4 |
| Clinic records "no answer in time, we treated the patient" | Missing | Portfolio | S4 |
| Attached file on a request | Missing (L11) | Portfolio | S4. The safe document store exists |
| Insurer withdraws an unused approval | Missing (L11) | Portfolio | S4, never after treatment |
| Authorization of the consultation itself | Redundant | — | Already possible: mark the consultation in the plan |
| Extra approval stages, freely configured | Missing | Commercial | **Avoid.** Two people for large amounts is enough |
| Referral between clinics | Missing | Commercial | Later. Avon's rule needs only a note |
| Automatic approval of simple requests | Missing on purpose | — | **Avoid.** People decide |
| SMS, email or WhatsApp messages | Missing | Commercial | Later. Needs a paid service and privacy review |

## EC-02e: optical quotation
| Feature | State | For whom | Part or reason |
|---|---|---|---|
| What the insurer and the patient pay for one service | Built | Portfolio | — |
| Quotation for a whole pair of glasses | Missing | Portfolio | S5 |
| One alternative beside it | Missing | Portfolio | S5 |
| Coatings and tints as own services | Built: they are ordinary services | Portfolio | Example data only |
| Patient agrees to the own share | Missing | Portfolio | S5: recorded by the clinic, no signature |
| Prescription values: sphere, cylinder, axis | Missing | — | **Avoid.** That is a medical record and belongs to clinic software |
| Stock, frame catalogue, orders to laboratories | Missing | — | **Avoid.** Another product |
| Collecting the patient's money | Missing | Commercial | Later. Now we only show the amount |

## EC-02f: several HMOs
| Feature | State | For whom | Part or reason |
|---|---|---|---|
| Insurers that work on ZubeClaim | Built | Portfolio | — |
| Insurers outside, recorded by the clinic | Missing (L14) | Portfolio | **S3** |
| Outside approval with source, time, person, way and proof | Missing | Portfolio | **S3** |
| A second person at the clinic compares the proof | Missing | Portfolio | **S3** |
| One list of all work, whatever the insurer | Missing | Portfolio | **S3** |
| Insurers connected by an interface | Missing | Commercial | Partner |

## EC-02g: money
| Feature | State | For whom | Part or reason |
|---|---|---|---|
| Paid, waiting, refused as totals | Built | Portfolio | — |
| Ledger and comparison for the insurer | Built | Portfolio | — |
| Age of unpaid claims: 0–30, 31–60, 61–90, over 90 days | Missing | Portfolio | S6. The dates exist |
| Reasons for refusals, by insurer | Partly: reason codes exist | Portfolio | S6 |
| How long insurers need to answer | Partly: times exist | Portfolio | S6 |
| Clinic records what really arrived; differences are shown | Missing (L13) | Portfolio | S6 |
| Payment advice for several claims at once | Missing | Commercial | S6, small version |
| Bank connection, accounting, invoices, taxes | Missing | Commercial | **Avoid.** Accounting software exists |
| Payment for a fixed number of members (capitation) | Missing | Commercial | Later. Eye care is mostly paid per service |

## EC-02h: integrations
| Feature | State | For whom | Part or reason |
|---|---|---|---|
| Protection against sending twice | Built inside | Portfolio | — |
| Work lists with a limited number of tries | Built inside | Portfolio | — |
| FHIR mapping on paper | Prepared in [06](06-proposed-architecture.md) | Portfolio | Done with this plan |
| Pretend HMO that refuses, delays and repeats answers | Partly: the pretend payment service does this | Portfolio | Optional, after S6 |
| Real connector | Missing | Commercial | Partner |
| Exchange platform for all insurers | Missing | Commercial | **Avoid** |

## EC-02i: AI
| Feature | State | For whom | Part or reason |
|---|---|---|---|
| Reading printed bills, hints, summaries with sources | Built | Portfolio | — |
| "Is this claim complete?" before sending | Partly: missing authorization is shown | Portfolio | S5, plain rules. No AI needed |
| Warning about likely refusal | Partly | Portfolio | S5, plain rules: limit, waiting, date, price |
| Explaining a benefit in simple words | Built as fixed texts | Portfolio | AI adds cost and risk, not clarity |
| Drafting the reason of a request | Missing | — | **Avoid.** It would send medical words to a model |
| Reading a policy document and suggesting plan rules | Missing | Commercial | Later. Every line confirmed by a person |
| Hints for payment differences | Missing | Commercial | Plain rules in S6 are enough |
| AI that approves, refuses, changes benefits or pays | Missing on purpose | — | **Never** |

## Work we can avoid
Fourteen things look useful and are not worth building now: configurable workflows, an operating-model setting, search by name or NIN, family limits, extra approval stages, automatic approval, prescription values, a frame catalogue, accounting, an exchange platform, a FHIR server, real HMO plans, AI drafting of medical reasons, and AI explanations of benefits.
