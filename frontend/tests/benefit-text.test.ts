import assert from "node:assert/strict";
import { test } from "node:test";
import { benefitRule, leftText, myLeft, overviewLeft, overviewSays, shareText } from "../lib/benefit-text.ts";

test("rules of a benefit are one readable line", () => {
  assert.equal(benefitRule({ amountLimit: "50000.00", times: 1, everyMonths: 24 }), "Insurer pays up to NGN 50,000.00 in this plan period, 1 piece in 24 months");
  assert.equal(benefitRule({ amountLimit: null, times: 2, everyMonths: 12 }), "2 pieces in 12 months");
  assert.equal(benefitRule({ amountLimit: null, times: null, everyMonths: null }), "No limit of its own");
});

test("what is left is said exactly, also when it is nothing", () => {
  assert.equal(leftText({ name: "Frames", unitsLeft: 0, amountLeft: "0.00" }), "Frames: 0 pieces and NGN 0.00 of the insurer's part left before this claim");
  assert.equal(leftText({ name: "Tests", unitsLeft: null, amountLeft: null }), "Tests: no limit of its own");
});

test("a fixed share is not mistaken for a percentage", () => {
  assert.equal(shareText(0, "2000.00"), "NGN 2,000.00 fixed");
  assert.equal(shareText(12.5, null), "12.5%");
});

test("the overview is green only for a clear yes", () => {
  assert.deepEqual(overviewSays({ outcome: "Covered", reason: "None", isPartlyUsed: false }), { text: "Covered", tone: "good", detail: "" });
  assert.equal(overviewSays({ outcome: "Covered", reason: "None", isPartlyUsed: true }).tone, "warning");
  assert.equal(overviewSays({ outcome: "NotCovered", reason: "YearlyLimitUsedUp", isPartlyUsed: false }).text, "Yearly limit used up");
  assert.equal(overviewLeft({ outcome: "Covered", benefit: null }), "Yearly limit only");
  assert.equal(overviewLeft({ outcome: "NotCovered", benefit: { name: "Frames", unitsLeft: 0, amountLeft: "5000.00" } }), "Frames: 0 pieces and NGN 5,000.00");
});

test("the insured person reads what is left in words", () => {
  const benefit = { name: "Frames", amountLimit: "50000.00", amountLeft: "5000.00", times: 1, everyMonths: 24, unitsLeft: 0, freeAgainOn: "2028-03-10", exclusions: null };
  assert.equal(myLeft(benefit), "Used up");
  assert.equal(myLeft({ ...benefit, unitsLeft: 1, freeAgainOn: null }), "1 piece and NGN 5,000.00 from your insurer left");
  assert.equal(myLeft({ ...benefit, unitsLeft: null, amountLeft: null, freeAgainOn: null }), "No limit of its own");
});
