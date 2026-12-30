# EC-02 research: how eye care insurance works in Nigeria

Researched on 30 December 2026, from public pages only. No insurer portal was opened, no HMO was contacted, and no patient data was used. This is not legal advice.

**How to read it.** Each finding has one label:

| Label | Meaning |
|---|---|
| **Official** | From a law, a regulator or a standards body |
| **Reported** | The press describes an official rule; I could not read the original |
| **Insurer** | One insurer's own published rule. Others differ |
| **Common** | Seen in several secondary sources. Not proven |
| **Our choice** | A product decision for ZubeClaim AI |

## The ten findings that matter
| # | Finding | Label | What it means for us |
|---|---|---|---|
| 1 | HMOs must answer a request for an authorization code within **one hour**, and give reasons if they refuse. After that hour the clinic treats the patient and informs the NHIA. In force since 1 April 2025 [R1, R2] | Reported | Show a clock on every request. Our late-request rule fits; the one-hour clock is missing |
| 2 | In an emergency, treatment starts without a code. The code is obtained within **48 hours** [R1] | Reported | We allow 14 days. The insurer should be able to choose |
| 3 | HMOs and clinics must **keep records** of every request and answer [R1] | Reported | We already do |
| 4 | Paying providers late is an **offence** under section 48(1)(c) and (d) of the NHIA Act 2022. The number of days is in the Operational Guidelines [R3] | Official | Clinics need to see how old an unpaid claim is. We could not read the number of days, so it must be a setting |
| 5 | The scheme's price list has a section for optometry (24 items) and several for ophthalmology. Prices are from October 2021. It lists low-priced spectacles, frame and lens, "1 in not less than 18 months", for NGN 10,000 [R4] | Official | A public, realistic pattern for our made-up plans. Frame and lens count as **one** thing |
| 6 | Some items are priced **per eye**, such as OCT and foreign body removal. Others have separate prices for one or both eyes [R4] | Official | Our claims cannot say which eye |
| 7 | Optical limits are **limits inside limits**. Reliance: eye care up to NGN 15,000 a year, and inside it lenses and frames up to NGN 5,000 once every 2 years [R5] | Insurer | We cannot express this today |
| 8 | "Every two years" applies to **money**, too. Bastion: lenses and frames "biennial", NGN 5,000 to 45,000 by plan. Avon Life Plus: eye test, frames and lenses together NGN 7,500, after 12 months, replaceable every two years [R6, R7] | Insurer | Our money limits start again with each plan version. That would pay too early |
| 9 | Published limits are **per person**, also in family plans [R5, R6, R7] | Insurer | Limits shared by a family are not needed now |
| 10 | Avon pays optical care only after a **referral** by the patient's own doctor [R7] | Insurer | A place to record a referral is useful; a referral system is not |

## How it works in practice
### Coverage and identity
- **Leadway Health** accepts the member number, the card in its app or the physical card. Members receive their number within 24 hours and the card within a week [R8]. *Insurer.* A patient without a card is therefore normal, not an exception.
- **Dependants.** The national scheme's 2005 guidelines covered the employee, a spouse and four biological children under 18 [R9]. Leadway describes the same standard for companies [R8]. The 2005 text is old, so use it only as a pattern.
- The NHIA's programme for maternity emergencies requires the National Identity Number in claims [R10]. **We must never collect a real one.**

### Authorization
- **Leadway:** everything except general consultation, routine investigations and emergencies needs authorization. Providers ask in an online portal, open day and night [R8]. *Insurer.*
- **Bastion:** some procedures and specialist treatments need it; for primary care the provider portal handles it automatically [R11]. *Insurer.*
- **Reliance:** providers send requests in its portal, no longer by phone or email. Emergencies need no approval in the first 24 hours [R12]. *Insurer, read through a search summary.*
- **Avon** promised in July 2025 to answer hospital requests within nine minutes [R13]. *Insurer, read through a search summary.*
- In May 2025 the NHIA's inspectors found about 70% of answers in time at one Abuja hospital and full compliance at another, where a delay came from the hospital's own slow upload [R2]. *Reported.*

**An honest correction to our story.** The founder's experience of unanswered phone calls is real. But several large HMOs now have portals. The problem today is therefore more often **many different portals and rules**, retyping, and unclear optical limits, than the phone alone. Our website should not say that all HMOs still work by phone.

### Claims and payment
- The NHIA has a procedure for claims in its **maternity** programme: weekly submission, itemized services, payment within 14 days for verified claims, and a **payment advice per batch with reasons for each rejected item** [R10]. *Official, for that programme only.* The 14 days are not a rule for eye care.
- The 2023 Operational Guidelines contain claims steps, a timeline, conditions for denial and claims appeals (sections 2.13.2 to 2.13.7). The NHIA's public file holds only the first pages, so **we could not read these rules** [R14]. *Gap.*
- Common reasons for rejection: clinic outside the network, no authorization, excluded benefit, waiting period, unpaid premium, missing documents, limit used up [R15]. *Common.*
- One claims company reports 56 days on average to process a claim in 2025, down from 81 in 2024 [R16]. *Its own, unverified numbers.*
- A survey of 40 optometry practices, published in 2016, found that about two thirds took part in health insurance and most preferred private schemes, because the national scheme offered few optometry services [R17]. *Study, small and old, read through a search summary.*

### Spectacles in the national scheme: sources disagree
The 2005 guidelines exclude spectacles [R9]. The 2021 price list includes low-priced ones [R4]. A search summary of the NHIA's own page says low-priced spectacles are included and contact lenses are not. **Our choice:** never state a rule of the national scheme in the product. Made-up plans only.

## Privacy law
| Rule | Label |
|---|---|
| Health status is sensitive personal data. Processing it needs a ground from section 30, such as consent, or medical care by somebody with a duty of confidentiality [R18] | Official |
| A data protection impact assessment is **mandatory and filed** with the Commission when sensitive data is processed (GAID 2025) [R19] | Official |
| An organization is of "major importance" if, among other cases, it processes data of more than 200 people in six months, and must then register [R19] | Official |

None of this applies to made-up data. All of it applies before the first real patient. A lawyer must confirm it.

## Technical standards
**HL7 FHIR** is the international language for health data.

| Our idea | FHIR | State of the standard |
|---|---|---|
| Coverage check | CoverageEligibilityRequest and Response. It even has a field for "authorization required" [R20] | Trial use, maturity 2 of 5 |
| Authorization | Claim with use *preauthorization*, answered by ClaimResponse with `preAuthRef` and `preAuthPeriod` [R21] | Trial use, maturity 2 |
| Claim and decision | Claim, ClaimResponse | Trial use |
| Quotation | Claim with use *predetermination* [R22] | Trial use |
| Payment advice | PaymentReconciliation [R22] | Trial use |
| Spectacle prescription | VisionPrescription, with values for each eye [R23] | Trial use, maturity 3 |

- **Nigeria:** the Digital in Health Initiative keeps a *Nigeria Core* guide with profiles for coverage, claims and answers. It is a **draft, version 0.0.0**, based on FHIR 4.0.1 [R24]. *Official body, unfinished document.*
- **FHIR 6** was still in ballot in 2026 [R25]. The version Nigeria uses is 4.0.1.
- I found **no** public eligibility or authorization interface of Avon, Bastion, Leadway or Reliance. A Nigerian claims company, Curacel, publishes an interface for sending claims [R26]. Using any of them needs a contract.

**What this means:** our data already matches FHIR's ideas well. Building a FHIR interface now would connect to nobody. Keep a mapping table, and build the interface with the first real partner.

## What I could not find out
1. The legal number of days for paying a clinic. Ask the NHIA for the full 2023 guidelines, pages 60 to 63.
2. Whether HMOs pay different prices to different clinics for the same optical service. **You know this from your own work; please tell me.**
3. Published exclusions for lens coatings, tints or progressive lenses in Nigerian plans.
4. Whether any HMO shares an optical limit between family members.

## Sources
All opened on 30 December 2026.

| ID | Source |
|---|---|
| R1 | Daily Trust, "How new NHIA guidelines to HMOs will reduce delay", https://dailytrust.com/how-new-nhia-guidelines-to-hmos-will-reduce-delay-in-access-to-healthcare-for-enrollees/ |
| R2 | Nairametrics, 4 May 2025, https://nairametrics.com/2025/05/04/nhia-commences-compliance-monitoring-on-one-hour-deadline-for-hmo-pre-authorization-codes |
| R3 | NHIA Act 2022, official gazette copy, section 48, https://www.nhia.gov.ng/wp-content/uploads/2024/03/NHIA-Act-2022-Gazetted-Copy.pdf |
| R4 | NHIS Professional Fee-for-Service Price List, October 2021, https://www.nhia.gov.ng/download/professional-fee-for-service-price-list/ |
| R5 | Reliance HMO retail benefits plan, undated, https://cdn.reliancehmo.com/files/reliance_hmo_retail_benefits_plan.pdf |
| R6 | Bastion individual and family plans, version 9, January 2023, https://bastionhmo.com/wp-content/uploads/2023/01/Bastions-Individual-and-Family-Plan-_version-9.pdf |
| R7 | Avon HMO Life Plus and Couple plans, October 2021, https://avonhealthcare.com/wp-content/uploads/2024/01/Life_Plus_Plan_October-2021.pdf |
| R8 | Leadway Health FAQ, https://leadwayhealth.com/faq/ |
| R9 | NHIS Operational Guidelines, October 2005, https://nigeriahealthwatch.com/wp-content/themes/NigeriaHealthWatch/resources/772.pdf |
| R10 | NHIA SOP for claims submission, review and payment (CEmONC programme), https://www.nhia.gov.ng/download/standard-operating-procedure-for-claims-submission-review-and-payment/ |
| R11 | Bastion individual and family plan FAQ, https://bastionhmo.com/?p=12450 |
| R12 | Reliance Health, PA codes explained, https://getreliancehealth.com/nigeria/hmo-pre-authorisation-codes/ (summary only) |
| R13 | Avon HMO, service promise, https://avonhealthcare.com/?p=8530 (summary only) |
| R14 | NHIA Operational Guidelines 2023, public file with 22 pages, https://www.nhia.gov.ng/download/nhia-operational-guidelines-2023/ |
| R15 | nairaCompare, 28 May 2026, https://nairacompare.ng/blogs/why-health-insurance-claims-get-rejected-in-nigeria |
| R16 | Techpoint Africa, 12 May 2026, https://techpoint.africa/insight/how-healthcare-claims-works-in-nigeria/ |
| R17 | Akinlabi and Aghedo, optometric practices in health insurance, https://www.ajol.info/index.php/jmbr/article/view/144681 (summary only) |
| R18 | Nigeria Data Protection Act 2023, sections 30 and 65, https://ncc.gov.ng/media/801/view |
| R19 | NDP Act General Application and Implementation Directive, 20 March 2025, https://ndpc.gov.ng/wp-content/uploads/2025/07/NDP-ACT-GAID-2025-MARCH-20TH.pdf |
| R20 | https://hl7.org/fhir/R4/coverageeligibilityresponse.html |
| R21 | https://hl7.org/fhir/R4/claimresponse.html |
| R22 | https://hl7.org/fhir/financial-module.html |
| R23 | https://hl7.org/fhir/R5/visionprescription.html |
| R24 | https://github.com/digitalhealth-gov-ng/Nigeria-Core |
| R25 | HL7 FHIR 6 downloads page and secondary articles, https://hl7.org/fhir/6.0.0-snapshot1/downloads.html (summary only) |
| R26 | https://docs.curacel.co/reference/health-claims-api-intro (summary only) |

"Summary only" means that I read a search engine's extract, not the page itself. Plan documents are old; insurers change their plans. Nothing here may be shown in the product as an insurer's current rule.
