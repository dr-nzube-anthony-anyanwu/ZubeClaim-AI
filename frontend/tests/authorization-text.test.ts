import assert from "node:assert/strict";
import { test } from "node:test";
import type { AuthorizationState } from "../lib/api-client.ts";
import { authorizationActions, authorizationText, authorizationTone, goodFor, myUseText } from "../lib/authorization-text.ts";

const states = Object.keys(authorizationText) as AuthorizationState[];

test("only an approval has a green or partly green label", () => {
  assert.deepEqual(states.filter((s) => authorizationTone[s] === "good"), ["Approved"]);
  assert.deepEqual(new Set(Object.values(authorizationText)).size, states.length);
});

test("an approval says until when, and stops saying it once it is used or over", () => {
  const a = { state: "Approved" as const, validUntil: "2026-07-01", claimBy: "2026-07-15", isUsed: false, isExpired: false };
  assert.equal(goodFor(a), "Treat by 2026-07-01, send the claim by 2026-07-15");
  assert.equal(goodFor({ ...a, isUsed: true }), "Used by a claim");
  assert.equal(goodFor({ ...a, isExpired: true }), "No longer set aside");
  for (const state of ["Requested", "Refused", "Cancelled", "UnderReview"] as const) assert.equal(goodFor({ ...a, state }), "");
});

test("the insured person never reads a promise to pay, and urgent care does not wait", () => {
  const mine = { validUntil: "2026-07-01", isUsed: false, clinic: "Fictional Eye Clinic" };
  assert.match(myUseText({ ...mine, state: "Approved" }), /still checked/);
  assert.match(myUseText({ ...mine, state: "Requested" }), /Urgent care does not have to wait/);
  assert.match(myUseText({ ...mine, state: "Refused" }), /Fictional Eye Clinic/);
  assert.equal(myUseText({ ...mine, state: "Cancelled" }), "");
});

test("each person sees only the buttons that belong to them", () => {
  assert.deepEqual(authorizationActions("ProviderClerk", "NeedsInformation", false, false), ["answer", "cancel"]);
  assert.deepEqual(authorizationActions("ProviderAdmin", "Approved", false, true), []); // a claim uses it
  assert.deepEqual(authorizationActions("ClaimsReviewer", "UnderReview", true, false), ["decide", "ask", "release"]);
  assert.deepEqual(authorizationActions("ClaimsReviewer", "AwaitingSecondApproval", false, false, true), []);
  assert.deepEqual(authorizationActions("InsurerAdmin", "UnderReview", false, false), ["release"]);
  for (const state of states) {
    assert.deepEqual(authorizationActions("Auditor", state, false, false), []);
    assert.ok(!authorizationActions("InsurerAdmin", state, true, false).includes("decide"));
    assert.ok(authorizationActions("ProviderClerk", state, true, false).every((a) => a === "answer" || a === "cancel"));
  }
});
