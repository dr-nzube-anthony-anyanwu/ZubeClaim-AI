# EC-02 S2b learning notes

For Dr. Tony. Each part gives one threat, the control, a test that tries to break it, and why companies care.

## 1. "Me" and "my child" are two different things
- **Threat:** the quick way is to add children to the list "my records". Then two people's money and claims stand on one page, and every old function that asks "is this me?" suddenly says yes for a child.
- **Control:** "me" was not changed. A page about a child says so in every request, and the database looks for a valid link each time.
- **In a company:** do not stretch the meaning of a word that many parts of a program already use. Add a new one.
- **Test:** `Verified_parent_sees_what_the_child_sees_and_nothing_mixes`.

## 2. A wish is not a permission
- The website tells the database "I want to see this child". That is only a wish.
- **Threat:** somebody changes the child's number in the address.
- **Control:** the database gives an answer only if a link exists, has not ended, belongs to this person, and the child is under 18.
- **Test:** `Other_families_other_insurers_and_staff_see_no_child`.

## 3. Time that ends by itself
- **Threat:** a nightly job should end access on the 18th birthday. One night the job does not run.
- **Control:** there is no job. The age is calculated on every request, with the day in Lagos.
- **A detail:** somebody born on 29 February has no birthday in most years. Our code and the database both say 28 February. Without a test they could have disagreed by a day.
- **Test:** `Child_turns_18_on_the_same_day_in_our_code_and_in_the_database`.

## 4. Give access to a person, not to a place
- **Threat:** the parent's insurance record gets a new account, perhaps because the first email was wrong. The new person inherits the child.
- **Control:** the link remembers which person was checked. When that account ends, the link ends too.
- **In a company:** this is why a new employee must not simply receive the login of the one who left.
- **Test:** `Access_ends_with_the_link_the_account_or_the_eighteenth_birthday`.

## 5. Conflict of interest
- **Threat:** a claims reviewer approves the claim of their own child. A finance officer pays it.
- **Control:** both are refused, and so are second approvals and authorizations. Ending the link first does not help, because the old link still counts here. An administrator cannot verify a link for themselves.
- **In a company:** auditors call this *segregation of duties*.
- **Test:** `Staff_never_decide_confirm_or_pay_for_their_own_child_even_after_the_link_ended`.

## 6. An old lock that stood in the way
- The activity record refused my first version, because it accepts details only for a fixed list of settings. I could have loosened that rule. I left the detail out instead: the proof stays with the link, where only administrators read it.
- **The lesson:** when an old protection stops you, first ask why it is there.

## 7. C# in this part
- **Optional parameter:** `Guid? childId = null`. All old calls stay the same and mean "nobody's child".
- **Endpoint filter:** a small check that runs before every page of a group. Here it answers "not found" before anything else happens.
- **`AddYears(18)`:** C# knows the calendar, also 29 February. Never add 18 times 365 days.

## Try it
Follow **A parent sees a child's cover** in [START-HERE.md](../../START-HERE.md).
