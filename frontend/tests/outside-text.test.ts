import assert from "node:assert/strict";
import { test } from "node:test";
import type { OutsideSummary } from "../lib/api-client.ts";
import { answerText, checkText, outsideEvent, outsideNext, outsideSays, ownRecord, ownRecordNote, refusalText, wayText } from "../lib/outside-text.ts";
import { kindText } from "../lib/work-list.ts";

const record: OutsideSummary = {
  id: "1", insurer: "ZC-Fictional Paper Health", patientNumber: "F-1024", initials: "AO", serviceDate: "2026-12-31", answer: "Yes", way: "Telephone", amount: "40000.00", validUntil: "2027-01-30",
  state: "Recorded", checkedHow: null, isOver: false, hasDocument: false, iCanCheck: false, recordedAt: "2026-12-31T10:00:00Z",
};

test("an outside answer always says how far it was checked", () => {
  assert.equal(outsideSays(record).text, "Not checked: by telephone, no document");
  assert.equal(outsideSays({ ...record, way: "Letter" }).text, "Not checked: no document");
  assert.equal(outsideSays({ ...record, hasDocument: true }).text, "Not checked");
  assert.equal(outsideSays({ ...record, state: "Checked", checkedHow: "CalledBack" }).text, "Checked: called the insurer back");
  assert.equal(outsideSays({ ...record, state: "Checked", checkedHow: "LookedInPortal", isOver: true }).text, "Checked: looked in the insurer's portal. The last day has passed");
  assert.equal(outsideSays({ ...record, state: "Doubted" }).tone, "danger");
  assert.equal(outsideSays({ ...record, state: "Ended", isOver: true }).text, "Ended");
});

test("no text about an outside answer sounds like an approval of ZubeClaim, and none is green", () => {
  const states = (["Recorded", "Doubted", "Ended"] as const).map((state) => ({ ...record, state })).concat((["ComparedDocument", "LookedInPortal", "CalledBack"] as const).map((checkedHow) => ({ ...record, state: "Checked" as never, checkedHow: checkedHow as never })));
  const all = [ownRecord, ownRecordNote, ...Object.values(answerText), ...Object.values(wayText), ...Object.values(checkText), ...Object.values(refusalText), kindText.Outside,
    ...states.flatMap((s) => [outsideSays(s).text, outsideNext(s), outsideNext({ ...s, iCanCheck: true })])].join(" ");
  assert.doesNotMatch(all, /approv|authori[sz]|covered|guarante/i);
  assert.ok(states.every((s) => outsideSays(s).tone !== "good"));
});

test("history names the colleague and the way", () => {
  assert.equal(outsideEvent({ state: "Checked", how: "CalledBack", spokeTo: "Second Agent", who: "Fictional Clerk" }), "Checked, called the insurer back and spoke to Second Agent, by Fictional Clerk");
  assert.equal(outsideEvent({ state: "Recorded", how: null, spokeTo: null, who: "Fictional Clerk" }), "Written down, by Fictional Clerk");
});
