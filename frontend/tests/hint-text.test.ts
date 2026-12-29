import assert from "node:assert/strict";
import { test } from "node:test";
import type { Hint, ReadingValue } from "../lib/api-client.ts";
import { hintDetail, hintText, needsAnswer, readValue } from "../lib/hint-text.ts";

const hint = (more: Partial<Hint>): Hint => ({ id: "1", kind: "SameBillTwice", strength: "Strong", detail: null, relatedClaimId: null, at: "", isUseful: null, note: null, ...more });
const value = (more: Partial<ReadingValue>): ReadingValue => ({ id: "1", name: "Total", status: "Found", value: "15000.00", code: null, quantity: null, page: 1, quote: "x", confidence: 1, agreement: "Same", claimed: null, correction: null, ...more });

test("only an unanswered strong hint holds up a decision", () => {
  assert.equal(needsAnswer([hint({})]), true);
  assert.equal(needsAnswer([hint({ isUseful: false }), hint({ strength: "Notice" })]), false);
});

test("nobody is accused: the word fraud never appears", () => {
  assert.doesNotMatch(JSON.stringify(hintText), /fraud|suspicious|cheat|fake/i);
});

test("reasons are shown in words, and unknown ones are left out", () => {
  assert.equal(hintDetail(hint({ kind: "UnusualPattern", detail: "priceRatio,<b>x</b>" })), "price compared with the plan");
  assert.equal(hintDetail(hint({ kind: "DocumentDiffers", detail: "Total,MemberNumber" })), "Total, Member number");
  assert.equal(hintDetail(hint({ kind: "DocumentNotReadable", detail: "TooManyPages" })), "More than 50 pages");
  assert.equal(hintDetail(hint({})), null);
});

test("a missing or unclear value says so instead of guessing", () => {
  assert.equal(readValue(value({})), "NGN 15,000.00");
  assert.equal(readValue(value({ status: "Unclear", value: null })), "Unclear, please look yourself");
  assert.equal(readValue(value({ status: "NotFound", value: null })), "Not found");
  assert.equal(readValue(value({ name: "Item", code: "CONSULT", quantity: 2 })), "2 x CONSULT, NGN 15,000.00");
});
