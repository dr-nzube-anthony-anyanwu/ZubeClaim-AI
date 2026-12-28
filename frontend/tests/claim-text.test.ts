import assert from "node:assert/strict";
import { test } from "node:test";
import type { ClaimState } from "../lib/api-client.ts";
import { actionsFor, stateText } from "../lib/claim-text.ts";

const states = Object.keys(stateText) as ClaimState[];

test("clinics never see reviewer buttons, and reviewers never see clinic buttons", () => {
  for (const state of states) {
    for (const mine of [true, false]) {
      assert.ok(actionsFor("ProviderClerk", state, mine).every((a) => ["edit", "submit", "cancel", "appeal"].includes(a)));
      assert.ok(actionsFor("ClaimsReviewer", state, mine).every((a) => ["take", "ask", "decide", "release"].includes(a)));
    }
  }
});

test("only the reviewer who holds a claim may decide it", () => {
  assert.ok(actionsFor("ClaimsReviewer", "UnderReview", true).includes("decide"));
  assert.ok(!actionsFor("ClaimsReviewer", "UnderReview", false).includes("decide"));
  for (const state of states.filter((s) => s !== "UnderReview")) assert.ok(!actionsFor("ClaimsReviewer", state, true).includes("decide"));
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
