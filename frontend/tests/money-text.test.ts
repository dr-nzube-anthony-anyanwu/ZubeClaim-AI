import assert from "node:assert/strict";
import { test } from "node:test";
import { answerLine, claimCount, differenceLine, differenceTitle, expectedLine, hoursText, notMatched, outsideAnswerLine, outsideNote, ownNote, partText } from "../lib/money-text.ts";

test("money that arrived never sounds like a payment by the insurer", () => {
  assert.match(ownNote, /own notes/);
  assert.match(ownNote, /pay nobody/);
  assert.doesNotMatch(Object.values(differenceTitle).join(" "), /\bpaid\b/i);
  assert.match(differenceLine({ kind: "NothingArrived", amount: "13500.00", since: "2027-01-05" }, "13500.00", "0.00"), /^The insurer says it paid NGN 13,500\.00 on 2027-01-05/);
  assert.equal(new Set(Object.values(partText).map((p) => p.title)).size, 3);
});

test("a difference names both amounts, what is missing and since when", () => {
  assert.equal(differenceLine({ kind: "TooLittle", amount: "500.00", since: "2027-01-05" }, "13500.00", "13000.00"), "NGN 13,000.00 arrived for NGN 13,500.00: NGN 500.00 missing since 2027-01-05.");
  assert.match(differenceLine({ kind: "TooMuch", amount: "20.00", since: "2027-01-05" }, "0.00", "20.00"), /too much since/);
});

test("answer times always say how many answers stand behind them", () => {
  assert.equal(answerLine({ insurer: "x", answers: 2, medianHours: 8, longestHours: 72, waiting: 1 }), "2 answers: usually 8 hours, longest 3 days, 1 still waiting.");
  assert.equal(answerLine({ insurer: "x", answers: 0, medianHours: null, longestHours: null, waiting: 4 }), "No answer yet, 4 still waiting.");
  assert.deepEqual([claimCount(1), claimCount(0)], ["1 claim", "0 claims"]);
  assert.deepEqual([0.2, 1, 47.4, 48].map(hoursText), ["under 1 hour", "1 hour", "47 hours", "2 days"]);
});

test("what is left is exact to the kobo", () => {
  assert.equal(notMatched("0.30", ["0.10", "0.20"]), "0.00"); // 0.1 + 0.2 is not 0.3 in ordinary computer numbers
  assert.equal(notMatched("9999999999999.99", ["0.01", ""]), "9999999999999.98");
  assert.equal(notMatched("10", ["10.05"]), "-0.05");
  assert.equal(notMatched("", []), null);
  assert.equal(notMatched("10", ["1,5"]), null);
});

test("an outside bill expects the smaller amount and says why", () => {
  assert.equal(expectedLine("40000.00", "40000.00", "40000.00"), "Billed NGN 40,000.00");
  assert.equal(expectedLine("50000.00", "36000.00", "36000.00"), "Billed NGN 50,000.00. The insurer named NGN 36,000.00, so NGN 36,000.00 is expected");
  assert.equal(expectedLine("30000.00", "36000.00", "30000.00"), "Billed NGN 30,000.00");
  assert.match(outsideNote, /Nothing is sent to them/);
  assert.match(outsideNote, /cannot know what they paid/);
});

test("outside answer times say which answers are not counted", () => {
  assert.equal(outsideAnswerLine({ insurer: "x", answers: 3, medianHours: 10, longestHours: 72, withoutDay: 1 }), "3 answers: usually 10 hours, longest 3 days. 1 answer without the day you asked, not counted.");
  assert.equal(outsideAnswerLine({ insurer: "x", answers: 1, medianHours: 1, longestHours: 1, withoutDay: 0 }), "1 answer: usually 1 hour, longest 1 hour.");
  assert.equal(outsideAnswerLine({ insurer: "x", answers: 0, medianHours: null, longestHours: null, withoutDay: 2 }), "No times yet. 2 answers without the day you asked, not counted.");
});
