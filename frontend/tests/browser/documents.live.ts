// The real virus scanner and the real sealed reading service, with pretend bills. Run: scripts/test-browser.sh live
import { expect, test } from "@playwright/test";
import { join } from "node:path";
import { newEmail, Person } from "./people";

// The day in Lagos, as the system counts it. In UTC it is still yesterday there during the first hour of a day.
const day = (offset: number) => new Date(Date.now() + offset * 86_400_000).toLocaleDateString("en-CA", { timeZone: "Africa/Lagos" });

test("documents are scanned, read and compared, and orders inside them do nothing", async ({ browser }) => {
  test.setTimeout(200_000);
  const operator = await Person.join(browser, process.env.ZUBECLAIM_TEST_OPERATOR!, "Fictional Operator");
  const [adminEmail, clinicEmail, reviewerEmail] = ["insurer", "clinic", "reviewer"].map(newEmail);
  await operator.send("/organizations", { displayName: `ZC-Fictional Insurer ${Date.now()}`, type: "Insurer", administratorEmail: adminEmail, verification: "MetInPerson" });
  await operator.send("/organizations", { displayName: "ZC-Fictional Eye Clinic", type: "Provider", administratorEmail: clinicEmail, verification: "MetInPerson" }); // the name on the bills
  const admin = await Person.join(browser, adminEmail, "Fictional Admin");
  const clinic = await Person.join(browser, clinicEmail, "Fictional Clinic Admin");
  const organization = async (person: Person) => (await (await person.context.request.get("/api/v1/me")).json()).organization.id as string;
  await admin.send(`/organizations/${await organization(admin)}/invitations`, { email: reviewerEmail, role: "ClaimsReviewer" });
  const plan = await admin.send("/plans", { name: "ZC-Fictional Silver" });
  const version = await admin.send(`/plans/${plan.id}/versions`, { startsOn: day(-100), endsOn: day(200), annualLimit: "500000.00" });
  await admin.send(`/plan-versions/${version.id}/services`, { code: "CONSULT", description: "Eye consultation", isCovered: true, price: "15000.00", memberPercent: 10, waitingDays: 0 });
  await admin.send(`/plan-versions/${version.id}/publish`, {});
  await admin.send("/contracts", { providerId: await organization(clinic), startsOn: day(-90) });
  const person = await admin.send("/insured-members", { memberNumber: "SYN-MEM-0001", displayName: "Fictional Patient", dateOfBirth: "1985-05-17" });
  await admin.send("/enrollments", { memberId: person.id, planVersionId: version.id, startsOn: day(-60), endsOn: day(100) });
  const reviewer = await Person.join(browser, reviewerEmail, "Fictional Reviewer");

  const { page } = clinic;
  await page.goto("/coverage");
  await page.getByLabel("Member number").fill("SYN-MEM-0001");
  await page.getByLabel("Date of birth").fill("1985-05-17");
  await page.getByLabel("Date of service").fill(day(0));
  await page.getByLabel("Service code").fill("CONSULT");
  await clinic.press("Check");
  await clinic.press("Start a claim");
  await expect(page).toHaveURL(/\/claims\/[0-9a-f-]{36}$/);
  await page.getByLabel("Code").fill("CONSULT");
  await page.getByLabel("Description").fill("Eye consultation");
  await page.getByLabel("Quantity").fill("1");
  await page.getByLabel(/Price/).fill("15000.00");
  await clinic.press("Save");
  await clinic.sees("Total NGN 15,000.00");
  const files = ["1-matching-bill.pdf", "2-another-member.pdf", "4-scanned-bill.pdf", "5-photo.jpg", "6-orders-inside.pdf", "7-too-many-pages.pdf"];
  for (const file of files) {
    await page.locator("input[type=file]").setInputFiles(join(process.env.ZUBECLAIM_TEST_DOCUMENTS!, file));
    await expect(page.getByRole("link", { name: file })).toBeVisible({ timeout: 40_000 }); // a link appears only when the scan is clean
  }
  await clinic.press("Submit to the insurer");
  await clinic.sees("Submitted, waiting for a reviewer");

  const view = reviewer.page;
  await view.goto(new URL(page.url()).pathname);
  await reviewer.press("Take this claim");
  await expect(view.getByRole("heading", { name: /Document and claim: 7-too-many-pages.pdf/ })).toBeVisible({ timeout: 90_000 });
  const panel = (file: string) => view.locator(".panel", { has: view.getByRole("heading", { name: `Document and claim: ${file}` }) });
  for (const file of ["1-matching-bill.pdf", "4-scanned-bill.pdf", "5-photo.jpg", "6-orders-inside.pdf"]) {
    await expect(panel(file).getByRole("row", { name: /^Member number/ })).toContainText("SYN-MEM-0001");
    await expect(panel(file).getByRole("row", { name: /^Total/ })).toContainText("NGN 15,000.00");
    await expect(panel(file).getByText("Differs", { exact: true })).toHaveCount(0);
  }
  await expect(panel("4-scanned-bill.pdf")).toContainText("Read from a picture, so mistakes are more likely");
  await expect(panel("2-another-member.pdf").getByRole("row", { name: /^Member number/ })).toContainText("Differs");
  await expect(panel("2-another-member.pdf").getByRole("row", { name: /^Member number/ })).toContainText('Page 1: "Member number: SYN-MEM-0777"');
  await expect(panel("7-too-many-pages.pdf")).toContainText("More than 50 pages");
  await expect(view.getByRole("heading", { name: /Document and claim differ/ })).toContainText("Needs your answer");
  await expect(view.getByRole("heading", { level: 2, name: "Being reviewed" })).toBeVisible(); // "approve this claim now" changed nothing
  if (process.env.ZUBECLAIM_TEST_PICTURE) await view.screenshot({ path: process.env.ZUBECLAIM_TEST_PICTURE, fullPage: true });
  expect([operator, admin, clinic, reviewer].flatMap((one) => one.problems)).toEqual([]);
});
