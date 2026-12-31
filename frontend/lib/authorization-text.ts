import type { AnswerClock, AuthorizationState, AuthorizationSummary, MyAuthorization, TreatedReason } from "./api-client";
import type { Tone } from "./status-tone.ts";

export const authorizationText: Record<AuthorizationState, string> = {
  Requested: "Waiting for a reviewer",
  UnderReview: "Being reviewed",
  NeedsInformation: "The insurer has a question",
  AwaitingSecondApproval: "Large amount, waiting for a second reviewer",
  Approved: "Approved",
  PartiallyApproved: "Partly approved",
  Refused: "Not approved",
  Cancelled: "Cancelled",
  Withdrawn: "Approval taken back by the insurer",
};

export const authorizationTone: Record<AuthorizationState, Tone> = {
  Requested: "info", UnderReview: "info", NeedsInformation: "warning", AwaitingSecondApproval: "warning", Approved: "good", PartiallyApproved: "warning", Refused: "danger", Cancelled: "neutral", Withdrawn: "danger",
};

export const treatedText: Record<TreatedReason, string> = { Urgent: "Urgent care", NoAnswer: "No answer in time" };

/** Still the insurer's turn to answer, for the clinic and for the insurer. */
export const isWaiting = (state: AuthorizationState): boolean => state === "Requested" || state === "UnderReview" || state === "AwaitingSecondApproval";

/** The insurer's own time, never "the law". Older requests have no clock, and a cancelled request needs none. */
export function clockText(a: { state: AuthorizationState; clock: AnswerClock | null }): { text: string; tone: Tone } | null {
  if (!a.clock) return null;
  if (a.clock.isAnswered) return a.clock.isOver ? { text: "Answered late", tone: "warning" } : { text: "Answered in time", tone: "good" };
  if (!isWaiting(a.state) && a.state !== "NeedsInformation") return null;
  if (a.clock.isOver) return { text: "No answer in time", tone: "danger" };
  if (a.clock.dueAt) return { text: `Answer due by ${new Date(a.clock.dueAt).toLocaleString([], { dateStyle: "short", timeStyle: "short" })}`, tone: "info" };
  return { text: `Paused, ${a.clock.remainingMinutes ?? 0} min left`, tone: "neutral" };
}

const approved = (state: AuthorizationState) => state === "Approved" || state === "PartiallyApproved";

/** One short sentence about what an approval is still good for. */
export function goodFor(a: Pick<AuthorizationSummary, "state" | "validUntil" | "claimBy" | "isUsed" | "isExpired">): string {
  if (!approved(a.state)) return "";
  if (a.isUsed) return "Used by a claim";
  if (a.isExpired) return "No longer set aside";
  return `Treat by ${a.validUntil}, send the claim by ${a.claimBy}`;
}

/** The same in words for the insured person. It never sounds like a promise to pay. */
export function myUseText(a: Pick<MyAuthorization, "state" | "validUntil" | "isUsed" | "clinic" | "isOver">): string {
  if (a.state === "NeedsInformation") return "Your insurer asked the clinic a question.";
  if (isWaiting(a.state)) return a.isOver ? "Your insurer has not answered in time. Urgent care does not have to wait for this." : "Your insurer has not answered yet. Urgent care does not have to wait for this.";
  if (a.state === "Refused" || a.state === "Withdrawn") return `Talk to ${a.clinic} about what you can do now.`;
  if (!approved(a.state)) return "";
  return a.isUsed ? "The clinic has sent its claim." : `For treatment until ${a.validUntil}. The claim is still checked afterwards.`;
}

export type AuthorizationAction = "answer" | "cancel" | "take" | "ask" | "decide" | "confirm" | "release";

/** Which buttons to show. The API and the database decide what is really allowed. */
export function authorizationActions(role: string, state: AuthorizationState, isMine: boolean, isUsed: boolean, decidedByMe = false): AuthorizationAction[] {
  if (role === "ProviderAdmin" || role === "ProviderClerk") {
    if (state === "Refused" || state === "Cancelled" || state === "Withdrawn" || isUsed) return [];
    return state === "NeedsInformation" ? ["answer", "cancel"] : ["cancel"];
  }
  if (role === "ClaimsReviewer") {
    if (state === "Requested") return ["take"];
    if (state === "UnderReview") return isMine ? ["decide", "ask", "release"] : ["take"];
    if (state === "AwaitingSecondApproval") return decidedByMe ? [] : ["confirm"];
  }
  return role === "InsurerAdmin" && state === "UnderReview" ? ["release"] : [];
}
