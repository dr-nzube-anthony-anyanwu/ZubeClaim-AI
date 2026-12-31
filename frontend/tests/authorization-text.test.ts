import assert from "node:assert/strict";
import { test } from "node:test";
import type { AuthorizationState } from "../lib/api-client.ts";
import { authorizationActions, authorizationText, authorizationTone, clockText, goodFor, myUseText, treatedText } from "../lib/authorization-text.ts";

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
  const mine = { validUntil: "2026-07-01", isUsed: false, isOver: false, clinic: "Fictional Eye Clinic" };
  assert.match(myUseText({ ...mine, state: "Approved" }), /still checked/);
  assert.match(myUseText({ ...mine, state: "Requested" }), /Urgent care does not have to wait/);
  assert.match(myUseText({ ...mine, state: "Refused" }), /Fictional Eye Clinic/);
  assert.equal(myUseText({ ...mine, state: "Cancelled" }), "");
  assert.match(myUseText({ ...mine, state: "UnderReview", isOver: true }), /not answered in time\. Urgent care does not have to wait/);
  assert.doesNotMatch(myUseText({ ...mine, state: "Approved", isOver: true }), /in time/); // answered now
  assert.match(myUseText({ ...mine, state: "Withdrawn" }), /Talk to Fictional Eye Clinic/);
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

test("the clock says what is true, never calls it the law, and silence is never good news", () => {
  const clock = { hours: 1, dueAt: "2026-12-31T14:30:00Z", remainingMinutes: null, isOver: false, pauses: 0, isAnswered: false };
  assert.match(clockText({ state: "Requested", clock })!.text, /^Answer due by .*30/);
  assert.deepEqual(clockText({ state: "NeedsInformation", clock: { ...clock, dueAt: null, remainingMinutes: 20 } }), { text: "Paused, 20 min left", tone: "neutral" });
  assert.deepEqual(clockText({ state: "NeedsInformation", clock: { ...clock, dueAt: null, remainingMinutes: 0 } })!.text, "Paused, 0 min left");
  assert.deepEqual(clockText({ state: "UnderReview", clock: { ...clock, isOver: true } }), { text: "No answer in time", tone: "danger" });
  assert.equal(clockText({ state: "Refused", clock: { ...clock, isAnswered: true } })!.text, "Answered in time");
  assert.equal(clockText({ state: "Approved", clock: { ...clock, isAnswered: true, isOver: true } })!.text, "Answered late");
  assert.equal(clockText({ state: "Cancelled", clock: { ...clock, isOver: true } }), null);
  assert.equal(clockText({ state: "Requested", clock: null }), null); // asked before there were clocks
  for (const text of Object.values(treatedText)) assert.doesNotMatch(text, /approv/i);
});
