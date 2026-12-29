import type { Answer, ClaimSummaryText, Metric, Period } from "./api-client.ts";
import { naira } from "./coverage-text.ts";

export const metricText: Record<Metric, string> = {
  ClaimsReceived: "Claims received", ClaimsApproved: "Claims approved, fully or partly", ClaimsRefused: "Claims refused", ClaimsOpen: "Claims waiting for a decision",
  AppealsReceived: "Appeals received", AmountClaimed: "Amount claimed", AmountPaid: "Amount paid, after reversals (simulated)", DaysToDecision: "Average days from sending to the first decision",
  PaymentsWithoutAnswer: "Payments without an answer",
};

export const periodText: Record<Period, string> = {
  Today: "today", ThisMonth: "this month", LastMonth: "last month", Last30Days: "last 30 days", Last90Days: "last 90 days", ThisYear: "this year", AllTime: "all time",
};

/** Always names what was counted and when, so a misunderstood question is easy to notice. */
export function answerText(answer: Answer): { title: string; value: string } {
  const now = answer.metric === "ClaimsOpen" || answer.metric === "PaymentsWithoutAnswer";
  const period = now ? "right now" : periodText[answer.period!];
  const days = answer.from && answer.to && answer.from !== answer.to ? ` (${answer.from} to ${answer.to})` : "";
  const value = answer.value === null ? "Nothing to measure" : answer.metric === "AmountClaimed" || answer.metric === "AmountPaid" ? naira(answer.value)
    : answer.metric === "DaysToDecision" ? `${answer.value} days` : answer.value;
  return { title: `${metricText[answer.metric!]}, ${period}${days}`, value };
}

/** Says honestly who wrote the summary. */
export function originText(summary: ClaimSummaryText): string {
  if (summary.model) return `Written by a language model (${summary.model}, ${summary.provider}) in ${(summary.milliseconds / 1000).toFixed(1)} seconds for $${summary.costUsd}. Every sentence was checked against its sources.`;
  const why: Record<string, string> = {
    Off: "Language models are switched off.", Limit: "Today's limit for language models is used up.", Failed: "The language model did not answer in time.",
  };
  return `Built from our own rules, without a language model. ${why[summary.whyBuiltIn ?? ""] ?? "The language model's text did not pass our check, so it is not shown."}`;
}
