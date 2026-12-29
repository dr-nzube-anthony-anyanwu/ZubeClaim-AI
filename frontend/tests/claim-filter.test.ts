import assert from "node:assert/strict";
import { test } from "node:test";
import type { ClaimState, ClaimSummary } from "../lib/api-client.ts";
import { findClaims } from "../lib/claim-filter.ts";
import { stateText } from "../lib/claim-text.ts";
import { claimTone } from "../lib/status-tone.ts";

const claim = (id: string, memberNumber: string, state: ClaimState, total: string, day: number): ClaimSummary =>
  ({ id, partner: "ZC-Fictional Eye Clinic", memberNumber, serviceDate: "2026-12-01", state, total, isMine: false, createdAt: `2026-12-0${day}T10:00:00Z` });
const claims = [claim("a", "SYN-1", "Submitted", "9000.00", 1), claim("b", "SYN-2", "Settled", "15000.00", 3), claim("c", "SYN-12", "Submitted", "100.00", 2)];
const ids = (...options: [string, string, "newest" | "oldest" | "highest"]) => findClaims(claims, ...options).map((c) => c.id).join("");

test("claims are found by number, partner and status", () => {
  assert.equal(ids("", "", "newest"), "bca");
  assert.equal(ids(" syn-1 ", "", "newest"), "ca");
  assert.equal(ids("eye clinic", "Submitted", "oldest"), "ac");
  assert.equal(ids("someone else", "", "newest"), "");
});

test("amounts are ordered as numbers, and the list itself stays as it was", () => {
  assert.equal(ids("", "", "highest"), "bac");
  assert.deepEqual(claims.map((c) => c.id), ["a", "b", "c"]);
});

test("every status has words as well as a colour", () => {
  assert.deepEqual(Object.keys(claimTone).sort(), Object.keys(stateText).sort());
});
