import assert from "node:assert/strict";
import { test } from "node:test";
import { answerLine, claimCount, differenceLine, differenceTitle, hoursText, notMatched, ownNote, partText } from "../lib/money-text.ts";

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
