import assert from "node:assert/strict";
import { test } from "node:test";
import { answerText, requestProblem } from "../lib/access-text.ts";
import type { AccessRequest } from "../lib/api-client.ts";
import { detailText } from "../lib/portal-text.ts";

const request = (more: Partial<AccessRequest>): AccessRequest => ({
  id: "1", type: "Provider", organizationName: "ZC-Fictional", city: null, contactName: null, jobTitle: null, email: null, state: "Waiting",
  createdAt: "2026-12-29T10:00:00Z", decidedAt: null, verification: null, refusal: null, similarName: null, ...more,
});

test("answers are written in words, also when the details are gone", () => {
  assert.equal(answerText(request({ state: "Approved", verification: "MetInPerson" })), "Approved. Met in person");
  assert.equal(answerText(request({ state: "Refused", refusal: "Incomplete" })), "Refused. Incomplete or unclear");
  assert.equal(answerText(request({ state: "Expired" })), "Not answered within 30 days");
});

test("a request that was not stored never sounds like a success", () => {
  for (const status of [404, 429, 503]) assert.match(requestProblem[status], /Nothing was sent/);
});

test("activity details are words, and other details stay as they are", () => {
  assert.equal(detailText("CalledPublicNumber"), "Called a publicly listed number");
  assert.equal(detailText("250000.00 to 300000.00"), "250000.00 to 300000.00");
});
