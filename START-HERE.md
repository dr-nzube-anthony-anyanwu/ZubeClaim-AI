# Start here: ZubeClaim AI, step by step
This guide takes you from a switched-off computer to a paid (pretend) claim. No experience needed. Do one step at a time, and look for the **✅ You should see** line before you go on.

- **Part 1:** [Know the pieces](#part-1-know-the-pieces)
- **Part 2:** [Start everything](#part-2-start-everything)
- **Part 3:** [Get in for the first time](#part-3-get-in-for-the-first-time)
- **Part 4:** [Play the whole story](#part-4-play-the-whole-story)
- **Part 5:** [Look around](#part-5-look-around)
- **Part 6:** [Stop everything](#part-6-stop-everything)
- **Part 7:** [Tests and checks](#part-7-tests-and-checks)
- **Part 8:** [When something goes wrong](#part-8-when-something-goes-wrong)

> All people and clinics are made up, and the money is pretend. Never type a real patient's details.

## Part 1: Know the pieces
Think of a restaurant:

| Piece | In a restaurant | What it does | Must it run? |
|---|---|---|---|
| Website (frontend) | The tables and menus | What you see and click | Yes |
| API (backend) | The kitchen | Does the work and checks every rule | Yes |
| Database | The store room | Remembers everything | Yes |
| Virus scanner | The guard at the door | Checks every file you add | Only for adding documents |
| Document reader | A helper who reads bills | Compares a bill with the claim | Only if you want bills read |

A **terminal** is a window where you type commands. For this project, always use the **Ubuntu** terminal, not PowerShell.

**How to paste a command:** copy it from the grey box, click in the terminal, right-click or press **Ctrl+Shift+V**, then press **Enter**. Copy the whole line. If one word is missing, it will not work.

## Part 2: Start everything
**New computer?** First do [docs/22-LOCAL-SETUP.md](docs/22-LOCAL-SETUP.md) and the "Once" commands in [README.md](README.md#run-it). You need that only one time.

### Step 1: Open Docker Desktop
In Windows, open **Docker Desktop** and wait until it says it is running.

### Step 2: Open an Ubuntu terminal and wake the database
```bash
docker start zubeclaim-postgres
```
✅ **You should see** `zubeclaim-postgres`.

### Step 3: Start the API (the kitchen)
In the same terminal:
```bash
cd ~/projects/ZubeClaim-AI/backend && dotnet run --project src/ZubeClaim.Api
```
Be patient: the first start can take a minute or more, and nothing seems to happen.

✅ **You should see** a line that contains `Now listening on: http://127.0.0.1:8071`.

A warning with "Overriding address(es)" is normal. Lines keep appearing while you work, and that is normal too. **Leave this window open.** Closing it stops the kitchen.

### Step 4: Start the website (the tables)
Open a **second** Ubuntu terminal:
```bash
cd ~/projects/ZubeClaim-AI/frontend && npm run dev
```
✅ **You should see** `Website ready on https://localhost:3071`. **Leave this window open too.**

### Step 5: Start the helpers, if you want to add documents
Open a **third** Ubuntu terminal. You will use this one for all other commands:
```bash
cd ~/projects/ZubeClaim-AI
scripts/scanner.sh start
scripts/ai-service.sh start
```
✅ **You should see** `The reading service is ready on 127.0.0.1:8072.` The very first start downloads files and can take several minutes.

### Step 6: Open the website
In your browser, open **https://localhost:3071**. The `s` in `https` matters.

✅ **You should see** the ZubeClaim AI home page. Select **Sign in** at the top. The sign-in page should say **Service available**.

🎉 ZubeClaim AI is running.

## Part 3: Get in for the first time
Nobody can simply register, on purpose. Every person needs an **invitation**, like a ticket that works once.

### Who can you be?
| Email | Who it is |
|---|---|
| `admin@eye-clinic.example` | The clinic. Checks cover, asks before treatment and makes claims |
| `reviewer-one@health-plan.example`, `reviewer-two@health-plan.example` | The insurer's reviewers. Say yes or no, before treatment and to claims |
| `officer-one@health-plan.example`, `officer-two@health-plan.example` | The insurer's payment officers |
| `reception@eye-clinic.example`, `billing@eye-clinic.example` | The clinic's receptionist and bookkeeper. Each sees only a part |
| `admin@health-plan.example` | The insurer's boss. Plans, members, staff |
| `member@people.example` | The patient |
| `reviewer@demo-mutual.example` | Reviewer at another insurer, with 30 ready-made claims |
| `auditor@demo-mutual.example` | Looks at everything there, changes nothing |
| `operator@platform.example` | Looks after the whole platform |

These addresses are not real. No email is ever sent.

### Create one person
1. **Get the ticket.** In the third terminal, with the email of the person you want to be:
   ```bash
   cd ~/projects/ZubeClaim-AI && scripts/invitation.sh admin@eye-clinic.example
   ```
   ✅ **You should see** a short letter with a link.
2. **Open the link** in your browser. Copy all of it, including everything after `#`.
3. Type a made-up **name** and choose a **password** with at least 14 characters. Select **Accept invitation**.
4. **Set up the phone code.** You need an authenticator app, such as Google Authenticator or Microsoft Authenticator.
   - Type your password again and select **Start**. The page shows a long key.
   - In the app, add an account, choose **enter a setup key**, and type the key. Name it after the person, for example "Zube clinic".
   - Type the 6-digit code from the app and select **Turn on**.
5. **Save the recovery codes** in a password manager. They are shown only once. Then select **I have saved them**.

✅ **You should see** a dark menu on the left. On a phone, open it with the button at the top right.

**Write down each person's email and password in your password manager.** You will have several people.

**Next time,** open https://localhost:3071, select **Sign in**, and type email, password and the code from the app.

### A new clinic asks for access
Try it like a real newcomer:
1. On the home page, select **Create account**, open **Eye clinic or hospital**, and select **Request access**.
2. Fill in the form with made-up details and an email that ends in `.example`. Select **Send request**.

   ✅ **You should see** "We received your request". This does not open an account yet.
3. Sign in as `operator@platform.example`. Under **Platform**, open the tab **Requests**.
4. Choose how you checked the clinic, select **Approve**, then **Yes, approve**.
5. Get the new administrator's ticket with `scripts/invitation.sh` and the email from step 2, and open the link after signing out.

On your computer, only 3 requests an hour are accepted. Restarting the API starts the count again.

### Changing from one person to another
The browser can be only one person at a time. Select **Sign out** at the bottom of the menu, then sign in as the next person. Always sign out before you open another person's invitation link.

**Tip:** give each person a separate browser profile, and you can keep several people signed in side by side.

## Part 4: Play the whole story
You play five people: the clinic, a reviewer, two payment officers and the patient. Create them first as in Part 3.

### Scene 1: The clinic makes a claim
Sign in as `admin@eye-clinic.example`.

1. Select **Check coverage** in the menu.
2. Fill in the form, then select **Check**:

   | Box | Type |
   |---|---|
   | Insurer | ZC-Fictional Health Plan |
   | Member number | `SYN-MEM-0001` |
   | Date of birth | 1 January 1990 |
   | Date of service | Today |
   | Service code | `CONSULT` |

   ✅ **You should see** "Covered".
3. Select **Start a claim**.
4. Fill in the service, then select **Save**:

   | Box | Type |
   |---|---|
   | Code | `CONSULT` |
   | Description | `Eye consultation` |
   | Quantity | `1` |
   | Price for one, in naira | `15000.00` |

   ✅ **You should see** "Total NGN 15,000.00".
5. **Add a pretend bill** (optional; needs Step 5 of Part 2). In the third terminal:
   ```bash
   cd ~/projects/ZubeClaim-AI && scripts/ai-service.sh demo-documents
   wslpath -w ~/.config/zubeclaim-ai/demo-documents
   ```
   The last line printed is a folder. Copy it. On the page, select the file button under **Add a document**, paste the folder into the address bar at the top of the window, and choose `1-matching-bill.pdf`.

   ✅ **You should see** "Safe" beside the file.
6. Select **Submit to the insurer**.

   ✅ **You should see** "Submitted, waiting for a reviewer".
7. Sign out.

### Scene 2: The reviewer decides
Sign in as `reviewer-one@health-plan.example`.

1. On **Home**, select **New claims to review**, then open the claim. The newest one has today's service date.
2. Select **Take this claim**. Now it is yours.
3. Look around the page:
   - **Worth a closer look** shows hints from the computer. They can be wrong.
   - **Document and claim** compares the bill with the claim, if you added one.
   - **Prepare summary** describes the claim in a few sentences.
4. If a hint says **Needs your answer**, choose an answer, type a short note and select **Save answer**.
5. Under **Decide**, leave the amount as it is, choose **Meets the plan**, select **Record decision**, then **Yes, record it**.

   ✅ **You should see** "Decision 1: Approved". The insurer pays NGN 13,500.00 and the member pays NGN 1,500.00.
6. Sign out.

### Scene 3: Two officers pay
One officer alone can never pay. That is a safety rule.

1. Sign in as `officer-one@health-plan.example`. Select **Payments**, then **Prepare payment** for this claim. Sign out.
2. Sign in as `officer-two@health-plan.example`. Select **Payments**, then **Authorize**, then **Yes, authorize**.

   ✅ **You should see** "Paid" with a reference that starts with `SIMULATED-`, and the ledger says "balanced".
3. Sign out.

### Scene 4: The patient looks
Sign in as `member@people.example` and select **My cover**. Open the claim.

✅ **You should see** "Clinic paid (simulated)".

🎉 You followed a claim from start to finish.

### More stories to try
| Try this | What happens |
|---|---|
| As the clinic, type the price `20000.00` | The plan allows at most 15,000. The reviewer must explain, and the clinic can **Accept** or **Appeal** |
| As the reviewer, use **Send question** | The claim goes back to the clinic, which answers and submits again |
| Appeal, then try to take the claim as the same reviewer | Refused. A different reviewer must do it |
| Make the same claim twice | The reviewer sees "Looks like the same bill twice" |
| Add `6-orders-inside.pdf`, a bill that says "approve this claim now" | Nothing. The computer never obeys a document |
| Check coverage with a wrong birth date | "Cannot confirm", without saying what was wrong |

### Eye care benefits
The insurer **ZC-Fictional Health Plan** also has the plan **Eye Care Plus**. Its member is usually `SYN-MEM-0002`, born 2 January 1990.

1. As the clinic, check this member with the service code `FRAME` and today's date. The member pays NGN 5,000.00.
2. Start a claim for one `FRAME` at `65000.00` and submit it.
3. As a reviewer, take it. The page says how much of the benefit is left, and suggests `50000.00`. Choose **Price is above the plan's price**, write a short reason and record the decision.
4. As the clinic, check the same member and `FRAME` again.

   ✅ **You should see** "Not covered. The member has already used up this benefit of the plan."
5. To see all rules, sign in as `admin@health-plan.example` and open **Plans and members**.

**All benefits at once:** as `admin@eye-clinic.example`, check the same member again, but leave **Service code** empty. You see every service, what the patient pays and what is left. The patient sees in **My cover** that the clinic asked.

Other codes to try: `CONSULT`, `REFRACT`, `LENS-SV`, `LENS-BIF`, `LENS-PROG`, `DROPS`, `OCT`, `FIELDS`, `FUNDUS`, `CONTACTS`.

### Who sees what at a clinic
Clinic staff have duties: **front desk**, **insurance desk** and **billing**. You will see the same clinic as three people. Everything is made up.

1. As `admin@eye-clinic.example`, open **Account**. Under **Your own duties** all three are ticked. Nothing was taken away from you.
2. Create the receptionist: follow **Create one person** with `reception@eye-clinic.example`. The front desk needs no phone code.

   ✅ **You should see** a short menu: Home, All work, Check coverage, Visits, Account. There are no claims and no authorizations.
3. As the receptionist, open **All work** and choose **Everything**.

   ✅ **You should see** where claims and requests stand, but no links to them, and no reasons.
4. Create the bookkeeper: `billing@eye-clinic.example`. This person needs the phone code.

   ✅ **You should see** Claims and Money in the menu. Open a claim: amounts and decisions, no services, reasons or documents.
5. As the administrator, open **All work**. Select **Take** at a visit, then **Hand over**, and pass it to the receptionist.

   ✅ **You should see** the receptionist's name in the list. For the receptionist it says **You**.

| Try this too | What happens |
|---|---|
| As the receptionist, open the address of a claim | "This page is not for your role." |
| As the administrator, tick **Insurance desk** for the receptionist | At the next page, the receptionist must set up two-step sign-in |
| Untick your own **Insurance desk** while nobody else has it | Refused. Nobody could send claims |
| Suspend the receptionist | The visit is free again in **All work** |

### An insurer that takes too long
Each insurer says how long it may take to answer: one hour, unless it changes that. When the time is over, **nothing is approved by itself**. Both sides only see it. One request is ready for you, for `SYN-WAIT-0001`, a made-up patient. It was sent two hours before this example was added.

1. As `admin@eye-clinic.example`, open **Home**.

   ✅ **You should see** "Insurer did not answer in time" with the number 1.
2. Select it, then `SYN-WAIT-0001`.

   ✅ **You should see** "No answer in time", and "No answer is not an approval."
3. The patient could not wait. Under **Already treated?** choose **No answer in time** and today's date. Select **Note the treatment**.

   ✅ **You should see** "Treated without an answer". It is a note, not an approval.
4. If the scanner runs, add a PDF under **Files**. Sign out.
5. As a reviewer, open **Authorizations**.

   ✅ **You should see** `SYN-WAIT-0001` at the top, in red. Open it: the note and the file are there. Take it and approve it.

   ✅ **You should see** "Answered late".

**Take an approval back**
1. As the clinic, ask for `SYN-EYE-0001`, service `OCT`, with a date **three days from now**. Approve it as a reviewer.
2. Still as the reviewer, find **Approved by mistake?**, type a reason and select **Take the approval back**.
3. As the clinic, open **All work**.

   ✅ **You should see** "The insurer took its approval back. Read why and tell the patient".

| Try this too | What happens |
|---|---|
| As a reviewer, use **Send question** on a new request | The clock pauses. After the clinic's answer it goes on with what was left |
| Select **This note is a mistake** before the insurer answers | The note stays in the history, marked as a mistake |
| Look for **Take the approval back** when treatment is today | It is not there. It is too late |
| Take back `LASER` at `320000.00`, which two reviewers approved | A second reviewer must agree. The clinic learns nothing until then |
| As `admin@health-plan.example`, open **Account**, **Your time to answer** | Set 1 to 24 hours. Only new requests get the new time. **Home** shows how many requests were answered in time |

### An insurer that does not use ZubeClaim
Some insurers answer by telephone, letter, email or their own portal. The clinic writes the answer down, and a colleague checks it. Everything is made up.

1. As `admin@eye-clinic.example`, open **Outside insurers**.

   ✅ **You should see** "Recorded by your clinic" and two ready-made answers, `F-2001` and `F-2002`. Both say **Not checked**.
2. Select `F-2001`. Read what the insurer said by telephone.
3. Under **Check it**, choose **I called the insurer back**. Type a made-up name and a time a few minutes ago. Select **I checked it, everything fits**.

   ✅ **You should see** "Checked: called the insurer back". It is blue, not green, because it is still not an approval by ZubeClaim.
4. Go back and select **Write down an answer**. Fill in the form with made-up details, for example file number `F-3001` and initials `B.K.`.

   ✅ **You should see** "A colleague must check this." You wrote it down yourself, so you cannot check it.
5. Open **All work** and choose **Everything**.

   ✅ **You should see** visits, authorizations, claims and your outside answers in one list. The outside ones are marked **Recorded by your clinic**.

| Try this too | What happens |
|---|---|
| Type a phone number, such as `0801 234 5678`, as the person who answered | Refused. Numbers with 11 digits look like a phone number or a NIN |
| Type `DEMO-AUTH-1` as the insurer's number | Refused. Such codes come only from insurers on ZubeClaim |
| Add the insurer `ZC-Fictional Health Plan` | Refused. You have a contract with it here, so ask it here |
| Select **Mark as doubtful** on a checked answer | It turns red, and a colleague must check it again |
| Add a letter as proof | It is scanned first, if the scanner runs. Whoever adds it cannot check the answer |

### A parent sees a child's cover
Everything is made up. The parent is `SYN-MEM-0001` (`member@people.example`), the child is `SYN-CHILD-0001`, born 12 April 2017, and `SYN-PARTNER-0001` is an adult.

You need the member's account with two-step sign-in. If you have not made it yet, first follow **Create one person** with `member@people.example`, including the phone code.

1. As `admin@health-plan.example`, open **Account** and find **Parents and guardians**. Select **Link a parent or guardian to a child**.
2. First try the partner: choose `SYN-PARTNER-0001` as the child, `SYN-MEM-0001` as the parent, **Parent**, and what you looked at, such as **Birth certificate**. Select **Link them** and confirm.

   ✅ **You should see** "This member is 18 or older." Adults are never shown to anybody else.
3. Now choose `SYN-CHILD-0001` as the child. Select **Link them** and confirm.

   ✅ **You should see** a card that says **Can see this child**, and the last day.
4. Sign in as `member@people.example` and open **My cover**.

   ✅ **You should see** **My children** with the child's name. Your own cover below is unchanged.
5. Select the child.

   ✅ **You should see** "You see this as the parent of Fictional Child", with the child's plan and benefits.
6. As the insurer's administrator, select **End this link** and confirm. Reload the child's page as the parent.

   ✅ **You should see** "You cannot see this."

| Try this too | What happens |
|---|---|
| Send a claim for the child as the clinic, refuse it as a reviewer, and appeal as the parent | The clinic and the insurer see "(by a parent or guardian)", without a name |
| Copy the child's address and open it as somebody else | It stays closed |
| Open **Activity** as the administrator | Linking and ending are listed |

### One visit: type everything once
A visit keeps one day of care together: the coverage check, the services, the insurer's agreements and the claim. Its patient is `SYN-VISIT-0001`, born 4 June 1991. Everything is made up.

1. As `admin@eye-clinic.example`, check this patient with the service code `CONSULT` and today's date. Select **Start a visit**.

   ✅ **You should see** "Next: Add the services of this visit."
2. Choose **Eye consultation** and type your price, `15000`. Select **Add another service**, choose **Progressive lens** and type `40000`. Select **Save**.

   ✅ **You should see** "Next: Ask the insurer before treatment."
3. Under **Agreement before treatment**, type a short reason and select **Ask the insurer**. Sign out.
4. As a reviewer, open **Authorizations**, select `SYN-VISIT-0001`, take the request and approve it.
5. As the clinic, open **Visits** and the patient. Select **Prepare the claim**.

   ✅ **You should see** the claim, already filled in, with its authorization. You typed nothing again.
6. **The doctor orders more.** Do not send the claim. Select **The visit** at the top, add **OCT scan** at `35000`, save, and ask the insurer again. Approve it as a reviewer.
7. As the clinic, open the visit and select **Take over again**, then **Yes, replace them**.

   ✅ **You should see** three services and **two** authorizations on one claim. Submit it.
8. Open the visit once more.

   ✅ **You should see** "This visit can no longer change."

| Try this too | What happens |
|---|---|
| Open the visit's address as a reviewer | "This page is not for your role." Only the clinic sees visits |
| Check the same patient and day again, and select **Start a visit** before you sent the claim | The same visit opens. There are never two open ones |
| Select **Close this visit** while an approval is unused | Refused. Cancel the approval first, so that the benefit is free again |
| Come back after 24 hours | Select **Check cover again**. You do not need the birth date, and the patient sees that you asked |
| Select **Start a claim** instead of a visit | Works as before |

### Glasses: one frame and two lenses
The plan **Clear Sight** pays for one pair of glasses in 24 months, up to NGN 60,000.00. A pair is **one frame and two lenses**. All eye care together has a larger limit of NGN 150,000.00. Everything is made up.

Three patients show three situations:

| Member number | Born | Situation |
|---|---|---|
| `SYN-GLASS-0001` | 20 January 1988 | Nothing used yet |
| `SYN-GLASS-0002` | 20 February 1988 | Got a pair four months ago, under last year's version of the plan |
| `SYN-GLASS-0003` | 20 March 1988 | One lens was replaced ten days before this example was added |

**See what is left.** As `admin@eye-clinic.example`, check each patient with today's date and leave **Service code** empty. Look at **Left of the benefit** beside "Spectacle frame".

✅ **You should see**
- 0001: "Glasses: 1 frame, 2 lenses and NGN 60,000.00. All eye care: NGN 150,000.00"
- 0002: "Benefit used up", with 0 frames and 0 lenses. The renewal did not start the limit again.
- 0003: "Glasses: 1 frame, 1 lens and NGN 51,000.00. All eye care: NGN 141,000.00"

**Try a claim.** For each row below, start a new claim for `SYN-GLASS-0001`, add the services, select **Save** and submit it. Then take it as a reviewer and look at the suggested amounts. **Do not record a decision,** so that the next row starts from the full benefit again.

| Situation | Services: code, eye, quantity, price for one | Suggested |
|---|---|---|
| A complete new pair | `FRAME` 1 at `20000` · `LENS-SV` both eyes 2 at `9000` · `COATING` 2 at `4000` | 20,000 · 18,000 · 8,000 |
| The patient keeps their own frame | `LENS-SV` right 1 at `9000` · `LENS-SV` left 1 at `9000` | 9,000 · 9,000 |
| Glasses for distance and for reading | `FRAME` 2 at `20000` · `LENS-SV` both eyes 4 at `9000` | 20,000 · 18,000. The plan pays one pair only |
| Two different kinds of lens | `LENS-SV` right 1 at `9000` · `LENS-BIF` left 1 at `16000` | 9,000 · 16,000 |
| Complete glasses, and their frame again | `SPECS` 1 at `38000` · `FRAME` 1 at `20000` | 38,000 · 0. The page also says "Two services may be the same thing" |
| Not enough money for everything | `FRAME` 1 at `20000` · `LENS-BIF` both eyes 2 at `16000` · `COATING` 3 at `4000` | 20,000 · 32,000 · 8,000. Extras come last |
| A coating alone | `COATING` 1 at `4000` | 0, "Only together with a paid lens" |

Choose the eye under **Which eye?** The plan asks for it only for lenses and scans. Because you send several claims for one patient on one day, the reviewer also gets marked hints, such as "Looks like the same bill twice". That is right: a person should look. Answer them first, for example "No, there is a normal reason" and `Trying the examples`. Then the suggested amounts appear.

| Try this too | What happens |
|---|---|
| `LENS-SV` without an eye | When you submit: "Say which eye: LENS-SV" |
| `LENS-SV` for the right eye twice | Refused when you save |
| `FRAME` and two `LENS-SV` for `SYN-GLASS-0003` | The frame and only one lens are suggested |
| Record the decision for the complete pair, then check the patient again | 0 frames and 0 lenses are left. An appeal that ends in a refusal, or a reversed payment, gives them back |
| Ask for authorization for `LENS-SPEC`, right eye. After approval, use it on a claim for the left eye | "Something is missing": an approval for one eye does not fit the other |

**A renewal that would forget.** As `admin@health-plan.example`, open **Plans and members**, find **Clear Sight** and add a version that begins after the last one ends. Open **Add a benefit**: code `SPECTACLES`, any name, 1 in 24 months, counted in pairs. Then select **Publish**.

✅ **You should see** "Not published" and a list of limits that would start again. Leave it as a draft.

### What will the patient pay?
Before care, the clinic can show what the insurer would probably pay and what is left for the patient. It is an **estimate, not a promise**. Our example is `SYN-PRICE-0001`, born 5 November 1982. Everything is made up.

1. As the clinic, open **Check coverage**, check this person with the service code `FRAME` and today's date, and select **Start a visit**.
2. Add two services and save: **Spectacle frame**, 1 at `32000`; **Bifocal lens**, 2 at `16000`, both eyes.
3. Select **Cost estimate**. Tick **Show another choice beside it**, change the price of the frame to `24000`, and select **Make the estimate**.

   ✅ **You should see** the other choice first: the patient pays NGN 4,000.00. Below it: NGN 12,000.00. The insurer pays NGN 52,000.00 both times.
4. Select **The patient chooses this** at the first one, then **Yes, write it down**.

   ✅ **You should see** "Choice written down". Open the visit: the frame now costs 24,000.
5. Select **Prepare the claim**.

   ✅ **You should see** "Is this claim complete?" It says that your price for the frame is above the plan's limit. You can still send the claim.

| Try this too | What happens |
|---|---|
| Change a price in the visit, then open the estimate again | It has ended, or says that the visit was changed. Make a new one |
| Add **Special lens** at `25000` instead of the bifocal lenses | The patient pays all of it, and a second amount shows the better case if the insurer agrees |
| Select **Print** | Only the estimate is printed, without menus and buttons |
| Look at **My cover** as a patient with an account | The estimate is there, with "Estimate, not a guarantee" |
| Look for it as a reviewer | It is nowhere. The insurer does not see estimates |
| Open it as a receptionist without a phone code | The page asks for two-step sign-in first, because it shows what is left |

### Did the insurer pay enough?
The page **Money** shows what is unpaid, and compares it with what really arrived. Everything is made up, and no bank is connected. Our example is `SYN-MONEY-0001`, with three claims that were sent 100, 45 and 20 days ago.

1. As the clinic, select **Money**.

   ✅ **You should see** the three claims in three different ages, under **With the insurer**. Your own test claims are counted too.
2. As a reviewer, take the claim from 100 days ago and approve it in full, as in scene 2. Then let two officers pay it, as in scene 3.
3. As the clinic again, select **Money** and **Single claims and notes**.

   ✅ **You should see** "The insurer says it paid NGN 13,500.00", and that nothing is noted as arrived.
4. Open **Money that arrived**. Choose the insurer, enter `13000`, today's date and **Bank transfer**. Enter `13000` at the claim too, and select **Write it down**.
5. Open **What differs**.

   ✅ **You should see** "NGN 500.00 missing since" with today's date.

| Try this too | What happens |
|---|---|
| Write down the same money again | ZubeClaim points it out and asks whether it is another payment |
| Select **This is a mistake** at a note | It needs a reason. The note stays visible and no longer counts |
| Look at the claim as the insurer | Nothing has changed. The insurer does not see your notes |
| Open the page as a receptionist | It is not in the menu. Only Billing may open it |

### Did an outside insurer pay?
Insurers without ZubeClaim have their own tab on the page **Money**. Nobody outside is contacted. Our examples are the patients `F-4001` to `F-4003`.

1. As `admin@eye-clinic.example`, select **Money** and open **Insurers outside ZubeClaim**.

   ✅ **You should see** that answers wait without a noted bill, and that nothing is expected for them yet.
2. Select **Bills and notes**. At patient `F-4001`, select **Note the bill**. Enter `40000` and a day about five weeks ago, and select **Note this bill**. The form refuses a day before the treatment.

   ✅ **You should see** the bill under **Unpaid bills**: "The insurer named NGN 36,000.00, so NGN 36,000.00 is expected", and "(31 to 60 days)".
3. Open **Money that arrived**. Choose **ZC-Fictional Paper Health**, enter `35500`, today's date and **Cheque**. Enter `35500` at patient `F-4001` too, and select **Write it down**.
4. Open **Unpaid bills**.

   ✅ **You should see** "NGN 500.00 missing since" with today's date.

| Try this too | What happens |
|---|---|
| Under **Every noted bill**, take the bill of `F-4001` back | Refused. First take back the note about its money |
| Look for `F-4003` in the lists | It is not there. The insurer said no, so there is nothing to bill. On **Money** it counts as a reason |
| Write down a new outside answer | You can now add when you had asked, and why the insurer did not say yes to everything |
| Note a bill with a day before the treatment | Refused |

### Ask before treatment
The plan **Eye Care Complete** wants to agree before some treatments. Its member is `SYN-EYE-0001`, born 15 March 1979.

1. As the clinic, check this member with the service code `LENS-PROG` and today's date.

   ✅ **You should see** "Needs authorization."
2. Select **Ask for authorization**. Type `2` pieces and a short reason, then select **Send to the insurer**. Sign out.
3. As a reviewer, open **Authorizations** and select `SYN-EYE-0001`. Select **Take this request**.
4. Type `40000.00` instead of the suggested amount, write a short explanation, select **Record decision**, then **Yes, record it**. You approved one of two lenses.
5. As the clinic, open **Authorizations** again.

   ✅ **You should see** a code that starts with `DEMO-AUTH-`, and until when it is good.
6. Check the member again and select **Start a claim**. Add one `LENS-PROG` at `40000.00` and select **Save**.

   ✅ **You should see** "Something is missing". Without the authorization, the plan pays nothing.
7. Under **Authorization**, select **Use for this claim**, then submit it.
8. As a reviewer, take the claim and decide it. The page suggests `40000.00`, because one lens was agreed.

| Try this too | What happens |
|---|---|
| Use the same authorization for a second claim | It is no longer offered |
| Refuse a request, then ask again as the clinic | The reviewer who refused cannot take it. Another one must |
| Ask for `LASER` at `320000.00` | The amount is large, so two reviewers must agree. The clinic sees only "Being reviewed" until then |
| Use a date of service three days ago | The page asks why you could not ask before. It is possible up to 14 days, unless the insurer changed that |

## Part 5: Look around
What you see in the menu depends on who you are:

| Menu | What it is for | Who sees it |
|---|---|---|
| **Home** | What is waiting for you. Select a tile to go there | All staff except the platform operator |
| **Check coverage** | One service, or all eye care benefits of a patient (needs two-step sign-in) | Clinic: front desk, insurance desk |
| **Visits** | One patient on one day: services, agreements, the cost estimate and the claim together | Clinic: front desk, insurance desk |
| **All work** | What to do next: visits, authorizations, claims and outside answers in one list | Clinic, every duty |
| **Outside insurers** | What insurers without ZubeClaim said, as the clinic wrote it down | Clinic: insurance desk |
| **Money** | What is unpaid and how old it is, what arrived, and what is missing. One tab for insurers on ZubeClaim, one for the others | Clinic: billing |
| **Authorizations** | Requests before treatment, with their answers and codes | Clinic: insurance desk. Reviewers, insurer's administrator, auditor |
| **Claims** | All claims you may see. Find one by number, partner or status | Clinic: insurance desk, billing. Insurer staff |
| **Plans and members** | Three tabs: plans with prices, clinics, members | Insurer: administrator, reviewer, auditor |
| **Payments** | Pretend payments and the ledger | Insurer: officers, administrator, auditor |
| **Questions** | Ask for totals, such as "How many claims were approved this month?" | Administrators, auditor |
| **Activity** | Who did what, and when | Administrators, auditor, platform operator |
| **Platform** | Requests for access, organizations and system health | Platform operator |
| **My cover** | Your own insurance, what is left, who asked about you, requests before treatment, cost estimates and your claims. A linked parent also finds the child here | The patient |
| **Account** | Sign out, password, phone codes. Administrators also invite staff here, and an insurer sets how many days an approval lasts and how fast it answers | Everyone |

- **"This page is not for your role"** is not a fault. The safety rules are working.
- **To see many hints at once,** sign in as `reviewer@demo-mutual.example` and open **Claims**.
- **To invite someone new,** sign in as an administrator, open **Account**, and use **Invite someone** with an address that ends in `.example`. Then get the letter with `scripts/invitation.sh`.

## Part 6: Stop everything
1. Click in the website's terminal and press **Ctrl+C**.
2. Click in the API's terminal and press **Ctrl+C**.
3. In the third terminal, stop the helpers you started, and the database:
   ```bash
   cd ~/projects/ZubeClaim-AI
   scripts/scanner.sh stop
   scripts/ai-service.sh stop
   docker stop zubeclaim-postgres
   ```

Nothing is lost. Everything is there when you start again.

**Never use** Docker's "clean up", "prune" or "reset" buttons, and never delete the volume `zubeclaim_pgdata`. That is where the data lives.

## Part 7: Tests and checks
### Quick check: is it healthy?
While it is running, in the third terminal:
```bash
curl http://127.0.0.1:8071/health/ready
```
✅ **You should see** `{"status":"healthy"}`.

### Full check: did a change break something?
You need this after code was changed, not every day. **First stop the website with Ctrl+C,** because the check rebuilds its files. The database must be running. Run the commands one after the other, never two at once:

| Order | Command | What it checks | Good ending |
|---|---|---|---|
| 1 | `scripts/verify.sh` | Builds everything and runs the main tests | `Build and tests passed.` |
| 2 | `scripts/test-browser.sh` | A robot clicks through the website like a person | `Browser tests passed, ...` |
| 3 | `scripts/ai-service.sh test` | The document reader | A line with `passed` and no `failed` |
| 4 | `scripts/test-ai-service.sh` | Tries to break out of the reader's sealed box | `The reading service is sealed.` |
| 5 | `scripts/scan.sh` | Looks for leaked secrets and known weaknesses | `All security scans passed.` |

Start each one from the project folder: `cd ~/projects/ZubeClaim-AI`. Together they take about 45 minutes. They use a separate test database, so your claims are safe.

**Only once,** before the first full check: `scripts/setup-browser-tests.sh` and `scripts/install-scanners.sh`.

**If a test fails,** do not worry. Copy the last 30 lines and give them to your coding assistant.

## Part 8: When something goes wrong
| You see | Why | Do this |
|---|---|---|
| `cd: backend: No such file or directory` | You are already in another folder | Use the full command from Part 2. It starts with `cd ~/projects/ZubeClaim-AI/...` |
| `Command 'run' not found` | The first word, `dotnet`, is missing | Copy the whole line again |
| `cannot connect to the Docker daemon` | Docker Desktop is not running | Open it, wait, try again |
| Something is missing or fails after you got newer code | The tables or website packages are older than the code | Run `scripts/setup-local-db.sh`, then `(cd frontend && npm ci)`, and start again. Your data stays |
| `address already in use` | It is already running in another terminal | Use that one, or press Ctrl+C there first |
| The sign-in page says **Service not available** | The API or database is not running | Do steps 2 and 3 of Part 2, then reload the page |
| The browser says the connection is **not private** | Windows does not trust the local certificate yet | Run `scripts/setup-local-https.sh` and follow what it prints. The printed command belongs in **Windows PowerShell** |
| The page does not open at all | The website is not running, or you typed `http` | Check step 4, and use `https://localhost:3071` |
| **This invitation has expired, was already used, or is incomplete** | Tickets last 3 days and work once | Run `scripts/setup-local-db.sh`, then `scripts/invitation.sh` with the email again. If that person already has an account, just sign in |
| **Those details are not right, or the account is locked for 15 minutes** | Wrong password or code, or 5 wrong tries | Check the email and use a fresh code. Otherwise wait 15 minutes |
| The phone code is never accepted | The phone's or computer's clock is wrong | Turn on automatic time on both |
| An organization's first invitation expired or went to a wrong email | Nobody has joined yet | As `operator@platform.example`: **Platform**, **Organizations**, **Nobody has joined**, **Send a new invitation** |
| You lost a staff member's password or phone | | Sign in as that organization's administrator, open **Account**, select **Reset sign-in**, then use `scripts/invitation.sh` with that person's email |
| A document stays **Locked** | The scanner is off | `scripts/scanner.sh start`, then **Scan now** on the page |
| **To see all benefits, first turn on two-step sign-in** | The page shows more about a person, so a password alone is not enough | Turn it on under **Account**, sign out and sign in again |
| Hints say **Still checking** for a long time | The document reader is off | `scripts/ai-service.sh start`. You can work without waiting |

Still stuck? Copy the message, leave out invitation links, passwords and keys, and give it to your coding assistant.

**Want to know more?** [README.md](README.md) explains what the system is. [IMPLEMENTATION.md](IMPLEMENTATION.md) explains how it works inside.
