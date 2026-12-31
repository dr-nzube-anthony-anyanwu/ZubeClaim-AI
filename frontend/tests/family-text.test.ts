import assert from "node:assert/strict";
import { test } from "node:test";
import { eventBy, linkText, recordsOf, stepBy } from "../lib/family-text.ts";
import { actionText } from "../lib/portal-text.ts";

test("a child's address never leaves its own part of the website", () => {
  assert.equal(recordsOf(null), "/my");
  assert.equal(recordsOf("abc"), "/my/children/abc");
  assert.equal(recordsOf("../claims"), "/my/children/..%2Fclaims");
});

test("everybody learns whether the patient or a parent acted, without a name", () => {
  const step = { byMe: false, byMember: true, byGuardian: true };
  assert.equal(stepBy({ ...step, byMe: true }), " (by you)");
  assert.equal(stepBy(step), " (by a parent or guardian)");
  assert.equal(stepBy({ ...step, byGuardian: false }), " (by the patient)");
  assert.equal(stepBy({ byMe: false, byMember: false, byGuardian: false }), "");
  assert.equal(eventBy({ byUs: false, byMember: true, byGuardian: true }), " (by a parent or guardian)");
  assert.equal(eventBy({ byUs: false, byMember: true, byGuardian: false }), " (by the member)");
  assert.equal(eventBy({ byUs: true, byMember: false, byGuardian: false }), " (by us)");
  assert.equal(actionText("claim.appealed_by_guardian"), "Claim appealed by a parent or guardian");
});

test("a link says until when it works, or why it stopped", () => {
  assert.equal(linkText({ isActive: true, endedAt: null, lastDay: "2030-05-01" }), "Until 2030-05-01, the day before the child turns 18");
  assert.equal(linkText({ isActive: false, endedAt: "2026-12-31T10:00:00Z", lastDay: "2030-05-01" }), "Ended");
  assert.equal(linkText({ isActive: false, endedAt: null, lastDay: "2025-05-01" }), "The child is 18, so it stopped by itself");
});
