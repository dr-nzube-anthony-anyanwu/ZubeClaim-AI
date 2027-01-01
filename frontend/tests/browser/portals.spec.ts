// One fictional claim, followed by everybody who touches it, in the real website with the real API and database.
import AxeBuilder from "@axe-core/playwright";
import { expect, test, type Page } from "@playwright/test";
import { newEmail, passTime, Person } from "./people";

test.describe.configure({ mode: "serial" });

const run = Date.now();
const insurer = `ZC-Fictional Insurer ${run}`;
const clinic = `ZC-Fictional Clinic ${run}`;
const number = `SYN-${run}`;
// The day in Lagos, as the system counts it. In UTC it is still yesterday there during the first hour of a day.
const day = (offset: number) => new Date(Date.now() + offset * 86_400_000).toLocaleDateString("en-CA", { timeZone: "Africa/Lagos" });
let operator: Person, admin: Person, clinicAdmin: Person, clerk: Person, firstReviewer: Person, secondReviewer: Person;
let preparer: Person, authorizer: Person, member: Person, stranger: Person;
let visitor: Person;
let claimPath = "";
let secondPath = "";

const everyone = () => [operator, admin, clinicAdmin, clerk, firstReviewer, secondReviewer, preparer, authorizer, member, stranger];

test.beforeAll(async ({ browser }) => {
  test.setTimeout(180_000);
  operator = await Person.join(browser, process.env.ZUBECLAIM_TEST_OPERATOR!, "Fictional Operator");
  const [adminEmail, clinicEmail, clerkEmail, one, two, prepares, authorizes, memberEmail, strangerEmail] =
    ["insurer", "clinic", "clerk", "review1", "review2", "officer1", "officer2", "member", "stranger"].map(newEmail);
  const { page } = operator;
  await expect(page).toHaveURL(/\/account$/);
  await page.getByRole("link", { name: "Platform" }).click();
  await page.getByRole("tab", { name: "Organizations" }).click();
  for (const [name, type, email] of [[insurer, "Insurer", adminEmail], [clinic, "Clinic or hospital", clinicEmail]]) {
    await page.getByLabel("Name", { exact: true }).fill(name);
    await page.getByLabel("Type").selectOption(type);
    await page.getByLabel("First administrator's email").fill(email);
    await page.getByRole("tabpanel", { name: "Organizations" }).getByLabel("How did you check").selectOption("MetInPerson");
    await operator.press("Add");
    await expect(page.getByRole("cell", { name, exact: true })).toBeVisible();
  }
  [admin, clinicAdmin] = [await Person.join(browser, adminEmail, "Fictional Insurer Admin"), await Person.join(browser, clinicEmail, "Fictional Clinic Admin")];

  // Setup that has its own tests elsewhere goes through the API.
  const me = async (person: Person) => (await (await person.context.request.get("/api/v1/me")).json()).organization.id as string;
  const [insurerId, clinicId] = [await me(admin), await me(clinicAdmin)];
  const plan = await admin.send("/plans", { name: "ZC-Fictional Silver" });
  const version = await admin.send(`/plans/${plan.id}/versions`, { startsOn: day(-100), endsOn: day(200), annualLimit: "500000.00" });
  await admin.send(`/plan-versions/${version.id}/services`, { code: "CONSULT", description: "Eye consultation", isCovered: true, price: "15000.00", memberPercent: 10, waitingDays: 0 });
  await admin.send(`/plan-versions/${version.id}/publish`, {});
  await admin.send("/contracts", { providerId: clinicId, startsOn: day(-90) });
  const people = await Promise.all([[number, "Fictional Patient"], [`${number}-B`, "Fictional Neighbour"]].map(([memberNumber, displayName]) =>
    admin.send("/insured-members", { memberNumber, displayName, dateOfBirth: "1985-05-17" })));
  for (const { id } of people) await admin.send("/enrollments", { memberId: id, planVersionId: version.id, startsOn: day(-60), endsOn: day(100) });
  await clinicAdmin.send(`/organizations/${clinicId}/invitations`, { email: clerkEmail, role: "ProviderClerk", duties: ["FrontDesk", "InsuranceDesk", "Billing"] });
  for (const [email, role] of [[one, "ClaimsReviewer"], [two, "ClaimsReviewer"], [prepares, "SettlementOfficer"], [authorizes, "SettlementOfficer"]]) {
    await admin.send(`/organizations/${insurerId}/invitations`, { email, role });
  }
  await admin.send(`/insured-members/${people[1].id}/account`, { email: strangerEmail });

  // The administrator invites the member through the page.
  await admin.page.goto("/account");
  await admin.page.getByText("Invite Fictional Patient").click();
  await admin.page.getByLabel("The member's email").first().fill(memberEmail);
  await admin.press("Send link");
  await admin.sees("Link created.");

  clerk = await Person.join(browser, clerkEmail, "Fictional Clerk");
  firstReviewer = await Person.join(browser, one, "Fictional Reviewer One");
  secondReviewer = await Person.join(browser, two, "Fictional Reviewer Two");
  preparer = await Person.join(browser, prepares, "Fictional Officer One");
  authorizer = await Person.join(browser, authorizes, "Fictional Officer Two");
  member = await Person.join(browser, memberEmail, "Fictional Patient");
  stranger = await Person.join(browser, strangerEmail, "Fictional Neighbour");
});

test("the clinic checks cover, starts a claim and submits it", async () => {
  const { page } = clerk;
  await page.getByRole("link", { name: "Check coverage" }).click();
  await page.getByLabel("Member number").fill(number);
  await page.getByLabel("Date of birth").fill("1985-05-17");
  await page.getByLabel(/Service date|Date of service/).fill(day(0));
  await page.getByLabel(/Service code/).fill("CONSULT");
  await clerk.press("Check");
  await clerk.sees("Covered");
  await clerk.press("Start a claim");
  await expect(page).toHaveURL(/\/claims\/[0-9a-f-]{36}$/);
  claimPath = new URL(page.url()).pathname;
  await page.getByLabel(/code/i).first().fill("CONSULT");
  await page.getByLabel(/Description/i).first().fill("Eye consultation");
  await page.getByLabel(/Quantity/i).first().fill("1");
  await page.getByLabel(/Price/i).first().fill("20000.00");
  await clerk.press("Save");
  await clerk.sees("Total NGN 20,000.00");

  // The scanner is off in this run: the document must stay locked, and the claim must not leave with it.
  await page.locator("input[type=file]").setInputFiles({ name: "program.pdf", mimeType: "application/pdf", buffer: Buffer.from("MZ not a pdf") });
  await clerk.sees("Send a PDF, JPG or PNG");
  await page.locator("input[type=file]").setInputFiles({ name: "report.pdf", mimeType: "application/pdf", buffer: Buffer.from("%PDF-1.7\nfictional\n%%EOF") });
  await expect(page.getByRole("button", { name: "Remove report.pdf" })).toBeVisible();
  await clerk.sees("Scan now");
  await clerk.press("Submit to the insurer");
  await clerk.sees("Every document must pass the virus scan first.");
  await page.getByRole("button", { name: "Remove report.pdf" }).click();
  await expect(page.getByText("report.pdf")).toHaveCount(0);
  await clerk.press("Submit to the insurer");
  await clerk.sees("Submitted, waiting for a reviewer");
});

test("the member follows the claim and sees no staff pages", async () => {
  const { page } = member;
  await page.getByRole("link", { name: "My cover" }).click();
  await member.sees("Yearly limit NGN 500,000.00, used NGN 0.00.");
  await expect(page.getByText("15,000")).toHaveCount(0); // the price list stays between insurer and clinic
  await page.getByRole("link", { name: clinic }).click();
  await member.sees("Sent to your insurer");
  await expect(page.getByRole("navigation", { name: "Main" }).getByRole("link")).toHaveText(["My cover", "Account"]);
});

test("the insurer asks, the clinic answers, and a reviewer approves part of it", async () => {
  await firstReviewer.page.getByRole("link", { name: "Home" }).click();
  await firstReviewer.page.getByRole("link", { name: /New claims to review 1/ }).click();
  await firstReviewer.page.getByRole("link", { name: number }).click();
  await firstReviewer.press("Take this claim");
  await firstReviewer.page.getByLabel("What do you need?").fill("Please explain the price.");
  await firstReviewer.press("Send question");
  await firstReviewer.sees("The insurer has a question");

  await clerk.page.getByRole("link", { name: "Home" }).click();
  await clerk.page.getByRole("link", { name: /Questions to answer 1/ }).click();
  await clerk.page.getByRole("link", { name: number }).click();
  await clerk.sees("Please explain the price.");
  await clerk.page.getByLabel(/note/i).first().fill("The visit included a scan.");
  await clerk.press("Save");
  await expect(clerk.page.getByLabel(/note/i).first()).toHaveValue("The visit included a scan.");
  await clerk.press("Submit to the insurer");
  await clerk.sees("Answered, waiting for a reviewer");

  await firstReviewer.page.reload();
  await firstReviewer.press("Take this claim");
  await firstReviewer.page.getByLabel(/Allow for CONSULT/).fill("10000.00");
  await firstReviewer.page.getByLabel("Main reason").selectOption("PriceAbovePlan");
  await firstReviewer.page.getByLabel("Explanation for the clinic and the member").fill("Only part of the price is allowed.");
  await firstReviewer.pressAndAgree("Record decision", "It cannot be edited afterwards", "Yes, record it");
  await firstReviewer.sees("Decision 1: Partly approved");
});

test("the clinic accepts, the member still appeals, and someone else decides", async () => {
  await clerk.page.reload();
  await clerk.pressAndAgree("Accept", "The member still can", "Yes, accept");
  await expect(clerk.page.getByRole("button", { name: "Appeal" })).toHaveCount(0);

  await member.page.reload();
  await member.sees("Your insurer pays NGN 9,000.00. You pay NGN 1,000.00.");
  await member.sees("Your clinic accepted the decision, but you can still appeal.");
  await member.page.getByLabel("Why should it be looked at again?").fill("The scan was medically needed.");
  await member.press("Appeal");
  await member.sees("Appealed, waiting for another reviewer");

  await firstReviewer.page.reload();
  await firstReviewer.sees("(by the member)");
  await firstReviewer.press("Take this claim");
  await firstReviewer.sees("Another reviewer must take it.");
  await secondReviewer.page.goto(claimPath);
  await secondReviewer.press("Take this claim");
  await secondReviewer.page.getByLabel(/Allow for CONSULT/).fill("15000.00");
  await secondReviewer.page.getByLabel("Main reason").selectOption("PriceAbovePlan");
  await secondReviewer.page.getByLabel("Explanation for the clinic and the member").fill("The full price of the plan is allowed.");
  await secondReviewer.pressAndAgree("Record decision", "It cannot be edited afterwards", "Yes, record it");
  await secondReviewer.sees("Decision 2: Partly approved");

  await clerk.page.reload();
  await clerk.pressAndAgree("Accept", "The member still can", "Yes, accept");
  await expect(clerk.page.getByRole("button", { name: "Accept" })).toHaveCount(0);
});

test("two officers pay, and the member sees it", async () => {
  await preparer.page.getByRole("link", { name: "Payments", exact: true }).click();
  await preparer.press("Prepare payment");
  await preparer.sees("You prepared this, so another officer must authorize it.");
  await expect(preparer.page.getByRole("button", { name: "Authorize" })).toHaveCount(0);
  await authorizer.page.getByRole("link", { name: "Home" }).click();
  await authorizer.page.getByRole("link", { name: /Payments to authorize 1/ }).click();
  await authorizer.pressAndAgree("Authorize", "NGN 13,500.00? This is simulated money.", "Yes, authorize");
  await authorizer.sees(/reference SIMULATED-/);
  await authorizer.sees(/Together NGN 0.00: balanced/);

  await member.page.reload();
  await member.sees("Clinic paid (simulated)");
  await member.sees("NGN 13,500.00");
  await expect(member.page.getByRole("button", { name: "Appeal" })).toHaveCount(0);
});

test("pages and API refuse the wrong people", async () => {
  const id = claimPath.split("/").at(-1);
  for (const [person, pages, addresses] of [
    [member, ["/claims", claimPath, "/payments", "/platform", "/audit", "/home"], ["/claims", `/claims/${id}`, "/settlements", "/platform", "/audit", "/dashboard"]],
    [clerk, ["/payments", "/platform", "/audit"], ["/settlements", "/platform", "/audit", "/plans"]],
    [firstReviewer, ["/payments", "/platform", "/audit"], ["/settlements", "/platform", "/audit"]],
    [operator, ["/claims", "/payments", "/home", "/my"], ["/claims", `/claims/${id}`, "/settlements", "/dashboard"]],
  ] as const) {
    for (const path of pages) {
      await person.page.goto(path);
      await person.sees(/This page is not for your role|not found|sign in, or try again/);
      await expect(person.page.getByText(number)).toHaveCount(0);
    }
    for (const address of addresses) expect(await person.status(address), address).toBe(403);
  }
  await stranger.page.goto(`/my/claims/${id}`);
  await stranger.sees("This claim was not found.");
  expect(await stranger.status(`/my/claims/${id}`)).toBe(404);
});

test("the activity record shows who acted, without private details", async () => {
  await admin.page.getByRole("link", { name: "Activity" }).click();
  await admin.sees("Claim appealed by the member");
  await admin.sees("An insured member");
  await admin.page.getByLabel("Show").selectOption("Payments");
  await admin.sees("Settlement paid");
  for (const hidden of [number, "medically needed", "@people.example"]) await expect(admin.page.getByText(hidden)).toHaveCount(0);
});

test("suspending an organization works at once", async () => {
  await operator.page.goto("/platform");
  await operator.page.getByRole("tab", { name: "Organizations" }).click();
  await operator.pressAndAgree(`Suspend ${clinic}`, "All its staff lose access at once", "Yes, continue");
  await operator.sees(`${clinic} is suspended.`);
  await clerk.page.goto("/claims");
  await clerk.sees("This page is not for your role.");
  expect(await clerk.status("/claims")).toBe(403);
  await operator.pressAndAgree(`Restore ${clinic}`, clinic, "Yes, continue");
  await operator.sees(`${clinic} has access again.`);
  await clerk.page.reload();
  await clerk.page.getByRole("link", { name: number }).first().waitFor();
});

test("the same bill again is pointed out, and a person answers and decides", async () => {
  await clerk.page.goto("/coverage");
  await clerk.page.getByLabel("Member number").fill(number);
  await clerk.page.getByLabel("Date of birth").fill("1985-05-17");
  await clerk.page.getByLabel("Date of service").fill(day(0));
  await clerk.page.getByLabel("Service code").fill("CONSULT");
  await clerk.press("Check");
  await clerk.press("Start a claim");
  await expect(clerk.page).toHaveURL(/\/claims\/[0-9a-f-]{36}$/);
  secondPath = new URL(clerk.page.url()).pathname;
  await clerk.page.getByLabel("Code").fill("CONSULT");
  await clerk.page.getByLabel("Description").fill("Eye consultation");
  await clerk.page.getByLabel("Quantity").fill("1");
  await clerk.page.getByLabel(/Price/).fill("15000.00");
  await clerk.press("Save");
  await clerk.sees("Total NGN 15,000.00");
  await clerk.press("Submit to the insurer");
  await clerk.sees("Submitted, waiting for a reviewer");

  const { page } = firstReviewer;
  await page.goto(secondPath);
  await firstReviewer.press("Take this claim");
  await expect(page.getByRole("heading", { name: /Looks like the same bill twice/ })).toBeVisible({ timeout: 30_000 });
  await expect(page.getByRole("link", { name: "Open the other claim" })).toHaveAttribute("href", claimPath);
  await expect(page.getByRole("button", { name: "Record decision" })).toHaveCount(0);
  await firstReviewer.sees("Answer the marked hints first.");
  // The reading service is off in this run: people can still work.
  await firstReviewer.sees("You can work without waiting.");
  await page.getByLabel("Was this hint useful?").first().selectOption("no");
  await page.getByLabel("What did you find?").first().fill("Two eyes, two visits.");
  await firstReviewer.press("Save answer");
  await firstReviewer.sees("Two eyes, two visits.");
  await expect(page.getByRole("button", { name: "Record decision" })).toBeVisible();

  // Nobody at the clinic, and not the member, learns about hints.
  const id = secondPath.split("/").at(-1);
  for (const person of [clerk, member, admin, preparer]) expect(await person.status(`/claims/${id}/hints`)).toBe(403);
  await clerk.page.reload();
  await expect(clerk.page.getByRole("heading", { level: 2 }).first()).toBeVisible();
  await expect(clerk.page.getByText(/closer look|same bill/)).toHaveCount(0);
  await member.page.goto(`/my/claims/${id}`);
  await member.sees("Being reviewed");
  await expect(member.page.getByText(/closer look|same bill/)).toHaveCount(0);
});

test("a summary names its sources, says who wrote it, and stays with the reviewers", async () => {
  const { page } = firstReviewer;
  await page.goto(claimPath);
  await firstReviewer.press("Prepare summary");
  await firstReviewer.sees(/The claim has 1 service for NGN 20,000.00 in total/);
  await firstReviewer.sees("Built from our own rules, without a language model. Language models are switched off.");
  await page.getByText("Sources: the facts behind it").click();
  await expect(page.getByText("F1", { exact: true })).toBeVisible();
  const id = claimPath.split("/").at(-1);
  for (const person of [clerk, member, admin, preparer]) expect(await person.status(`/claims/${id}/summary`)).toBe(403);
  await clerk.page.goto(claimPath);
  await expect(clerk.page.getByRole("heading", { name: "Summary" })).toHaveCount(0);
});

test("questions about totals are answered, and unclear ones are not guessed", async () => {
  const { page } = admin;
  await page.goto("/questions");
  await page.getByLabel("Your question").fill("How many claims were approved this month?");
  await admin.press("Ask");
  await expect(page.getByRole("status").getByRole("heading", { name: "2" })).toBeVisible();
  await admin.sees(/Claims approved, fully or partly, this month/);
  await page.getByLabel("Your question").fill("How many claims got turned away?");
  await admin.press("Ask");
  await admin.sees("I am not sure what you mean");
  await page.getByLabel("Your question").fill(`What about ${number}?`);
  await admin.press("Ask");
  await admin.sees("Please leave out member numbers");
  await page.getByLabel("What").selectOption("AmountPaid");
  await admin.press("Show");
  await admin.sees("NGN 13,500.00");
  await clerk.page.goto("/questions");
  await clerk.sees("This page is not for your role.");
});

test("frames are covered once: used up, refused, appealed and free again", async ({ browser }) => {
  test.setTimeout(240_000);
  const { page } = admin;
  const person = `${number}-EYE`;
  await page.goto("/coverage");
  await page.getByText("Add a plan", { exact: true }).click();
  await page.getByLabel("Plan name").fill("ZC-Fictional Eye Care");
  await admin.press("Add plan");
  const card = page.locator("section.card").filter({ has: page.getByRole("heading", { name: "ZC-Fictional Eye Care" }) });
  await card.getByText("Add a version").click();
  await card.getByLabel("First day").fill(day(-100));
  await card.getByLabel("Last day").fill(day(200));
  await card.getByLabel("Yearly limit in naira").fill("400000.00");
  await card.getByRole("button", { name: "Add version" }).click();
  await card.getByText("Add a benefit").click();
  await card.getByLabel("Benefit code").fill("FRAMES");
  await card.getByLabel("Name", { exact: true }).fill("Frames");
  await card.getByLabel("Most the insurer pays").fill("50000.00");
  await card.getByLabel("How many (optional)").fill("1");
  await card.getByLabel("In how many months").fill("24");
  await card.getByLabel("What is not included").fill("No sunglasses");
  await card.getByRole("button", { name: "Add benefit" }).click();
  await expect(card.getByText("Insurer pays up to NGN 50,000.00 in this plan period, 1 piece in 24 months")).toBeVisible();
  await card.getByText("Add a service").click();
  await card.getByLabel("Code", { exact: false }).last().fill("FRAME");
  await card.getByLabel("Description").fill("Spectacle frame");
  await card.getByLabel("Kind of service").selectOption("Frames");
  await card.getByLabel("Price in naira").fill("50000.00");
  await card.getByRole("combobox", { name: /^Benefit/ }).selectOption({ label: "Frames" });
  await card.getByRole("button", { name: "Add service" }).click();
  await expect(card.getByRole("cell", { name: /FRAME, Spectacle frame/ })).toBeVisible();
  expect(await inspect(page, "/coverage", "insurer draft with benefits")).toEqual([]);
  await card.getByRole("button", { name: "Publish" }).click();
  await page.getByRole("alertdialog").getByRole("button", { name: "Yes, publish" }).click();
  await expect(card.getByText("Published")).toBeVisible();
  const plans = await (await admin.context.request.get("/api/v1/plans")).json() as { name: string; versions: { id: string }[] }[];
  const { id: memberId } = await admin.send("/insured-members", { memberNumber: person, displayName: "Fictional Glasses", dateOfBirth: "1985-05-17" });
  await admin.send("/enrollments", { memberId, planVersionId: plans.find((p) => p.name === "ZC-Fictional Eye Care")!.versions[0].id, startsOn: day(-60), endsOn: day(100) });

  const patientEmail = newEmail("glasses");
  await admin.send(`/insured-members/${memberId}/account`, { email: patientEmail });
  const patient = await Person.join(browser, patientEmail, "Fictional Glasses");
  /** Everything at once: only for clinic staff who signed in with two steps. */
  const overview = async (who: Person) => {
    await who.page.goto("/coverage");
    await who.page.getByLabel("Member number").fill(person);
    await who.page.getByLabel("Date of birth").fill("1985-05-17");
    await who.page.getByLabel("Date of service").fill(day(0));
    await who.press("Check");
  };
  await overview(clinicAdmin);
  await clinicAdmin.sees("Eye care benefits, ZC-Fictional Eye Care");
  await clinicAdmin.sees("Left of the yearly limit: NGN 400,000.00 of NGN 400,000.00");
  await clinicAdmin.sees("Frames: 1 piece and NGN 50,000.00");
  await clinicAdmin.sees("Not included: No sunglasses");
  expect(await inspect(clinicAdmin.page, "/coverage", "clinic overview")).toEqual([]);

  const check = async () => {
    await clerk.page.goto("/coverage");
    await clerk.page.getByLabel("Member number").fill(person);
    await clerk.page.getByLabel("Date of birth").fill("1985-05-17");
    await clerk.page.getByLabel("Date of service").fill(day(0));
    await clerk.page.getByLabel("Service code").fill("FRAME");
    await clerk.press("Check");
  };
  await check();
  await clerk.sees("The member pays NGN 5,000.00.");
  await clerk.press("Start a claim");
  await expect(clerk.page).toHaveURL(/\/claims\/[0-9a-f-]{36}$/);
  const path = new URL(clerk.page.url()).pathname;
  await clerk.page.getByLabel("Code").fill("FRAME");
  await clerk.page.getByLabel("Description").fill("Spectacle frame");
  await clerk.page.getByLabel(/Price/).fill("65000.00");
  await clerk.press("Save");
  await clerk.sees("Total NGN 65,000.00");
  await clerk.press("Submit to the insurer");
  await clerk.sees("Submitted, waiting for a reviewer");

  await firstReviewer.page.goto(path);
  await firstReviewer.press("Take this claim");
  await firstReviewer.sees("Frames: 1 piece and NGN 50,000.00 of the insurer's part left before this claim");
  await expect(firstReviewer.page.getByLabel(/Allow for FRAME/)).toHaveValue("50000.00");
  expect(await inspect(firstReviewer.page, path, "reviewer claim with benefit")).toEqual([]);
  await firstReviewer.page.getByLabel("Main reason").selectOption("PriceAbovePlan");
  await firstReviewer.page.getByLabel("Explanation for the clinic and the member").fill("The plan pays for frames up to its price.");
  await firstReviewer.pressAndAgree("Record decision", "It cannot be edited afterwards", "Yes, record it");
  await firstReviewer.sees("Decision 1: Partly approved");

  await check();
  await clerk.sees("The member has already used up this benefit of the plan.");
  await expect(clerk.page.getByText(/50,000|45,000/)).toHaveCount(0); // the simple check gives no figures
  await overview(clinicAdmin);
  await clinicAdmin.sees("Benefit used up");
  await clinicAdmin.sees("Left of the yearly limit: NGN 355,000.00 of NGN 400,000.00");
  await expect(clinicAdmin.page.getByText(/[Ff]ree again|2028|2029/)).toHaveCount(0); // that would tell when it was used
  await patient.page.goto("/my");
  await patient.sees(/Free again from \d{4}-\d{2}-\d{2}/);
  await expect(patient.page.getByRole("row", { name: new RegExp(`${clinic} All your benefits`) }).first()).toBeVisible();
  await expect(patient.page.getByText("Fictional Clinic Admin")).toHaveCount(0); // the clinic, not the person
  expect(await inspect(patient.page, "/my", "member with benefits")).toEqual([]);
  await clerk.page.goto(path);
  await clerk.page.getByLabel("Why should it be looked at again?").fill("Please check again.");
  await clerk.press("Appeal");
  await clerk.sees("Appealed, waiting for another reviewer");
  await secondReviewer.page.goto(path);
  await secondReviewer.press("Take this claim");
  await secondReviewer.page.getByLabel(/Allow for FRAME/).fill("0");
  await secondReviewer.page.getByLabel("Main reason").selectOption("MissingEvidence");
  await secondReviewer.page.getByLabel("Explanation for the clinic and the member").fill("There is no prescription.");
  await secondReviewer.pressAndAgree("Record decision", "It cannot be edited afterwards", "Yes, record it");
  await secondReviewer.sees("Decision 2: Not approved");
  await check();
  await clerk.sees("The member pays NGN 5,000.00."); // refused, so the benefit is free again
  await patient.page.reload();
  await patient.sees("1 piece and NGN 50,000.00 from your insurer left");
  expect(patient.problems).toEqual([]);
});

test("treatment is authorized on screen, used by one claim, paid, and followed by the patient", async ({ browser }) => {
  test.setTimeout(240_000);
  const person = `${number}-AUTH`;
  const plan = await admin.send("/plans", { name: "ZC-Fictional Ask First" });
  const version = await admin.send(`/plans/${plan.id}/versions`, { startsOn: day(-100), endsOn: day(200), annualLimit: "400000.00" });
  const benefit = await admin.send(`/plan-versions/${version.id}/benefits`, { code: "LENSES", name: "Lenses", times: 2, everyMonths: 24 });
  await admin.page.goto("/coverage");
  const card = admin.page.locator("section.card").filter({ has: admin.page.getByRole("heading", { name: "ZC-Fictional Ask First" }) });
  await card.getByText("Add a service").click();
  await card.getByLabel("Code", { exact: false }).last().fill("PROG");
  await card.getByLabel("Description").fill("Progressive lens");
  await card.getByLabel("Price in naira").fill("40000.00");
  await card.getByRole("combobox", { name: /^Benefit/ }).selectOption(benefit.id);
  await card.getByLabel("Must a clinic ask before treatment?").selectOption("yes");
  await card.getByRole("button", { name: "Add service" }).click();
  await expect(card.getByRole("cell", { name: /PROG, Progressive lens.*Needs authorization before treatment/ })).toBeVisible();
  await admin.send(`/plan-versions/${version.id}/publish`, {});
  const { id: memberId } = await admin.send("/insured-members", { memberNumber: person, displayName: "Fictional Lenses", dateOfBirth: "1985-05-17" });
  await admin.send("/enrollments", { memberId, planVersionId: version.id, startsOn: day(-60), endsOn: day(100) });
  const patientEmail = newEmail("lenses");
  await admin.send(`/insured-members/${memberId}/account`, { email: patientEmail });
  const patient = await Person.join(browser, patientEmail, "Fictional Lenses");

  const check = async () => {
    await clerk.page.goto("/coverage");
    await clerk.page.getByLabel("Member number").fill(person);
    await clerk.page.getByLabel("Date of birth").fill("1985-05-17");
    await clerk.page.getByLabel("Date of service").fill(day(0));
    await clerk.page.getByLabel("Service code").fill("PROG");
    await clerk.press("Check");
  };
  await check();
  await clerk.sees("Needs authorization.");
  expect(await inspect(clerk.page, "/coverage", "clinic check that needs authorization")).toEqual([]);
  await clerk.page.getByRole("link", { name: "Ask for authorization" }).click();
  await clerk.sees("Urgent care never waits for this");
  await clerk.page.getByLabel("How many pieces").fill("2");
  await expect(clerk.page.getByLabel("Your price for one, in naira")).toHaveValue("40000.00");
  expect(await inspect(clerk.page, "/authorizations/new", "clinic new request")).toEqual([]);
  await clerk.page.getByLabel("Why does the patient need this?").fill("Reading and distance glasses in one.");
  await clerk.press("Send to the insurer");
  await expect(clerk.page).toHaveURL(/\/authorizations\/[0-9a-f-]{36}$/);
  const path = new URL(clerk.page.url()).pathname;
  await clerk.sees("Waiting for a reviewer");
  await patient.page.goto("/my");
  await patient.sees("Urgent care does not have to wait for this.");

  await firstReviewer.page.goto("/home");
  await firstReviewer.page.getByRole("link", { name: /New authorization requests 1/ }).click();
  await firstReviewer.page.getByRole("link", { name: person }).click();
  await firstReviewer.press("Take this request");
  await firstReviewer.page.getByLabel("What do you need?").fill("Is this for both eyes?");
  await firstReviewer.press("Send question");
  await firstReviewer.sees("The insurer has a question");
  await clerk.page.goto("/home");
  await clerk.page.getByRole("link", { name: /Authorizations: questions to answer 1/ }).click();
  await clerk.page.getByRole("button", { name: `${person}: The insurer has a question` }).click();
  await clerk.sees("Is this for both eyes?");
  await clerk.page.getByLabel("Your answer").fill("Only for one eye.");
  await clerk.press("Send answer");
  await clerk.sees("Waiting for a reviewer");

  await firstReviewer.page.reload();
  await firstReviewer.press("Take this request");
  await firstReviewer.sees("Lenses: 2 pieces left before this request");
  await expect(firstReviewer.page.getByLabel(/Allow for Progressive lens/)).toHaveValue("80000.00");
  expect(await inspect(firstReviewer.page, path, "reviewer decides a request")).toEqual([]);
  await firstReviewer.page.getByLabel(/Allow for Progressive lens/).fill("40000.00");
  await firstReviewer.page.getByLabel("Explanation for the clinic and the patient").fill("One lens is enough.");
  await firstReviewer.pressAndAgree("Record decision", "It cannot be edited afterwards", "Yes, record it");
  await firstReviewer.sees("Decision 1: Partly approved");

  await clerk.page.reload();
  await clerk.sees(/Code DEMO-AUTH-[A-Z0-9]{10}/);
  await clerk.sees("This is not a payment.");
  expect(await inspect(clerk.page, path, "clinic approved request")).toEqual([]);
  await patient.page.reload();
  await patient.sees("1 of 2 approved. You pay NGN 4,000.00");
  await patient.sees("Set aside for approved treatment: NGN 36,000.00.");
  await expect(patient.page.getByText(/Fictional Reviewer|Reading and distance/)).toHaveCount(0);
  expect(await inspect(patient.page, "/my", "member with an authorization")).toEqual([]);

  await check();
  await clerk.press("Start a claim");
  await expect(clerk.page).toHaveURL(/\/claims\/[0-9a-f-]{36}$/);
  const claim = new URL(clerk.page.url()).pathname;
  await clerk.page.getByLabel("Code").fill("PROG");
  await clerk.page.getByLabel("Description").fill("Progressive lens");
  await clerk.page.getByLabel(/Price/).fill("40000.00");
  await clerk.press("Save");
  await clerk.sees("PROG: the plan asks for an authorization, and none that fits is linked.");
  expect(await inspect(clerk.page, claim, "claim without its authorization")).toEqual([]);
  await clerk.press("Use for this claim");
  await expect(clerk.page.getByText("Something is missing")).toHaveCount(0);
  await clerk.press("Submit to the insurer");
  await clerk.sees("Submitted, waiting for a reviewer");
  await clerk.page.goto(path);
  await clerk.sees("Used by a claim");
  await expect(clerk.page.getByRole("button", { name: "Cancel this request" })).toHaveCount(0);

  await firstReviewer.page.goto(claim);
  await firstReviewer.press("Take this claim");
  await expect(firstReviewer.page.getByLabel(/Allow for PROG/)).toHaveValue("40000.00");
  await firstReviewer.pressAndAgree("Record decision", "It cannot be edited afterwards", "Yes, record it");
  await firstReviewer.sees("Decision 1: Approved");
  await preparer.page.goto("/payments");
  await preparer.press("Prepare payment");
  await preparer.sees("You prepared this, so another officer must authorize it.");
  await authorizer.page.goto("/payments");
  await authorizer.pressAndAgree("Authorize", "NGN 36,000.00? This is simulated money.", "Yes, authorize");
  await patient.page.reload();
  await patient.sees("Clinic paid (simulated)");
  await patient.sees("The clinic has sent its claim.");
  await expect(patient.page.getByText("Set aside for approved treatment")).toHaveCount(0); // now it counts as used, once
  await patient.sees("used NGN 36,000.00.");
  expect(await stranger.status(`/authorizations/${path.split("/").at(-1)}`)).toBe(403);
  await authorizer.page.goto("/authorizations");
  await authorizer.sees("This page is not for your role.");
  expect(patient.problems).toEqual([]);
});

test("glasses are counted as frames and lenses, with the eye named, across a renewal", async ({ browser }) => {
  test.setTimeout(240_000);
  const person = `${number}-PAIR`;
  const { page } = admin;
  const plan = await admin.send("/plans", { name: "ZC-Fictional Pairs" });
  const version = await admin.send(`/plans/${plan.id}/versions`, { startsOn: day(-100), endsOn: day(200), annualLimit: "400000.00" });
  await page.goto("/coverage");
  const card = page.locator("section.card").filter({ has: page.getByRole("heading", { name: "ZC-Fictional Pairs" }) });
  const draft = card.locator(".version").first();
  await draft.getByText("Add a benefit").click();
  const benefit = async (code: string, name: string, more: () => Promise<void>) => {
    await draft.getByLabel("Benefit code").fill(code);
    await draft.getByLabel("Name", { exact: true }).fill(name);
    await more();
    await draft.getByRole("button", { name: "Add benefit" }).click();
    await expect(draft.getByRole("cell", { name: new RegExp(`${name}.*${code}`) })).toBeVisible();
  };
  await benefit("EYE", "Eye care", async () => {
    await draft.getByLabel("Most the insurer pays").fill("120000.00");
    await draft.getByLabel("Is this a larger limit").selectOption("new");
  });
  await benefit("GLASSES", "Glasses", async () => {
    await draft.getByLabel("Most the insurer pays").fill("45000.00");
    await draft.getByLabel("How many (optional)").fill("1");
    await draft.getByLabel("In how many months").fill("24");
    await draft.getByLabel("What is counted?").selectOption("Pairs");
    await draft.getByLabel("Money starts again").fill("24");
    await draft.getByLabel("Also counts in a larger limit").selectOption({ label: "Eye care" });
  });
  await admin.sees("Insurer pays up to NGN 45,000.00 in 24 months, 1 pair of glasses in 24 months");
  await admin.sees(`Counts care from ${day(-100)}`);
  await draft.getByText("Add a service").click();
  for (const [code, description, category, price, part, eye] of [["FRAME", "Spectacle frame", "Frames", "30000.00", "Frame", "no"], ["LENS", "Single vision lens", "Lenses", "10000.00", "Lens", "yes"],
    ["COAT", "Anti-glare coating", "Lenses", "5000.00", "Extra", "no"]]) {
    await draft.getByLabel("Code", { exact: false }).last().fill(code);
    await draft.getByLabel("Description").fill(description);
    await draft.getByLabel("Kind of service").selectOption(category);
    await draft.getByLabel("Price in naira").fill(price);
    await draft.getByLabel("Member pays, in percent").fill("0");
    await draft.getByRole("combobox", { name: /^Benefit/ }).selectOption({ label: "Glasses" });
    await draft.getByLabel("Part of a pair of glasses").selectOption(part);
    await draft.getByLabel("Must a clinic say which eye?").selectOption(eye);
    await draft.getByRole("button", { name: "Add service" }).click();
    await expect(draft.getByRole("cell", { name: new RegExp(`${code}, ${description}`) })).toBeVisible();
  }
  const benefits = (await (await admin.context.request.get("/api/v1/plans")).json() as { id: string; versions: { benefits: { id: string; code: string }[] }[] }[]).find((p) => p.id === plan.id)!.versions[0].benefits;
  await admin.send(`/plan-versions/${version.id}/services`, { code: "SPECIAL", description: "Special lens", isCovered: true, price: "20000.00", memberPercent: 0, waitingDays: 0, category: "Lenses",
    benefitId: benefits.find((b) => b.code === "GLASSES")!.id, needsAuthorization: true, part: "Lens", asksEye: true });
  await page.reload();
  expect(await inspect(page, "/coverage", "insurer draft with pairs")).toEqual([]);
  await draft.getByRole("button", { name: "Publish" }).click();
  await page.getByRole("alertdialog").getByRole("button", { name: "Yes, publish" }).click();
  await expect(draft.getByText("Published")).toBeVisible();

  // A renewal that gives the benefit another name would start the limit again. It is not published by accident.
  const next = await admin.send(`/plans/${plan.id}/versions`, { startsOn: day(201), endsOn: day(560), annualLimit: "400000.00" });
  await admin.send(`/plan-versions/${next.id}/benefits`, { code: "SPECTACLES", name: "Spectacles", times: 1, everyMonths: 24, counting: "Pairs" });
  await page.reload();
  await card.getByRole("button", { name: "Publish" }).click();
  await admin.sees('Earlier use of "Glasses" would not count any more.');
  await admin.sees("Not published. This version would forget earlier use.");
  expect(await inspect(page, "/coverage", "insurer renewal that would forget")).toEqual([]);
  await expect(card.getByText("Draft", { exact: true })).toBeVisible();

  const { id: memberId } = await admin.send("/insured-members", { memberNumber: person, displayName: "Fictional Pair", dateOfBirth: "1985-05-17" });
  await admin.send("/enrollments", { memberId, planVersionId: version.id, startsOn: day(-60), endsOn: day(100) });
  const patientEmail = newEmail("pair");
  await admin.send(`/insured-members/${memberId}/account`, { email: patientEmail });
  const patient = await Person.join(browser, patientEmail, "Fictional Pair");
  const check = async (who: Person, service: string) => {
    await who.page.goto("/coverage");
    await who.page.getByLabel("Member number").fill(person);
    await who.page.getByLabel("Date of birth").fill("1985-05-17");
    await who.page.getByLabel("Date of service").fill(day(0));
    await who.page.getByLabel("Service code").fill(service);
    await who.press("Check");
  };
  await check(clinicAdmin, "");
  await clinicAdmin.sees("Glasses: 1 frame, 2 lenses and NGN 45,000.00. Eye care: NGN 120,000.00");
  expect(await inspect(clinicAdmin.page, "/coverage", "clinic overview with pairs")).toEqual([]);

  // A request before treatment names the eye.
  await check(clerk, "SPECIAL");
  await clerk.page.getByRole("link", { name: "Ask for authorization" }).click();
  await clerk.page.getByLabel("Why does the patient need this?").fill("The usual lens is not enough.");
  await clerk.press("Send to the insurer");
  await expect(clerk.page).toHaveURL(/\/new\//); // the browser asks for the eye first
  await clerk.page.getByLabel("Which eye?").selectOption({ label: "Right eye (OD)" });
  expect(await inspect(clerk.page, "/authorizations/new", "clinic request with an eye")).toEqual([]);
  await clerk.press("Send to the insurer");
  await expect(clerk.page).toHaveURL(/\/authorizations\/[0-9a-f-]{36}$/);
  await clerk.sees(/SPECIAL\. Right eye \(OD\)/);
  await clerk.pressAndAgree("Cancel this request", "This cannot be undone", "Yes, cancel it");
  await clerk.sees("Cancelled");

  await check(clerk, "LENS");
  await clerk.press("Start a claim");
  await expect(clerk.page).toHaveURL(/\/claims\/[0-9a-f-]{36}$/);
  const path = new URL(clerk.page.url()).pathname;
  const items = [["FRAME", "Spectacle frame", "30000.00", ""], ["LENS", "Single vision lens", "10000.00", "Right eye (OD)"], ["LENS", "Single vision lens", "10000.00", ""], ["COAT", "Anti-glare coating", "5000.00", ""]];
  for (const [i, [code, description, price, eye]] of items.entries()) {
    if (i > 0) await clerk.press("Add another service");
    const one = clerk.page.getByRole("group", { name: `Service ${i + 1}` });
    await one.getByLabel("Code").fill(code);
    await one.getByLabel("Description").fill(description);
    await one.getByLabel(/Price/).fill(price);
    if (eye) await one.getByLabel("Which eye?").selectOption({ label: eye });
  }
  await clerk.press("Save");
  await clerk.sees("Total NGN 55,000.00");
  await clerk.press("Submit to the insurer");
  await clerk.sees("Say which eye: LENS. The plan asks for it.");
  await clerk.page.getByRole("group", { name: "Service 3" }).getByLabel("Which eye?").selectOption({ label: "Left eye (OS)" });
  await clerk.press("Save");
  await expect(clerk.page.getByRole("group", { name: "Service 3" }).getByLabel("Which eye?")).toHaveValue("Left");
  expect(await inspect(clerk.page, path, "clinic claim with eyes")).toEqual([]);
  await clerk.press("Submit to the insurer");
  await clerk.sees("Submitted, waiting for a reviewer");

  await firstReviewer.page.goto(path);
  await firstReviewer.press("Take this claim");
  await firstReviewer.sees("Glasses: 1 frame, 2 lenses and NGN 45,000.00 of the insurer's part left before this claim. Eye care, the larger limit: NGN 120,000.00 left");
  // Not enough money for everything: from top to bottom, extras last.
  await expect(firstReviewer.page.getByLabel(/Allow for FRAME/)).toHaveValue("30000.00");
  await expect(firstReviewer.page.getByLabel(/Allow for LENS, Right eye \(OD\)/)).toHaveValue("10000.00");
  await expect(firstReviewer.page.getByLabel(/Allow for LENS, Left eye \(OS\)/)).toHaveValue("5000.00");
  await expect(firstReviewer.page.getByLabel(/Allow for COAT/)).toHaveValue("0.00");
  expect(await inspect(firstReviewer.page, path, "reviewer claim with pairs")).toEqual([]);
  await firstReviewer.page.getByLabel("Main reason").selectOption("LimitReached");
  await firstReviewer.page.getByLabel("Explanation for the clinic and the member").fill("The limit for glasses is reached.");
  await firstReviewer.pressAndAgree("Record decision", "It cannot be edited afterwards", "Yes, record it");
  await firstReviewer.sees("Decision 1: Partly approved");

  await check(clinicAdmin, "");
  await clinicAdmin.sees("Benefit used up");
  await clinicAdmin.sees("Glasses: 0 frames, 0 lenses and NGN 0.00. Eye care: NGN 75,000.00");
  await patient.page.goto("/my");
  await patient.sees("Used up");
  await patient.sees("Also counts in Eye care");
  await patient.sees(/Free again from \d{4}-\d{2}-\d{2}/);
  await patient.sees("NGN 75,000.00 from your insurer left");
  expect(await inspect(patient.page, "/my", "member with pairs")).toEqual([]);
  await patient.page.goto(`/my${path}`);
  await patient.sees("Left eye (OS)");
  await patient.sees("If the clinic charged more than that, ask it about the rest.");
  expect(await inspect(patient.page, `/my${path}`, "member claim with eyes")).toEqual([]);
  expect(patient.problems).toEqual([]);
});

test("one visit: services typed once, a second authorization during care, one claim", async () => {
  test.setTimeout(240_000);
  const person = `${number}-VISIT`;
  const plan = await admin.send("/plans", { name: "ZC-Fictional One Visit" });
  const version = await admin.send(`/plans/${plan.id}/versions`, { startsOn: day(-100), endsOn: day(200), annualLimit: "400000.00" });
  for (const [code, description, price, category, needsAuthorization, asksEye] of [["CONSULT", "Eye consultation", "15000.00", "Consultation", false, false],
    ["PRESSURE", "Eye pressure test", "10000.00", "Investigation", true, false], ["OCT", "OCT scan", "35000.00", "Investigation", true, true]]) {
    await admin.send(`/plan-versions/${version.id}/services`, { code, description, isCovered: true, price, memberPercent: 10, waitingDays: 0, category, needsAuthorization, asksEye });
  }
  await admin.send(`/plan-versions/${version.id}/publish`, {});
  const { id: memberId } = await admin.send("/insured-members", { memberNumber: person, displayName: "Fictional Visitor", dateOfBirth: "1985-05-17" });
  await admin.send("/enrollments", { memberId, planVersionId: version.id, startsOn: day(-60), endsOn: day(100) });

  const { page } = clerk;
  await page.goto("/coverage");
  await page.getByLabel("Member number").fill(person);
  await page.getByLabel("Date of birth").fill("1985-05-17");
  await page.getByLabel("Date of service").fill(day(0));
  await page.getByLabel("Service code").fill("CONSULT");
  await clerk.press("Check");
  await clerk.press("Start a visit");
  await expect(page).toHaveURL(/\/visits\/[0-9a-f-]{36}$/);
  const path = new URL(page.url()).pathname;
  await clerk.sees("Add the services of this visit.");
  const service = (n: number) => page.getByRole("group", { name: `Service ${n}` });
  const add = async (n: number, name: string, price: string) => {
    if (n > 1) await clerk.press("Add another service");
    await service(n).getByRole("combobox", { name: /^Service/ }).selectOption({ label: name });
    await service(n).getByLabel("Your price for one, in naira").fill(price);
  };
  await add(1, "Eye consultation", "15000.00");
  await add(2, "Eye pressure test", "9000.00");
  await page.getByText("Referral (optional)").click();
  await page.getByLabel("Who sent the patient").fill("ZC-Fictional Family Clinic");
  await page.getByLabel("Date of the referral").fill(day(-3));
  await clerk.press("Save");
  await clerk.sees("Ask the insurer before treatment. Urgent care never waits for this.");
  expect(await inspect(page, path, "clinic visit to ask")).toEqual([]);

  /** The clinic asks from the visit, and the insurer agrees. */
  const agreed = async (allowed: string) => {
    await page.getByLabel("Why does the patient need this?").fill("The doctor needs this test today.");
    await clerk.press("Ask the insurer");
    await clerk.sees("Waiting for the insurer's answer.");
    await firstReviewer.page.goto("/authorizations");
    await firstReviewer.page.getByRole("row", { name: new RegExp(`${person}.*Waiting for a reviewer`) }).getByRole("link", { name: person }).click();
    await firstReviewer.press("Take this request");
    await expect(firstReviewer.page.getByLabel(/^Allow for/)).toHaveValue(allowed);
    await firstReviewer.pressAndAgree("Record decision", "It cannot be edited afterwards", "Yes, record it");
    await firstReviewer.sees("Decision 1: Approved");
    await page.reload();
    await clerk.sees("Approved");
  };
  await agreed("9000.00");
  await clerk.press("Prepare the claim");
  await expect(page).toHaveURL(/\/claims\/[0-9a-f-]{36}$/);
  const claim = new URL(page.url()).pathname;
  await clerk.sees("Total NGN 24,000.00");
  await expect(page.getByLabel("Note for the insurer (optional)")).toHaveValue(`Referred by ZC-Fictional Family Clinic on ${day(-3)}.`);

  // During care the doctor orders a scan. The same visit, the same claim.
  await page.getByRole("link", { name: "The visit" }).click();
  await add(3, "OCT scan", "35000.00");
  await service(3).getByLabel("Which eye?").selectOption({ label: "Left eye (OS)" });
  await clerk.press("Save");
  await clerk.sees("OCT scan, Left eye (OS), NGN 35,000.00");
  await agreed("35000.00");
  await clerk.pressAndAgree("Take over again", "Replace the services in the claim draft", "Yes, replace them");
  await expect(page).toHaveURL(new RegExp(claim));
  await clerk.sees("Total NGN 59,000.00");
  await expect(page.getByRole("link", { name: /^DEMO-AUTH-/ })).toHaveCount(2);
  await expect(page.getByText("Something is missing")).toHaveCount(0);
  expect(await inspect(page, claim, "clinic claim with two authorizations")).toEqual([]);
  await clerk.press("Submit to the insurer");
  await clerk.sees("Submitted, waiting for a reviewer");
  await page.goto(path);
  await clerk.sees("The claim is with the insurer. This visit can no longer change.");
  await expect(page.getByRole("button", { name: "Save" })).toHaveCount(0);
  expect(await inspect(page, path, "clinic visit after sending")).toEqual([]);

  await firstReviewer.page.goto(claim);
  await firstReviewer.press("Take this claim");
  await expect(firstReviewer.page.getByText(/^Authorized: DEMO-AUTH-/)).toHaveCount(2);
  await expect(firstReviewer.page.getByRole("link", { name: "The visit" })).toHaveCount(0);
  await firstReviewer.pressAndAgree("Record decision", "It cannot be edited afterwards", "Yes, record it");
  await firstReviewer.sees("Decision 1: Approved");
  await page.goto("/visits");
  await expect(page.getByRole("row", { name: new RegExp(`${person}.*Claim sent.*59,000.00`) })).toBeVisible();
  expect(await inspect(page, "/visits", "clinic visits")).toEqual([]);

  const id = path.split("/").at(-1);
  for (const who of [admin, firstReviewer, member, operator]) expect(await who.status(`/visits/${id}`)).toBe(403);
  await firstReviewer.page.goto(path);
  await firstReviewer.sees("This page is not for your role.");
});

test("a verified parent follows the child's claim, appeals, and loses access when the link ends", async () => {
  test.setTimeout(240_000);
  const person = `${number}-CHILD`;
  const born = day(-3300); // nine years old
  const plan = await admin.send("/plans", { name: "ZC-Fictional Family" });
  const version = await admin.send(`/plans/${plan.id}/versions`, { startsOn: day(-100), endsOn: day(200), annualLimit: "300000.00" });
  await admin.send(`/plan-versions/${version.id}/services`, { code: "CONSULT", description: "Eye consultation", isCovered: true, price: "15000.00", memberPercent: 10, waitingDays: 0 });
  await admin.send(`/plan-versions/${version.id}/publish`, {});
  const { id: childId } = await admin.send("/insured-members", { memberNumber: person, displayName: "Fictional Child", dateOfBirth: born });
  await admin.send("/insured-members", { memberNumber: `${number}-WIFE`, displayName: "Fictional Partner", dateOfBirth: "1986-07-08" });
  await admin.send("/enrollments", { memberId: childId, planVersionId: version.id, startsOn: day(-60), endsOn: day(100) });
  await clerk.page.goto("/coverage");
  await clerk.page.getByLabel("Member number").fill(person);
  await clerk.page.getByLabel("Date of birth").fill(born);
  await clerk.page.getByLabel("Date of service").fill(day(0));
  await clerk.page.getByLabel("Service code").fill("CONSULT");
  await clerk.press("Check");
  await clerk.press("Start a claim");
  await expect(clerk.page).toHaveURL(/\/claims\/[0-9a-f-]{36}$/);
  const claim = new URL(clerk.page.url()).pathname;
  await clerk.page.getByLabel("Code").fill("CONSULT");
  await clerk.page.getByLabel("Description").fill("Eye consultation");
  await clerk.page.getByLabel(/Price/).fill("15000.00");
  await clerk.press("Save");
  await clerk.sees("Total NGN 15,000.00");
  await clerk.press("Submit to the insurer");
  await clerk.sees("Submitted, waiting for a reviewer");
  await firstReviewer.page.goto(claim);
  await firstReviewer.press("Take this claim");
  await firstReviewer.page.getByLabel(/Allow for CONSULT/).fill("0");
  await firstReviewer.page.getByLabel("Main reason").selectOption("MissingEvidence");
  await firstReviewer.page.getByLabel("Explanation for the clinic and the member").fill("Please send the report.");
  await firstReviewer.pressAndAgree("Record decision", "It cannot be edited afterwards", "Yes, record it");
  await firstReviewer.sees("Decision 1: Not approved");

  const childPage = `/my/children/${childId}`;
  await member.page.goto("/my");
  await member.sees("Who asked about this cover");
  await expect(member.page.getByRole("heading", { name: "My children" })).toHaveCount(0);
  await member.page.goto(childPage);
  await member.sees("You cannot see this.");

  // The insurer links them. A partner is an adult, so that is refused.
  const { page } = admin;
  await page.goto("/account");
  await page.getByText("Link a parent or guardian to a child").click();
  for (const name of ["Child, under 18", "Parent or guardian, a member with an account"]) await expect(page.getByLabel(name)).toHaveValue(""); // nobody is chosen for the administrator
  await page.getByLabel("Parent or guardian, a member with an account").selectOption({ label: `${number}, Fictional Patient` });
  await page.getByLabel("Who is this to the child?").selectOption("Parent");
  await page.getByLabel("What did you look at?").selectOption("Birth certificate");
  await page.getByLabel("Child, under 18").selectOption({ label: `${number}-WIFE, Fictional Partner` });
  await admin.pressAndAgree("Link them", "Fictional Partner", "Yes, I checked the proof");
  await admin.sees("This member is 18 or older.");
  await page.getByLabel("Child, under 18").selectOption({ label: `${person}, Fictional Child` });
  await admin.pressAndAgree("Link them", "Fictional Child", "Yes, I checked the proof");
  await admin.sees("Can see this child");
  expect(await inspect(page, "/account", "insurer with a family link")).toEqual([]);

  await member.page.goto("/my");
  await expect(member.page.getByText(person)).toBeVisible();
  expect(await inspect(member.page, "/my", "parent with a child")).toEqual([]);
  await member.page.getByRole("link", { name: "Fictional Child" }).click();
  await member.sees("You see this as the parent of Fictional Child");
  await expect(member.page.getByText(number, { exact: true })).toHaveCount(0); // nothing of the parent's own cover
  expect(await inspect(member.page, childPage, "child cover for a parent")).toEqual([]);
  await member.page.getByRole("link", { name: clinic }).first().click();
  await member.sees("Decision 1: Not approved");
  await member.sees("The record will say that a parent or guardian appealed for the child.");
  await member.page.getByLabel("Why should it be looked at again?").fill("The report is on its way.");
  await member.press("Appeal");
  await member.sees("(by you)");
  expect(await inspect(member.page, childPage, "child claim for a parent")).toEqual([]);
  await clerk.page.reload();
  await clerk.sees("(by a parent or guardian)");
  expect(await stranger.status(`${childPage}/coverage`)).toBe(404);

  await admin.pressAndAgree("End this link", "It works at once", "Yes, end it");
  await admin.sees("No access");
  await member.page.reload();
  await expect(member.page.getByText("This claim was not found.")).toBeVisible();
  await member.page.goto(childPage);
  await member.sees("You cannot see this.");
  expect(member.problems).toEqual([]);
});

test("an outside insurer's answer is written down, checked by a colleague, and never called approved", async () => {
  test.setTimeout(240_000);
  const { page } = clerk;
  const name = "ZC-Fictional Paper Health";
  const localTime = (minutesAgo: number) => { const d = new Date(Date.now() - minutesAgo * 60_000 - new Date().getTimezoneOffset() * 60_000); return d.toISOString().slice(0, 16); };
  await clinicAdmin.page.goto("/outside");
  await clinicAdmin.page.getByLabel("Name").fill("A Real Company");
  await clinicAdmin.press("Add insurer");
  await clinicAdmin.sees("Real insurers are not allowed yet.");
  await clinicAdmin.page.getByLabel("Name").fill(insurer); // it is on ZubeClaim, with a contract
  await clinicAdmin.press("Add insurer");
  await clinicAdmin.sees("This insurer uses ZubeClaim");
  await clinicAdmin.page.getByLabel("Name").fill(name);
  await clinicAdmin.press("Add insurer");
  await expect(clinicAdmin.page.locator(".file-name", { hasText: name })).toBeVisible();

  await page.goto("/outside");
  await clerk.sees("Recorded by your clinic.");
  await expect(page.getByRole("button", { name: "Add insurer" })).toHaveCount(0);
  await page.getByRole("link", { name: "Write down an answer" }).click();
  await page.getByRole("combobox", { name: /^Insurer/ }).selectOption(name);
  await page.getByLabel("Your file number for the patient").fill("F-1024");
  await page.getByLabel("Initials").fill("A.O.");
  await page.getByLabel("Day of care").fill(day(0));
  await page.getByRole("textbox", { name: /^Service/ }).fill("Progressive lens");
  await page.getByLabel("Quantity").fill("2");
  await page.getByRole("combobox", { name: /^Answer/ }).selectOption("The insurer said yes");
  await page.getByLabel("Amount the insurer named, in naira").fill("36000.00");
  await page.getByLabel("Last day it is good for").fill(day(30));
  await page.getByLabel("How did the answer come?").selectOption("Telephone");
  await page.getByLabel("Who answered?").fill("0801 234 5678");
  await page.getByLabel("When?").fill(localTime(120));
  await page.getByLabel(/The insurer's number/).fill("PH-4411");
  await clerk.press("Write it down");
  await clerk.sees("This looks like a national or phone number");
  await page.getByLabel("Who answered?").fill("Fictional Agent");
  expect(await inspect(page, "/outside/new", "clinic writes down an outside answer")).toEqual([]);
  await clerk.press("Write it down");
  await expect(page).toHaveURL(/\/outside\/[0-9a-f-]{36}$/);
  const path = new URL(page.url()).pathname;
  await clerk.sees("Not checked: by telephone, no document");
  await clerk.sees("A colleague must check this.");
  await expect(page.getByRole("heading", { name: "Check it" })).toHaveCount(0);
  await page.getByLabel("Add a document").setInputFiles({ name: "note.pdf", mimeType: "application/pdf", buffer: Buffer.from("%PDF-1.7\nfictional\n%%EOF") });
  await clerk.sees("Locked: waiting for the virus scan"); // no scanner in this run, so it stays locked

  await clinicAdmin.page.goto("/home");
  await clinicAdmin.page.getByRole("link", { name: /Outside answers to check 1/ }).click();
  await clinicAdmin.page.getByRole("link", { name: "F-1024, AO" }).click();
  await expect(clinicAdmin.page.getByRole("option", { name: "I compared the document" })).toHaveCount(0); // it is locked
  await clinicAdmin.page.getByLabel("How did you check?").selectOption("I called the insurer back");
  await clinicAdmin.page.getByLabel("Who answered your call?").fill("Second Agent");
  await clinicAdmin.page.getByLabel("When did you call?").fill(localTime(1));
  expect(await inspect(clinicAdmin.page, path, "colleague checks an outside answer")).toEqual([]);
  await clinicAdmin.press("I checked it, everything fits");
  await clinicAdmin.sees("Checked: called the insurer back");
  await expect(clinicAdmin.page.locator("main")).not.toContainText(/approved|authorized/i);
  await page.reload();
  await clerk.sees(/called the insurer back and spoke to Second Agent, by Fictional Clinic Admin/);
  await expect(page.getByRole("button", { name: "Scan now" })).toBeVisible(); // the file can still be unlocked
  await expect(page.getByLabel("Add a document")).toHaveCount(0); // but nothing is added behind the checker's back
  expect(await inspect(page, path, "checked outside answer")).toEqual([]);

  await page.goto("/work");
  await page.getByLabel("Show").selectOption("Everything");
  await expect(page.getByRole("row", { name: /F-1024, AO Recorded by your clinic.*Checked/ })).toBeVisible();
  await page.getByLabel("Kind").selectOption("Claim");
  await expect(page.getByRole("link", { name: "F-1024, AO" })).toHaveCount(0);
  await expect(page.getByRole("link", { name: number, exact: true }).first()).toBeVisible();

  await page.goto(path);
  await page.getByText("End this record").first().click();
  await page.getByLabel("Why?").fill("Written down by mistake.");
  await clerk.pressAndAgree("End this record", "It stays readable", "Yes, end it");
  await clerk.sees("This record has ended.");
  await expect(page.getByLabel("Add a document")).toHaveCount(0);
  const id = path.split("/").at(-1);
  for (const who of [admin, firstReviewer, member, operator]) expect(await who.status(`/outside-records/${id}`)).toBe(403);
  await firstReviewer.page.goto(path);
  await firstReviewer.sees("This page is not for your role.");
});

test("front desk, insurance desk and billing each see their own part, and hand work over", async ({ browser }) => {
  test.setTimeout(240_000);
  const { page } = clinicAdmin;
  const [frontEmail, billEmail] = [newEmail("reception"), newEmail("billing")];
  await page.goto("/account");
  await expect(page.getByRole("checkbox", { name: /^Front desk/ }).last()).toBeVisible();
  const invite = page.locator("form", { has: page.getByRole("button", { name: "Send invitation" }) });
  await expect(invite.getByRole("checkbox", { name: /^Front desk/ })).toBeChecked(); // a new employee starts here
  await expect(invite.getByRole("checkbox", { name: /^Insurance desk/ })).not.toBeChecked();
  await expect(invite.getByLabel("Role")).toHaveValue(""); // nobody becomes an administrator by accident
  await invite.getByLabel("Email").fill(frontEmail);
  await invite.getByLabel("Role").selectOption("Clinic staff");
  await clinicAdmin.press("Send invitation");
  await clinicAdmin.sees("Invitation created.");
  const front = await Person.join(browser, frontEmail, "Fictional Receptionist", false); // no two-step sign-in needed
  await invite.getByLabel("Email").fill(billEmail);
  await invite.getByLabel("Role").selectOption("Clinic staff");
  await invite.getByRole("checkbox", { name: /^Front desk/ }).uncheck();
  await invite.getByRole("checkbox", { name: /^Billing/ }).check();
  const second = page.waitForResponse((r) => r.request().method() === "POST" && r.url().includes("/invitations"));
  await clinicAdmin.press("Send invitation");
  await second;
  const bill = await Person.join(browser, billEmail, "Fictional Bookkeeper");

  // The receptionist opens a visit. Asking the insurer and sending the claim are not offered.
  await expect(front.page.getByRole("navigation", { name: "Main" }).getByRole("link", { name: "Claims" })).toHaveCount(0);
  await front.page.goto("/coverage");
  await front.page.getByLabel("Member number").fill(`${number}-VISIT`);
  await front.page.getByLabel("Date of birth").fill("1985-05-17");
  await front.page.getByLabel("Date of service").fill(day(-1));
  await front.press("Check");
  await front.sees("To see all benefits, first turn on two-step sign-in"); // one service can be checked without it
  await front.page.getByLabel("Service code").fill("CONSULT");
  await front.press("Check");
  await expect(front.page.getByRole("button", { name: "Start a visit" })).toBeVisible();
  await expect(front.page.getByRole("button", { name: "Start a claim" })).toHaveCount(0);
  await front.press("Start a visit");
  await expect(front.page).toHaveURL(/\/visits\/[0-9a-f-]{36}$/);
  const visit = new URL(front.page.url()).pathname;
  const service = front.page.getByRole("group", { name: "Service 1" });
  await service.getByRole("combobox", { name: /^Service/ }).selectOption({ label: "Eye pressure test" });
  await service.getByLabel("Your price for one, in naira").fill("9000.00");
  await front.press("Save");
  await front.sees("Your part is done.");
  await expect(front.page.getByRole("button", { name: /Ask the insurer|Prepare the claim/ })).toHaveCount(0);
  expect(await inspect(front.page, visit, "front desk visit")).toEqual([]);
  await front.page.goto("/claims");
  await front.sees("Your clinic's administrator gives duties.");
  for (const path of ["/claims", "/authorizations", "/outside-records", `/claims/${claimPath.split("/").at(-1)}`]) expect(await front.status(path)).toBe(403);

  // The insurance desk takes the visit and passes it to the receptionist.
  await clerk.page.goto("/work");
  const row = (who: Person) => who.page.getByRole("row", { name: new RegExp(`${number}-VISIT Visit.*Continue the visit`) }).first();
  await row(clerk).getByRole("button", { name: /^Take/ }).click();
  await expect(row(clerk)).toContainText("You");
  await row(clerk).getByText("Hand over").click();
  await row(clerk).getByLabel("Pass to").selectOption("Fictional Receptionist");
  await clerk.page.getByLabel("Show").selectOption("Everything");
  await expect(row(clerk)).toContainText("Fictional Receptionist");
  expect(await inspect(clerk.page, "/work", "clinic work")).toEqual([]);
  await front.page.goto("/work");
  await expect(row(front)).toContainText("You");
  await front.page.getByLabel("Show").selectOption("Everything");
  await expect(front.page.getByRole("row", { name: /Claim/ }).first()).toBeVisible(); // it sees where claims stand
  await expect(front.page.getByRole("row", { name: /Claim/ }).getByRole("link")).toHaveCount(0); // but cannot open them
  expect(await inspect(front.page, "/work", "front desk work")).toEqual([]);

  // Billing sees amounts, and no services, reasons or documents.
  await bill.page.goto("/claims");
  await bill.page.getByRole("link", { name: `${number}-EYE` }).first().click();
  await bill.sees("You see the amounts.");
  await bill.sees("Decision 2");
  await expect(bill.page.locator("main")).not.toContainText(/prescription|Spectacle frame|The plan pays/);
  expect(await inspect(bill.page, new URL(bill.page.url()).pathname, "billing claim")).toEqual([]);
  expect(await bill.status("/visits")).toBe(403);

  await page.getByText("Change duties").click();
  expect(await inspect(page, "/account", "clinic duties")).toEqual([]);
  expect([...front.problems, ...bill.problems]).toEqual([]);
});

test("an insurer that is late is late for everybody to see, and takes an approval back with a reason", async ({ browser }) => {
  test.setTimeout(240_000);
  const person = `${number}-WAIT`;
  const plan = await admin.send("/plans", { name: "ZC-Fictional In Time" });
  const version = await admin.send(`/plans/${plan.id}/versions`, { startsOn: day(-100), endsOn: day(200), annualLimit: "400000.00" });
  await admin.send(`/plan-versions/${version.id}/services`, { code: "OCT", description: "OCT scan", isCovered: true, price: "35000.00", memberPercent: 10, waitingDays: 0, category: "Investigation", needsAuthorization: true });
  await admin.send(`/plan-versions/${version.id}/publish`, {});
  const { id: memberId } = await admin.send("/insured-members", { memberNumber: person, displayName: "Fictional Waiter", dateOfBirth: "1985-05-17" });
  await admin.send("/enrollments", { memberId, planVersionId: version.id, startsOn: day(-60), endsOn: day(100) });
  const patientEmail = newEmail("waiter");
  await admin.send(`/insured-members/${memberId}/account`, { email: patientEmail });
  const patient = await Person.join(browser, patientEmail, "Fictional Waiter");

  const { page } = clerk;
  await page.goto("/coverage");
  await page.getByLabel("Member number").fill(person);
  await page.getByLabel("Date of birth").fill("1985-05-17");
  await page.getByLabel("Date of service").fill(day(3));
  await page.getByLabel("Service code").fill("OCT");
  await clerk.press("Check");
  await page.getByRole("link", { name: "Ask for authorization" }).click();
  await page.getByLabel("Why does the patient need this?").fill("Swelling must be measured.");
  await clerk.press("Send to the insurer");
  await expect(page).toHaveURL(/\/authorizations\/[0-9a-f-]{36}$/);
  const path = new URL(page.url()).pathname;
  await clerk.sees(/^Answer due by /);
  await clerk.sees("Time to answer, set by the insurer: 1 hour.");
  // Before the time is over, only urgent care can be noted, and nothing is chosen for the person.
  await expect(page.getByLabel("Why before the answer?")).toHaveValue("");
  await expect(page.getByLabel("Why before the answer?").getByRole("option")).toHaveText(["Choose", "Urgent care"]);
  // The scanner is switched off in this run, so the file must stay locked for both sides.
  await page.getByLabel("Add a document").setInputFiles({ name: "scan.pdf", mimeType: "application/pdf", buffer: Buffer.from("%PDF-1.4\n%%EOF\n") });
  await clerk.sees("Locked: waiting for the virus scan");
  expect(await inspect(page, path, "clinic waits for an answer")).toEqual([]);

  passTime(path, 61);
  await page.goto("/home");
  await page.getByRole("link", { name: /Insurer did not answer in time 1/ }).click();
  await page.getByRole("link", { name: person }).click();
  await clerk.sees("No answer is not an approval.");
  await patient.page.goto("/my");
  await patient.sees("Your insurer has not answered in time. Urgent care does not have to wait for this.");
  await page.getByLabel("Why before the answer?").selectOption({ label: "No answer in time" });
  await page.getByLabel("Day of treatment").fill(day(0));
  await clerk.press("Note the treatment");
  await clerk.sees("A claim gets nothing for it unless the insurer approves.");
  await expect(page.getByRole("button", { name: "Note the treatment" })).toHaveCount(0);
  expect(await inspect(page, path, "clinic treated without an answer")).toEqual([]);

  await firstReviewer.page.goto("/home");
  await firstReviewer.page.getByRole("link", { name: /Requests past your answer time 1/ }).click();
  await expect(firstReviewer.page.getByRole("row").nth(1)).toContainText(person); // the late one comes first
  expect(await inspect(firstReviewer.page, "/authorizations", "reviewer list with a late answer")).toEqual([]);
  await firstReviewer.page.getByRole("link", { name: person }).click();
  await firstReviewer.sees("No answer in time, treated on");
  await firstReviewer.sees("Locked: waiting for the virus scan");
  await expect(firstReviewer.page.getByLabel("Add a document")).toHaveCount(0);

  await clerk.pressAndAgree("This note is a mistake", "Both stay in the history.", "Yes, it is a mistake");
  await clerk.sees("was marked as a mistake.");
  await firstReviewer.page.reload();
  await firstReviewer.sees("The clinic and the patient see this too.");
  await firstReviewer.press("Take this request");
  await firstReviewer.pressAndAgree("Record decision", "It cannot be edited afterwards", "Yes, record it");
  await firstReviewer.sees("Answered late");

  // The day of care is in three days and no claim uses the approval, so the insurer can still take it back.
  await firstReviewer.page.getByLabel("Why? The clinic and the patient read this").fill("Entered for the wrong person.");
  expect(await inspect(firstReviewer.page, path, "reviewer can take it back")).toEqual([]);
  await firstReviewer.pressAndAgree("Take the approval back", "The clinic and the patient will read the reason.", "Yes, take it back");
  await firstReviewer.sees("Do not use this approval any more");
  await page.goto("/work");
  await clerk.sees("The insurer took its approval back. Read why and tell the patient");
  await page.goto(path);
  await clerk.sees("Entered for the wrong person.");
  await expect(page.getByRole("button", { name: "Cancel this request" })).toHaveCount(0);
  expect(await inspect(page, path, "clinic approval taken back")).toEqual([]);
  await patient.page.reload();
  await patient.sees("Your insurer says: Entered for the wrong person.");
  await expect(patient.page.getByText(/Code DEMO-AUTH|1 of 1 approved/)).toHaveCount(0);
  expect(await inspect(patient.page, "/my", "member approval taken back")).toEqual([]);

  // The administrator promises another time, and sees how often the promise was kept.
  await admin.page.goto("/account");
  await admin.page.getByLabel("Hours to answer a request").fill("4");
  await admin.page.locator("form").filter({ has: admin.page.getByLabel("Hours to answer a request") }).getByRole("button", { name: "Save" }).click();
  await admin.sees("Saved. It applies to new requests.");
  await admin.page.goto("/home");
  await expect(admin.page.getByRole("link", { name: /Requests answered in time, last 30 days \d+%/ })).toBeVisible();
  await page.goto(path);
  await clerk.sees("Time to answer, set by the insurer: 1 hour."); // the older request keeps its time
  expect(patient.problems).toEqual([]);
});

test("the patient sees two prices before care, chooses the cheaper one, and the claim is checked for gaps", async ({ browser }) => {
  test.setTimeout(240_000);
  const person = `${number}-PRICE`;
  const plan = await admin.send("/plans", { name: "ZC-Fictional Clear Prices" });
  const version = await admin.send(`/plans/${plan.id}/versions`, { startsOn: day(-100), endsOn: day(200), annualLimit: "400000.00" });
  const benefit = await admin.send(`/plan-versions/${version.id}/benefits`, { code: "GLASSES", name: "Glasses", amountLimit: "25000.00", times: 1, everyMonths: 24, counting: "Pairs" });
  for (const [code, description, price, part, asksEye, needsAuthorization, benefitId] of [["FRAME", "Frame", "30000.00", "Frame", false, false, benefit.id], ["LENS", "Single vision lens", "4000.00", "Lens", true, false, benefit.id],
    ["OCT", "OCT scan", "35000.00", "None", false, true, null]]) {
    await admin.send(`/plan-versions/${version.id}/services`, { code, description, isCovered: true, price, memberPercent: 0, waitingDays: 0, category: benefitId ? "Lenses" : "Investigation", part, asksEye, needsAuthorization, benefitId });
  }
  await admin.send(`/plan-versions/${version.id}/publish`, {});
  const { id: memberId } = await admin.send("/insured-members", { memberNumber: person, displayName: "Fictional Buyer", dateOfBirth: "1985-05-17" });
  await admin.send("/enrollments", { memberId, planVersionId: version.id, startsOn: day(-60), endsOn: day(100) });
  const patientEmail = newEmail("buyer");
  await admin.send(`/insured-members/${memberId}/account`, { email: patientEmail });
  const patient = await Person.join(browser, patientEmail, "Fictional Buyer");

  const { page } = clerk;
  await page.goto("/coverage");
  await page.getByLabel("Member number").fill(person);
  await page.getByLabel("Date of birth").fill("1985-05-17");
  await page.getByLabel("Date of service").fill(day(0));
  await page.getByLabel("Service code").fill("FRAME");
  await clerk.press("Check");
  await clerk.press("Start a visit");
  await expect(page).toHaveURL(/\/visits\/[0-9a-f-]{36}$/);
  const visit = new URL(page.url()).pathname;
  const service = (n: number) => page.getByRole("group", { name: `Service ${n}` });
  await service(1).getByRole("combobox", { name: /^Service/ }).selectOption({ label: "Frame" });
  await service(1).getByLabel("Your price for one, in naira").fill("30000.00");
  await clerk.press("Add another service");
  await service(2).getByRole("combobox", { name: /^Service/ }).selectOption({ label: "Single vision lens" });
  await service(2).getByLabel("Quantity").fill("2");
  await service(2).getByLabel("Your price for one, in naira").fill("4000.00");
  await service(2).getByRole("combobox", { name: /eye/i }).selectOption({ index: 3 });
  await clerk.press("Save");
  await page.getByRole("link", { name: "Cost estimate" }).click();
  await clerk.sees("No estimate yet.");
  await page.getByLabel(/Show another choice beside it/).check();
  await service(1).getByLabel("Your price for one, in naira").fill("20000.00");
  await clerk.press("Make the estimate");
  await clerk.sees("Estimate, not a guarantee");
  // The cheaper one for the patient stands first, and both look the same.
  const cards = page.locator("section.card");
  await expect(cards.nth(0)).toContainText(/The other choice\s*Patient pays\s*NGN 3,000\.00\s*Insurer pays, about\s*NGN 25,000\.00\s*Total\s*NGN 28,000\.00/);
  await expect(cards.nth(1)).toContainText(/As entered in the visit\s*Patient pays\s*NGN 13,000\.00/);
  expect(await inspect(page, `${visit}/quotation`, "clinic estimate with two choices")).toEqual([]);
  await page.emulateMedia({ media: "print" });
  await expect(page.getByRole("button", { name: "The patient chooses this" }).first()).toBeHidden();
  await expect(cards.nth(0)).toBeVisible();
  await page.emulateMedia({ media: null });

  await patient.page.goto("/my");
  await patient.sees("Cost estimates");
  await patient.sees("The insurer decides after the claim");
  await expect(patient.page.getByText(/Fictional Clerk/)).toHaveCount(0);
  expect(await inspect(patient.page, "/my", "member with an estimate")).toEqual([]);
  await clerk.pressAndAgree("The patient chooses this", "They replace the services of the visit.", "Yes, write it down");
  await clerk.sees("Choice written down");
  await patient.page.reload();
  await patient.page.getByText("Choice written down").click();
  await patient.sees("The patient's choice");

  // A service that still needs the insurer's yes: the patient sees the careful amount first.
  await page.goto(visit);
  await expect(service(1).getByLabel("Your price for one, in naira")).toHaveValue("20000.00");
  await clerk.press("Add another service");
  await service(3).getByRole("combobox", { name: /^Service/ }).selectOption({ label: "OCT scan" });
  await service(3).getByLabel("Your price for one, in naira").fill("35000.00");
  await clerk.press("Save");
  await clerk.sees("Ask the insurer before treatment.");
  await page.getByRole("link", { name: "Cost estimate" }).click();
  await clerk.sees("The visit was changed after this choice.");
  await clerk.press("Make the estimate");
  await clerk.sees("If the insurer agrees before treatment, the patient pays NGN 3,000.00.");
  await expect(cards.nth(0)).toContainText(/Patient pays\s*NGN 38,000\.00/);
  expect(await inspect(page, `${visit}/quotation`, "clinic estimate before the insurer agrees")).toEqual([]);

  // The claim names its gaps and can still be sent.
  await page.goto(visit);
  await clerk.press("Prepare the claim");
  await expect(page).toHaveURL(/\/claims\/[0-9a-f-]{36}$/);
  await clerk.sees("Please look at this first");
  await clerk.sees("OCT: the plan wants an authorization, and none that fits is linked.");
  await clerk.sees("LENS: more than what is left of a benefit or of the year.");
  await clerk.sees("You can still send the claim.");
  expect(await inspect(page, new URL(page.url()).pathname, "claim with gaps")).toEqual([]);
  await clerk.press("Submit to the insurer");
  await clerk.sees("Submitted, waiting for a reviewer");
  await expect(page.getByText("Is this claim complete?")).toHaveCount(0);
  await firstReviewer.page.goto(new URL(page.url()).pathname);
  await expect(firstReviewer.page.getByText(/estimate/i)).toHaveCount(0); // the insurer never sees one
  expect(patient.problems).toEqual([]);
});

/** Layout at five widths, and an accessibility check at the smallest and the largest. */
async function inspect(page: Page, path: string, name = path): Promise<string[]> {
  const findings: string[] = [];
  await expect(page.getByText("Loading", { exact: true })).toHaveCount(0);
  // Codes are random. With the widest letters the page must fit too, not only on lucky days.
  await page.evaluate(() => {
    const texts = document.createTreeWalker(document.body, NodeFilter.SHOW_TEXT);
    while (texts.nextNode()) texts.currentNode.nodeValue = texts.currentNode.nodeValue!.replace(/DEMO-AUTH-[A-Z0-9]{10}/g, "DEMO-AUTH-WWWWWWWWWW");
  });
  for (const width of [390, 768, 1280, 360, 1440]) {
    await page.setViewportSize({ width, height: 900 });
    const extra = await page.evaluate(() => document.documentElement.scrollWidth - document.documentElement.clientWidth);
    if (extra > 0) {
      const wide = await page.evaluate(() => [...document.querySelectorAll("main *")].filter((e) => e.getBoundingClientRect().right > document.documentElement.clientWidth && !e.closest(".table-scroll"))
        .map((e) => `${e.tagName.toLowerCase()} "${(e.textContent ?? "").slice(0, 40)}"`).slice(-2).join(", "));
      findings.push(`${name} at ${width}: ${extra} pixels too wide, ${wide}`);
    }
    if (width !== 360 && width !== 1440) continue; // the same content; checking the smallest and largest is enough
    // Only when asked: pictures for a design review. All people and claims in them are made up.
    if (process.env.ZUBECLAIM_PICTURES) await page.screenshot({ fullPage: true, timeout: 60_000, path: `${process.env.ZUBECLAIM_PICTURES}/${name.replace(/[0-9a-f-]{36}/, "one").replace(/[^a-z0-9]+/gi, "_")}-${width}.png` });
    const { violations } = await new AxeBuilder({ page }).withTags(["wcag2a", "wcag2aa", "wcag21a", "wcag21aa", "wcag22aa"]).analyze();
    findings.push(...violations.map((v) => `${name} at ${width}: ${v.id}, ${v.nodes[0].target.join(" ")}`));
  }
  await page.setViewportSize({ width: 1280, height: 720 });
  return findings;
}

test("billing sees what is unpaid, notes less money than agreed, and takes a wrong note back", async () => {
  const { page } = clerk;
  const claims = async () => (await (await clerk.context.request.get("/api/v1/clinic-money/claims")).json()) as { claimId: string; memberNumber: string; serviceDate: string; billed: string; agreed: string; difference: { kind: string } | null }[];
  const paid = (await claims()).find((c) => c.difference?.kind === "NothingArrived")!; // paid in an earlier journey, and nobody noted the money yet
  const naira = (amount: number) => `NGN ${amount.toLocaleString("en-NG", { minimumFractionDigits: 2 })}`;
  const agreed = Number(paid.agreed);

  await page.goto("/home");
  await page.getByRole("link", { name: "Money", exact: true }).click();
  await clerk.sees("Unpaid claims by age");
  await clerk.sees("These are your clinic's own notes.");
  await expect(page.getByText(paid.memberNumber)).toHaveCount(0); // sums first, no patient
  expect(await inspect(page, "/money", "clinic money sums")).toEqual([]);
  await page.getByRole("link", { name: "Single claims and notes" }).click();
  const differs = page.getByRole("tabpanel", { name: "What differs" }).locator("section.card").filter({ has: page.locator(`a[href="/claims/${paid.claimId}"]`) });
  await expect(differs).toContainText(`The insurer says it paid ${naira(agreed)}`);

  await page.getByRole("tab", { name: "Money that arrived" }).click();
  await page.getByLabel("From which insurer?").selectOption({ label: insurer });
  const field = page.getByLabel(`Member ${paid.memberNumber}, care on ${paid.serviceDate}, billed ${naira(Number(paid.billed))}`).first();
  await expect(field).toHaveValue(""); // never filled in beforehand
  await page.getByLabel("How much arrived, in naira?").fill((agreed - 400).toFixed(2));
  await page.getByLabel("On which day?").fill(day(0));
  await page.getByLabel("How?").selectOption({ label: "Bank transfer" });
  await page.getByLabel(/Text on the statement/).fill("TRF 1001");
  await field.fill((agreed - 500).toFixed(2));
  await clerk.sees("Not matched to a claim: NGN 100.00");
  expect(await inspect(page, "/money/claims", "clinic money by claim")).toEqual([]);
  await clerk.press("Write it down");
  await clerk.sees("Noted by your clinic");
  await page.getByRole("tab", { name: "What differs" }).click();
  await expect(differs).toContainText(`${naira(agreed - 500)} arrived for ${naira(agreed)}: NGN 500.00 missing since ${day(0)}.`);

  // The same money again is pointed out, and the person decides.
  await page.getByRole("tab", { name: "Money that arrived" }).click();
  await page.getByLabel("From which insurer?").selectOption({ label: insurer });
  await page.getByLabel("How much arrived, in naira?").fill((agreed - 400).toFixed(2));
  await page.getByLabel("On which day?").fill(day(0));
  await page.getByLabel("How?").selectOption({ label: "Bank transfer" });
  await page.getByLabel(/Text on the statement/).fill("trf 1001");
  await clerk.press("Write it down");
  await clerk.sees("This looks like money that is already noted");
  await expect(page.getByLabel("I looked: this is another payment")).not.toBeChecked();

  await page.getByText("This is a mistake").click();
  await page.getByLabel("Why?").fill("Typed from the wrong line.");
  await clerk.press("Take this note back");
  await clerk.sees("Typed from the wrong line.");
  await page.getByRole("tab", { name: "What differs" }).click();
  await expect(differs).toContainText("Nothing is noted as arrived.");
  for (const who of [admin, firstReviewer, preparer, member, operator]) expect(await who.status("/clinic-money")).toBe(403);
});

test("billing notes a bill to an outside insurer, finds the missing money, and its bill cannot vanish", async () => {
  test.setTimeout(180_000);
  const { page } = clerk;
  const localTime = (minutesAgo: number) => new Date(Date.now() - minutesAgo * 60_000 - new Date().getTimezoneOffset() * 60_000).toISOString().slice(0, 16);
  const write = async (patient: string, answer: string) => {
    await page.goto("/outside/new");
    await page.getByRole("combobox", { name: /^Insurer/ }).selectOption("ZC-Fictional Paper Health");
    await page.getByLabel("Your file number for the patient").fill(patient);
    await page.getByLabel("Initials").fill("B.K.");
    await page.getByLabel("Day of care").fill(day(0));
    await page.getByRole("textbox", { name: /^Service/ }).fill("Eye examination");
    await page.getByRole("combobox", { name: /^Answer/ }).selectOption(answer);
    await page.getByLabel("How did the answer come?").selectOption("Email");
    await page.getByLabel("Who answered?").fill("Fictional Agent");
    await page.getByLabel("When?").fill(localTime(60));
    await page.getByLabel(/^When had you asked/).fill(localTime(360));
  };
  await write("F-3001", "The insurer said yes");
  await expect(page.getByLabel(/^Why not everything/)).toHaveCount(0);
  await page.getByLabel("Amount the insurer named, in naira").fill("36000.00");
  await page.getByLabel("Last day it is good for").fill(day(30));
  await clerk.press("Write it down");
  await clerk.sees("Asked at");
  await write("F-3002", "The insurer said no");
  await page.getByLabel(/^Why not everything/).selectOption("A limit is reached");
  expect(await inspect(page, "/outside/new", "outside answer with a reason")).toEqual([]);
  await clerk.press("Write it down");
  await clerk.sees("Why not everything: A limit is reached");

  await page.goto("/money");
  await page.getByRole("tab", { name: "Insurers outside ZubeClaim" }).click();
  await clerk.sees("1 answer without a noted bill. Nothing is expected for it yet.");
  await clerk.sees("A limit is reached: 1 answer");
  await clerk.sees("2 answers: usually 5 hours, longest 5 hours.");
  await page.getByRole("link", { name: "Bills and notes" }).click();
  await clerk.sees("Nothing is sent to them");
  await expect(page.getByText("B.K.")).toHaveCount(0); // billing needs no initials
  await expect(page.getByText("F-3002")).toHaveCount(0); // nobody bills a "no"
  await page.locator("summary", { hasText: "Note the bill" }).click();
  await expect(page.getByLabel("Amount of the bill, in naira")).toHaveValue(""); // never filled in beforehand
  await page.getByLabel("Amount of the bill, in naira").fill("40000.00");
  await page.getByLabel("On which day did you send it?").fill(day(0));
  expect(await inspect(page, "/money/outside", "outside bill is noted")).toEqual([]);
  await clerk.press("Note this bill");
  await clerk.sees("No answer waits for a bill.");
  await page.getByRole("tab", { name: "Unpaid bills" }).click();
  await clerk.sees("Billed NGN 40,000.00. The insurer named NGN 36,000.00, so NGN 36,000.00 is expected.");

  await page.getByRole("tab", { name: "Money that arrived" }).click();
  await page.getByLabel("From which insurer?").selectOption("ZC-Fictional Paper Health");
  await page.getByLabel("How much arrived, in naira?").fill("35600.00");
  await page.getByLabel("On which day?").fill(day(0));
  await page.getByLabel("How?").selectOption("Cheque");
  const field = page.getByLabel(/^Patient F-3001, care on/);
  await expect(field).toHaveValue("");
  await field.fill("35500.00");
  await clerk.sees("Not matched to a bill: NGN 100.00");
  expect(await inspect(page, "/money/outside", "outside money is noted")).toEqual([]);
  await clerk.press("Write it down");
  await clerk.sees("Patient F-3001: NGN 35,500.00");
  await page.getByRole("tab", { name: "Unpaid bills" }).click();
  await clerk.sees(`NGN 35,500.00 arrived for NGN 36,000.00: NGN 500.00 missing since ${day(0)}.`);
  expect(await inspect(page, "/money/outside", "outside bill with missing money")).toEqual([]);

  await page.getByRole("tab", { name: "Every noted bill" }).click();
  await page.getByText("This is a mistake").locator("visible=true").click();
  await page.getByLabel("Why?").locator("visible=true").fill("Typed from the wrong line.");
  await page.getByRole("button", { name: "Take this note back" }).locator("visible=true").click();
  await clerk.sees("Money is noted for this bill. First take that note back.");
  await page.goto("/money");
  await page.getByRole("tab", { name: "Insurers outside ZubeClaim" }).click();
  await clerk.sees("Less arrived than agreed: 1 bill");
  expect(await inspect(page, "/money", "money sums with outside insurers")).toEqual([]);
  for (const who of [admin, firstReviewer, preparer, member, operator]) expect(await who.status("/clinic-money/outside")).toBe(403);
});

test("every signed-in page is readable, labelled and fits phone, tablet and computer", async () => {
  test.setTimeout(300_000);
  const id = claimPath.split("/").at(-1);
  const visits: [string, Page, string[]][] = [
    ["clinic", clerk.page, ["/home", "/coverage", "/authorizations", "/claims", claimPath, "/work", "/outside", "/account"]],
    ["reviewer", secondReviewer.page, ["/home", "/coverage", "/authorizations", claimPath]],
    ["first reviewer", firstReviewer.page, [secondPath]],
    ["insurer", admin.page, ["/coverage", "/payments", "/questions", "/audit", "/account"]],
    ["officer", authorizer.page, ["/payments"]],
    ["member", member.page, ["/my", `/my/claims/${id}`, "/account"]],
    ["operator", operator.page, ["/platform"]],
  ];
  const findings: string[] = [];
  for (const [who, page, paths] of visits) {
    for (const path of paths) {
      await page.goto(path);
      findings.push(...await inspect(page, path, `${who} ${path}`));
    }
  }
  await admin.page.goto("/coverage");
  for (const tab of ["Clinics", "Members"]) { // parts that are hidden at first
    await admin.page.getByRole("tab", { name: tab }).click();
    findings.push(...await inspect(admin.page, "/coverage", `insurer ${tab}`));
  }
  await operator.page.goto("/platform");
  await operator.page.getByRole("tab", { name: "Organizations" }).click();
  findings.push(...await inspect(operator.page, "/platform", "operator Organizations"));
  expect(findings).toEqual([]);
});

const publicPages = ["/", "/create-account", "/create-account/request", "/sign-in", "/solutions/clinics", "/solutions/insurers", "/solutions/members", "/security", "/privacy", "/terms", "/accessibility", "/invitation", "/reset", "/account", "/missing-page"];

test("every public page is readable, labelled and fits phone, tablet and computer", async ({ browser }) => {
  test.setTimeout(240_000);
  const { page } = visitor = await Person.visit(browser);
  const findings: string[] = [];
  for (const path of publicPages) {
    await page.goto(path);
    findings.push(...await inspect(page, path));
  }
  expect(findings).toEqual([]);
});

test("every public link leads somewhere, and pictures and fonts come from us", async () => {
  const { page } = visitor;
  const outside: string[] = [];
  page.on("request", (request) => { if (new URL(request.url()).origin !== new URL(page.url()).origin && page.url() !== "about:blank") outside.push(request.url()); });
  const links = new Set<string>();
  for (const path of publicPages) {
    await page.goto(path);
    for (const link of await page.locator("a[href]").evaluateAll((all) => all.map((a) => a.getAttribute("href")!))) links.add(link);
  }
  for (const link of links) {
    expect(link, "only our own pages").toMatch(/^[/#]/);
    const [path, part] = (link.startsWith("#") ? `/${link}` : link).split("#");
    expect((await page.goto(path || "/"))!.status(), link).toBe(200);
    if (part) await expect(page.locator(`#${part}`), link).toHaveCount(1);
  }
  await page.goto("/");
  await expect.poll(() => page.getByRole("img", { name: /slit lamp/ }).evaluate((image: HTMLImageElement) => image.naturalWidth)).toBeGreaterThan(0);
  expect(await page.evaluate(async () => { await document.fonts.ready; return [...document.fonts].some((f) => f.status === "loaded" && f.family.includes("jakarta")); })).toBe(true);
  expect(outside).toEqual([]);
});

test("the home page promises nothing that is not there", async () => {
  const { page } = visitor;
  await page.goto("/");
  await page.getByRole("tab", { name: "Eye care benefits" }).focus();
  await page.keyboard.press("ArrowRight");
  await expect(page.getByRole("tab", { name: "Prior authorization" })).toBeFocused();
  await expect(page.getByRole("tabpanel", { name: "Prior authorization" })).toContainText("Not a payment. The claim is still decided by a person.");
  await expect(page.getByText("Planned", { exact: true })).toHaveCount(0);
  await page.keyboard.press("End");
  await expect(page.getByRole("tabpanel", { name: "Settlements and tracking" })).toBeVisible();
  await expect(page.getByRole("tabpanel")).toHaveCount(1);
  await page.goto("/create-account");
  await expect(page.locator("form, input")).toHaveCount(0); // nothing that looks like a request we cannot receive
  await page.getByText("Insured member", { exact: true }).click();
  await visitor.sees("A member number and birth date alone never open an account.");
});

test("a clinic asks for access, the operator checks it, and its administrator joins", async ({ browser }) => {
  test.setTimeout(150_000);
  const asker = await Person.visit(browser);
  const { page } = asker;
  const name = `ZC-Fictional New Eye Clinic ${run}`, email = newEmail("asks");
  const ask = async (organization: string, address: string) => {
    await page.goto("/create-account");
    await page.getByText("Eye clinic or hospital", { exact: true }).click();
    await page.getByRole("link", { name: "Request access for Eye clinic or hospital" }).click();
    await page.getByLabel("Name of the organization").fill(organization);
    await page.getByLabel("City").fill("Lagos");
    await page.getByLabel("Your name").fill("Fictional Manager");
    await page.getByLabel("Your job title").fill("Practice manager");
    await page.getByLabel("Your work email").fill(address);
    await page.getByLabel("I may act for this organization.").check();
    await asker.press("Send request");
    await expect(page.getByRole("heading", { name: "We received your request" })).toBeFocused();
  };
  await ask(name, email);
  await asker.sees("No email is sent from this demonstration");
  await ask(`${clinic} <b>2</b>`, newEmail("copy")); // looks like the clinic that exists, and carries a piece of a web page

  const long = `ZC-Fictional${"Verylongnamewithoutanyspace".repeat(4)}${run}`; // a visitor may type anything
  await ask(long, `${"a".repeat(60)}@people.example`);

  await operator.page.goto("/platform");
  const card = (organization: string) => operator.page.getByRole("region", { name: organization, exact: true });
  await expect(card(name)).toContainText(email);
  await expect(card(`${clinic} <b>2</b>`)).toContainText(`the name is like the existing organization "${clinic}"`);
  await expect(card(name).locator("a")).toHaveCount(0);
  await expect(card(long)).toBeVisible();
  expect(await inspect(operator.page, "/platform", "operator waiting requests")).toEqual([]); // with requests of every kind on the page
  await card(name).getByRole("button", { name: "Approve" }).click(); // without saying how it was checked, nothing happens
  await expect(operator.page.getByRole("alertdialog")).toBeHidden();
  await card(name).getByLabel("How did you check").selectOption("CalledPublicNumber");
  await card(name).getByRole("button", { name: "Approve" }).click();
  await operator.page.getByRole("alertdialog").getByRole("button", { name: "Yes, approve" }).click();
  await expect(card(name)).toHaveCount(0);
  await operator.sees("Approved. Called a publicly listed number");
  await card(`${clinic} <b>2</b>`).getByText("Refuse", { exact: false }).first().click();
  await card(`${clinic} <b>2</b>`).getByRole("button", { name: "Refuse request" }).click();
  await operator.page.getByRole("alertdialog").getByRole("button", { name: "Yes, refuse" }).click();
  await operator.sees("Refused. Could not be verified");

  await card(long).getByText("Refuse", { exact: false }).first().click();
  await card(long).getByRole("button", { name: "Refuse request" }).click();
  await expect(operator.page.getByRole("alertdialog")).toBeInViewport();
  await operator.page.getByRole("alertdialog").getByRole("button", { name: "Yes, refuse" }).click();
  await expect(card(long)).toHaveCount(0);

  const newcomer = await Person.join(browser, email, "Fictional New Administrator");
  await newcomer.sees(name);
  expect(await newcomer.status("/platform/access-requests")).toBe(403);
  await operator.page.getByRole("link", { name: "Activity" }).click();
  await operator.sees("Organization created: Called a publicly listed number");
  await expect(operator.page.getByText(email)).toHaveCount(0);
  expect([...newcomer.problems, ...asker.problems]).toEqual([]);
});

test("menus work on a phone, with keyboard and Escape", async () => {
  const phone = { width: 390, height: 844 };
  const { page } = visitor;
  await page.setViewportSize(phone);
  await page.goto("/");
  const button = page.getByRole("button", { name: "Menu" });
  await button.click();
  await expect(page.getByRole("navigation", { name: "Small screen" }).getByRole("link", { name: "Sign in" })).toBeVisible();
  await page.keyboard.press("Escape");
  await expect(page.getByRole("navigation", { name: "Small screen" })).toHaveCount(0);
  await expect(button).toBeFocused();

  await clerk.page.setViewportSize(phone);
  await clerk.page.goto("/home");
  await clerk.page.getByRole("button", { name: "Menu" }).click();
  await expect(clerk.page.getByRole("dialog", { name: "Menu" })).toBeVisible();
  await clerk.page.getByRole("dialog", { name: "Menu" }).getByRole("link", { name: "Claims" }).click();
  await expect(clerk.page).toHaveURL(/\/claims$/);
  await expect(clerk.page.getByRole("dialog", { name: "Menu" })).toBeHidden();
  await clerk.page.setViewportSize({ width: 1280, height: 720 });
});

test("a final step can be left without anything happening", async () => {
  const { page } = operator;
  await page.goto("/platform");
  await page.getByRole("tab", { name: "Organizations" }).click();
  await operator.press(`Suspend ${clinic}`);
  await expect(page.getByRole("button", { name: "Go back" })).toBeFocused();
  await page.keyboard.press("Escape");
  await expect(page.getByRole("alertdialog")).toBeHidden();
  await operator.press(`Suspend ${clinic}`);
  await operator.press("Go back");
  await expect(page.getByRole("button", { name: `Suspend ${clinic}` })).toBeVisible();
  expect(await clerk.status("/claims")).toBe(200);
});

test("claims can be found, and signing out ends the session", async () => {
  const { page } = clerk;
  await page.goto("/claims");
  await expect(page.getByText("8 of 8 claims")).toBeVisible();
  await page.getByLabel("Status").selectOption({ label: "Paid (simulated)" });
  await expect(page.getByText("2 of 8 claims")).toBeVisible();
  await page.getByLabel("Find a member number or partner").fill("nobody");
  await clerk.sees("No claim fits.");
  await clerk.press("Sign out");
  await expect(page).toHaveURL(/\/sign-in$/);
  expect(await clerk.status("/claims")).toBe(401);
});

test("the keyboard alone is enough", async ({ browser }) => {
  const page = await (await browser.newContext()).newPage();
  await page.goto("/");
  await page.keyboard.press("Tab");
  await expect(page.getByRole("link", { name: "Skip to the content" })).toBeFocused();
  await expect(page.getByRole("link", { name: "Skip to the content" })).toBeInViewport();
  const signIn = page.getByRole("banner").getByRole("link", { name: "Sign in" });
  for (let i = 0; i < 12 && !await signIn.evaluate((link) => link === document.activeElement); i++) {
    await page.keyboard.press("Tab");
    expect(await page.evaluate(() => getComputedStyle(document.activeElement!).outlineStyle)).not.toBe("none"); // every stop is visible
  }
  await expect(signIn).toBeFocused();
  await page.keyboard.press("Enter");
  await expect(page).toHaveURL(/\/sign-in$/);
  await page.getByLabel("Email").focus();
  await page.keyboard.type("nobody@people.example");
  await page.keyboard.press("Tab");
  await page.keyboard.type("a wrong fictional phrase");
  await page.keyboard.press("Enter");
  await expect(page.getByText("Those details are not right")).toBeVisible();
});

test("nobody's browser reported an error", () => {
  expect([...everyone(), visitor].flatMap((person) => person.problems)).toEqual([]);
});
