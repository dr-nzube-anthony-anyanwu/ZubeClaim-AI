# Phase 06 learning notes

For Dr. Tony. Each part gives one threat, the control, a test that tries to break it, and something to try.

## 1. Show less, by design
- **Threat:** a member opens their claim and also receives internal remarks, because the program sent everything and the page only hid part of it.
- **Control:** the database prepares a separate, smaller answer for members. What is not in the answer cannot leak.
- **SQL:** a `SECURITY DEFINER` function runs with its owner's rights, like a clerk who fetches one paper for you instead of giving you the key to the archive.
- **Test:** `Internal_steps_names_and_documents_never_reach_the_member`.
- **Try it:** as the member, press F12 in the browser, open **Network**, and read what the website receives.

## 2. Secrets hide in numbers too
- **Threat:** the claim says "being reviewed", but "used this year" jumps by NGN 270,000. The member now knows the hidden decision.
- **Control:** amounts and counts leave out what is still hidden.
- **In a company:** this is called an *inference* leak. Reports and dashboards are where it usually happens.
- **Test:** the same test checks the used amount; `Home_page_numbers_are_real_and_stay_inside_the_organization` checks the counts.

## 3. Rights are checked on every request
- **Threat:** an organization is suspended, but its staff keep working until they sign out.
- **Control:** the cookie holds no rights. The API reads them from the database each time.
- **C#:** a *policy* is a named rule, such as `Policies.OwnRecords`, attached to an address with `.RequireAuthorization(...)`.
- **Test:** `Suspending_an_organization_stops_its_staff_at_once_and_can_be_undone`.

## 4. Never trust the clock for order
- **What happened:** this computer's clock jumped back six seconds during a test, and a claim showed the question before the submission.
- **Control:** each step gets a number. Time is for people; numbers are for order.
- **C#:** `TimeProvider` lets a test use its own clock, here one that jumps back.
- **Test:** `History_keeps_its_order_when_the_computers_clock_jumps_back`.

## 5. A page that looks right can still be wrong
- **What happened:** buttons said "Remove report.pdf" for screen readers in our code, but blind users heard only "Remove". Our style name `hidden` already meant something else in the styling library.
- **Control:** a real browser reads the pages the way assistive software does, on three screen sizes.
- **Test:** `every page is readable, labelled and fits phone, tablet and computer`.
- **Try it:** open the website, put the mouse away, and sign in with Tab and Enter only.
