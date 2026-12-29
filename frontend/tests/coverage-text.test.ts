import assert from "node:assert/strict";
import { test } from "node:test";
import { explain, naira } from "../lib/coverage-text.ts";

test("money is shown exactly, without becoming a number", () => {
  assert.equal(naira("1500.00"), "NGN 1,500.00");
  assert.equal(naira("0.05"), "NGN 0.05");
  assert.equal(naira("-13500.00"), "-NGN 13,500.00");
  assert.equal(naira("999"), "NGN 999.00");
  assert.equal(naira("9999999999999.99"), "NGN 9,999,999,999,999.99");
  assert.equal(naira("90071992547409.93"), "NGN 90,071,992,547,409.93"); // larger than JavaScript numbers can hold exactly
});

test("only a clear yes is shown as covered", () => {
  assert.equal(explain({ outcome: "Covered", reason: "None", memberShare: "10.00", isPartlyUsed: false }).title, "Covered");
  assert.notEqual(explain({ outcome: "Covered", reason: "None", memberShare: null, isPartlyUsed: false }).title, "Covered");
  assert.equal(explain({ outcome: "NotCovered", reason: "WaitingPeriod", memberShare: null, isPartlyUsed: false }).title, "Not covered");
  assert.equal(explain({ outcome: "Unknown", reason: "ServiceNotListed", memberShare: null, isPartlyUsed: false }).title, "Cannot confirm");
});

test("every reason has an explanation, and a wrong detail is not named", () => {
  for (const reason of ["NotConfirmed", "NoContractOnDate", "NotEnrolledOnDate", "PlanNotEffective", "ServiceNotListed", "ServiceNotCovered", "WaitingPeriod"] as const) {
    assert.ok(explain({ outcome: "Unknown", reason, memberShare: null, isPartlyUsed: false }).detail.length > 20);
  }
  assert.match(explain({ outcome: "Unknown", reason: "NotConfirmed", memberShare: null, isPartlyUsed: false }).detail, /member number and date of birth/);
});

test("a partly used benefit is never shown as fully covered", () => {
  const answer = explain({ outcome: "Covered", reason: "None", memberShare: null, isPartlyUsed: true });
  assert.equal(answer.title, "Covered in part");
  assert.match(answer.detail, /may have to pay more/);
  assert.equal(explain({ outcome: "NotCovered", reason: "BenefitUsedUp", memberShare: null, isPartlyUsed: false }).title, "Not covered");
});
