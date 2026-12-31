import assert from "node:assert/strict";
import { test } from "node:test";
import type { ReadinessItem, ReadinessKind } from "../lib/api-client.ts";
import { estimateTitle, estimateWhy, lineNote, optionName, quotationState, readinessSummary, readinessText } from "../lib/quotation-text.ts";

test("an estimate never sounds like a promise or an approval", () => {
  assert.equal(estimateTitle, "Estimate, not a guarantee");
  const states = [quotationState({ isCurrent: true, chosenOption: null }), quotationState({ isCurrent: false, chosenOption: null }), quotationState({ isCurrent: false, chosenOption: 2 })];
  assert.deepEqual(states.map((s) => s.text), ["Good for now", "Ended", "Choice written down"]);
  for (const s of states) assert.notEqual(s.tone, "good");
  assert.doesNotMatch([estimateWhy, ...states.map((s) => s.text)].join(" "), /approved|covered|will pay/i);
  assert.doesNotMatch(optionName(1) + optionName(2), /cheap|best|recommend/i); // nobody is pushed
});

test("each service says why the insurer does not pay all of it", () => {
  const line = { finding: "None" as const, allowed: "15000.00", amount: "18000.00" };
  assert.equal(lineNote(line), "The plan counts NGN 15,000.00 of it");
  assert.equal(lineNote({ ...line, amount: "15000.00" }), "");
  assert.equal(lineNote({ ...line, finding: "AuthorizationMissing" }), "The insurer must agree first");
  assert.equal(lineNote({ ...line, finding: "BenefitUsedUp" }), "Benefit used up");
});

test("the check of a claim advises, and only says that something must be done if it stops the claim", () => {
  const item = (kind: ReadinessKind, stops = false): ReadinessItem => ({ kind, stops, codes: ["OCT", "FRAME"], until: "2026-12-31" });
  assert.deepEqual(readinessSummary([]), { title: "We found no gaps", tone: "yes" });
  assert.equal(readinessSummary([item("MoreThanLeft")]).tone, "unsure");
  assert.equal(readinessSummary([item("MoreThanLeft"), item("EyeMissing", true)]).tone, "no");
  assert.match(readinessText(item("ApprovalMissing")), /^OCT, FRAME: the plan wants an authorization/);
  assert.match(readinessText(item("ApprovalEndsSoon")), /by 2026-12-31/);
  for (const kind of ["NoServices", "NotPaid", "CheckTooOld", "DiffersFromVisit"] as const) assert.doesNotMatch(readinessText(item(kind)), /will be (paid|approved|refused)/);
});
