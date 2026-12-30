import assert from "node:assert/strict";
import { test } from "node:test";
import type { ClaimState } from "../lib/api-client.ts";
import { actionsFor, eyeNote, eyeText, stateText } from "../lib/claim-text.ts";

const states = Object.keys(stateText) as ClaimState[];

test("clinics never see reviewer buttons, and reviewers never see clinic buttons", () => {
  for (const state of states) {
    for (const mine of [true, false]) {
      assert.ok(actionsFor("ProviderClerk", state, mine).every((a) => ["edit", "submit", "cancel", "appeal", "accept"].includes(a)));
      assert.ok(actionsFor("ClaimsReviewer", state, mine).every((a) => ["take", "ask", "decide", "release", "confirm"].includes(a)));
    }
  }
});

test("only the reviewer who holds a claim may decide it", () => {
  assert.ok(actionsFor("ClaimsReviewer", "UnderReview", true).includes("decide"));
  assert.ok(!actionsFor("ClaimsReviewer", "UnderReview", false).includes("decide"));
  for (const state of states.filter((s) => s !== "UnderReview")) assert.ok(!actionsFor("ClaimsReviewer", state, true).includes("decide"));
});

test("a large decision is confirmed by somebody else, and an accepted one cannot be appealed", () => {
  assert.deepEqual(actionsFor("ClaimsReviewer", "AwaitingSecondApproval", false, false, false), ["confirm"]);
  assert.deepEqual(actionsFor("ClaimsReviewer", "AwaitingSecondApproval", true, false, true), []);
  assert.deepEqual(actionsFor("ProviderClerk", "PartiallyApproved", false, false), ["accept", "appeal"]);
  assert.deepEqual(actionsFor("ProviderClerk", "PartiallyApproved", false, true), []);
});

test("finished claims and other roles have no actions", () => {
  for (const role of ["ProviderClerk", "ClaimsReviewer", "InsurerAdmin"]) {
    assert.deepEqual(actionsFor(role, "Approved", true), []);
    assert.deepEqual(actionsFor(role, "Cancelled", true), []);
  }
  for (const role of ["Auditor", "SettlementOfficer", "PlatformOperator", ""]) {
    for (const state of states) assert.deepEqual(actionsFor(role, state, true), []);
  }
});

test("the eye is named in plain words first, and left out where it does not matter", () => {
  assert.deepEqual(Object.values(eyeText), ["Not stated", "Right eye (OD)", "Left eye (OS)", "Both eyes (OU)", "Not applicable"]);
  assert.equal(eyeNote("Left"), "Left eye (OS)");
  assert.equal(eyeNote("NotStated") + eyeNote("NotApplicable"), "");
});
