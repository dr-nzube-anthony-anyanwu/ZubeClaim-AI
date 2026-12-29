import assert from "node:assert/strict";
import { test } from "node:test";
import type { Answer, ClaimSummaryText } from "../lib/api-client.ts";
import { answerText, originText } from "../lib/assistant-text.ts";

const answer = (more: Partial<Answer>): Answer => ({ understood: true, metric: "ClaimsRefused", period: "LastMonth", from: "2026-11-01", to: "2026-11-30", value: "4", understoodByModel: false, ...more });
const summary = (more: Partial<ClaimSummaryText>): ClaimSummaryText => ({ sentences: [], facts: [], model: null, provider: null, whyBuiltIn: "Off", costUsd: "0.00000", milliseconds: 5, at: "", isCurrent: true, ...more });

test("an answer always says what was counted and when", () => {
  assert.deepEqual(answerText(answer({})), { title: "Claims refused, last month (2026-11-01 to 2026-11-30)", value: "4" });
  assert.deepEqual(answerText(answer({ metric: "ClaimsOpen", period: "Today", from: null, to: null })), { title: "Claims waiting for a decision, right now", value: "4" });
  assert.equal(answerText(answer({ metric: "AmountPaid", value: "13500.00" })).value, "NGN 13,500.00");
  assert.equal(answerText(answer({ metric: "DaysToDecision", value: null })).value, "Nothing to measure");
});

test("the page says honestly who wrote the summary", () => {
  assert.match(originText(summary({})), /without a language model. Language models are switched off/);
  assert.match(originText(summary({ whyBuiltIn: "Limit" })), /limit .* used up/);
  assert.match(originText(summary({ whyBuiltIn: "WrongNumber" })), /did not pass our check/);
  assert.match(originText(summary({ whyBuiltIn: null, model: "test/m", provider: "Test", costUsd: "0.00040", milliseconds: 1500 })), /language model \(test\/m, Test\) in 1.5 seconds for \$0.00040/);
});
