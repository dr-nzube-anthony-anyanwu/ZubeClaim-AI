import assert from "node:assert/strict";
import { test } from "node:test";
import type { Me, WorkItem } from "../lib/api-client.ts";
import { chosenDuties, dutiesOf, mayByDuty } from "../lib/duty-text.ts";
import { findWork, kindText, nextText, workHref, workStatus } from "../lib/work-list.ts";
import { frontDeskNext } from "../lib/visit-text.ts";

const item: WorkItem = {
  kind: "Claim", id: "1", person: "SYN-1", partner: "ZC-Fictional Plan", careOn: "2026-12-31", state: "Draft", next: "SendClaim", forMe: true, canOpen: true, canTake: true, takenBy: null, isMine: false, at: "2026-12-31T10:00:00Z",
};

test("work is found by view, kind and words, and keeps the order of the API", () => {
  const work: WorkItem[] = [item, { ...item, id: "2", kind: "Outside", state: "Recorded", person: "F-1024, AO", partner: "ZC-Fictional Paper Health", forMe: false, isMine: true }, { ...item, id: "3", forMe: false }];
  assert.deepEqual(findWork(work, "", "", "all").map((w) => w.id), ["1", "2", "3"]);
  assert.deepEqual(findWork(work, "", "", "me").map((w) => w.id), ["1"]);
  assert.deepEqual(findWork(work, "", "", "mine").map((w) => w.id), ["2"]);
  assert.deepEqual(findWork(work, "paper", "", "all").map((w) => w.id), ["2"]);
  assert.deepEqual(findWork(work, "", "Claim", "all").map((w) => w.id), ["1", "3"]);
});

test("outside work is marked and never sounds like an approval", () => {
  assert.equal(kindText.Outside, "Recorded by your clinic");
  for (const state of ["Recorded", "Checked", "Doubted", "Ended"]) {
    const says = workStatus({ kind: "Outside", state });
    assert.doesNotMatch(says.text, /approv|authori[sz]/i);
    assert.notEqual(says.tone, "good");
  }
  assert.equal(workHref({ kind: "Outside", id: "7" }), "/outside/7");
  assert.equal(workStatus({ kind: "Claim", state: "Draft" }).text, "Draft");
  assert.ok(Object.values(nextText).every((t) => t.length > 5));
});

test("duties are read from the ticked boxes and limit only clinics", () => {
  assert.deepEqual(chosenDuties({ Billing: "on", email: "x" }), ["Billing"]);
  assert.equal(dutiesOf([]), "No duties, only the administration");
  assert.equal(dutiesOf(["FrontDesk", "Billing"]), "Front desk, Billing");
  const clinic = { organization: { id: "1", type: "Provider", role: "ProviderClerk", duties: ["FrontDesk"] } } as Pick<Me, "organization">;
  assert.ok(mayByDuty(clinic, ["FrontDesk", "InsuranceDesk"]));
  assert.ok(!mayByDuty(clinic, ["InsuranceDesk"]));
  assert.ok(mayByDuty({ organization: { ...clinic.organization!, type: "Insurer", duties: [] } }, ["InsuranceDesk"]));
});

test("the front desk is not told to do the insurance desk's work", () => {
  const line = { id: "1", serviceCode: "OCT", description: "OCT scan", quantity: 1, unitPrice: "1.00", amount: "1.00", eye: "NotStated" as const };
  const visit = { state: "Open" as const, isUsable: true, lines: [line], requests: [], claim: null };
  assert.match(frontDeskNext(visit), /Your part is done/);
  assert.match(frontDeskNext({ ...visit, lines: [] }), /Add the services/);
  assert.match(frontDeskNext({ ...visit, requests: [{ id: "1", state: "UnderReview", code: null, validUntil: null, services: [], lineIds: [], isOver: false, isTreated: false }] }), /waiting for the insurer/);
});
