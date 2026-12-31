import assert from "node:assert/strict";
import { test } from "node:test";
import type { Me, Role } from "../lib/api-client.ts";
import { homeFor, mustFinishSetup, pagesFor } from "../lib/navigation.ts";
import { actionText } from "../lib/portal-text.ts";

function person(role: Role | null, more: Partial<Me> = {}): Me {
  return {
    displayName: "Fictional", email: "x@people.example", twoStepsEnabled: true, mustSetUpTwoSteps: false, memberships: [], isMember: false, usedTwoSteps: true,
    organization: role && { id: "1", type: "Insurer", role }, ...more,
  };
}
const links = (me: Me) => pagesFor(me).map((p) => p.href);

test("each role gets its own menu", () => {
  assert.deepEqual(links(person("PlatformOperator")), ["/platform", "/audit", "/account"]);
  assert.deepEqual(links(person("ProviderClerk")), ["/home", "/work", "/coverage", "/visits", "/authorizations", "/claims", "/outside", "/account"]);
  assert.deepEqual(links(person("SettlementOfficer")), ["/home", "/payments", "/claims", "/account"]);
  for (const role of ["ProviderClerk", "ClaimsReviewer", "SettlementOfficer"] as const) assert.ok(!links(person(role)).includes("/audit") && !links(person(role)).includes("/questions"));
});

test("a member sees only their own cover, and only after two-step sign-in", () => {
  const member = person(null, { isMember: true });
  assert.deepEqual(links(member), ["/my", "/account"]);
  assert.equal(homeFor(member), "/my");
  const early = { ...member, usedTwoSteps: false };
  assert.ok(mustFinishSetup(early));
  assert.deepEqual(links(early), ["/account"]);
  assert.equal(homeFor(early), "/account");
});

test("staff who are also insured have both, and unfinished staff have neither", () => {
  assert.deepEqual(links(person("ClaimsReviewer", { isMember: true })), ["/home", "/authorizations", "/claims", "/coverage", "/my", "/account"]);
  assert.deepEqual(links(person("ClaimsReviewer", { mustSetUpTwoSteps: true, usedTwoSteps: false })), ["/account"]);
  assert.equal(homeFor(person(null)), "/account");
});

test("activity is written in plain words", () => {
  assert.equal(actionText("claim.submitted"), "Claim submitted");
  assert.equal(actionText("claim.appealed_by_member"), "Claim appealed by the member");
  assert.equal(actionText("settlement.some_new_step"), "Settlement some new step");
});
