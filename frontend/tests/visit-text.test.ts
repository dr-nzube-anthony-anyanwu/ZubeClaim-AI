import assert from "node:assert/strict";
import { test } from "node:test";
import type { Visit, VisitLine, VisitRequest, VisitService } from "../lib/api-client.ts";
import { frontDeskNext, nextStep, stillToAsk, visitSays } from "../lib/visit-text.ts";

const line = (id: string, serviceCode: string): VisitLine => ({ id, serviceCode, description: serviceCode, quantity: 1, unitPrice: "1.00", amount: "1.00", eye: "NotStated" });
const service = (code: string, needsAuthorization: boolean): VisitService => ({ code, description: code, category: "Lenses", isCovered: true, needsAuthorization, asksEye: false });
const request = (state: VisitRequest["state"], lineIds: string[]): VisitRequest => ({ id: "r", state, code: null, validUntil: null, services: [], lineIds, isOver: false, isTreated: false });
const visit = { state: "Open", isUsable: true, lines: [line("1", "LENS"), line("2", "CONSULT"), line("3", "LASER")], requests: [], claim: null } satisfies Partial<Visit>;
const services = [service("LENS", true), service("LASER", true), service("CONSULT", false)];

test("only services that need an answer and were not asked for are offered", () => {
  assert.deepEqual(stillToAsk(visit, services).map((l) => l.id), ["1", "3"]);
  assert.deepEqual(stillToAsk({ ...visit, requests: [request("Requested", ["1"])] }, services).map((l) => l.id), ["3"]);
});

test("the page says what comes next, and never lets urgent care wait", () => {
  assert.equal(nextStep({ ...visit, lines: [] }, 0), "Add the services of this visit.");
  assert.match(nextStep(visit, 2), /Ask the insurer.*Urgent care never waits/);
  assert.match(nextStep({ ...visit, requests: [request("NeedsInformation", ["1"])] }, 1), /has a question/);
  assert.match(nextStep({ ...visit, requests: [request("UnderReview", ["1"])] }, 0), /Waiting.*Urgent care never waits/);
  const late = { ...request("UnderReview", ["1"]), isOver: true };
  assert.match(nextStep({ ...visit, requests: [late] }, 0), /not answered in time.*not an approval/);
  assert.match(nextStep({ ...visit, requests: [{ ...late, isTreated: true }] }, 0), /^Waiting/); // already noted
  assert.equal(nextStep({ ...visit, requests: [{ ...late, state: "Approved" }] }, 0), "Prepare the claim."); // answered, only late
  assert.match(frontDeskNext({ ...visit, requests: [late] }), /not answered in time.*Urgent care never waits/);
  assert.equal(nextStep({ ...visit, requests: [request("Approved", ["1"])] }, 0), "Prepare the claim.");
  assert.match(nextStep({ ...visit, claim: { id: "c", state: "Draft" } }, 0), /send it/);
  assert.match(nextStep({ ...visit, claim: { id: "c", state: "Draft" }, requests: [request("Requested", ["1"])] }, 0), /Send the claim afterwards/); // not before the answer
  assert.match(nextStep({ ...visit, isUsable: false }, 0), /without a visit/);
  assert.match(nextStep({ ...visit, state: "Sent", isUsable: false }, 0), /no longer change/);
});

test("an open visit whose time is over does not look open", () => {
  assert.equal(visitSays({ state: "Open", isUsable: true }).text, "Open");
  assert.equal(visitSays({ state: "Open", isUsable: false }).text, "Time is over");
  assert.equal(visitSays({ state: "Sent", isUsable: false }).tone, "good");
});
