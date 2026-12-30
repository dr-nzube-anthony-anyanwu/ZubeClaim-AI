import type { ClaimState, DecisionReason, Eligibility, EyeSide } from "./api-client";

export const stateText: Record<ClaimState, string> = {
  Draft: "Draft",
  Submitted: "Submitted, waiting for a reviewer",
  UnderReview: "Being reviewed",
  NeedsInformation: "The insurer has a question",
  Resubmitted: "Answered, waiting for a reviewer",
  Approved: "Approved",
  PartiallyApproved: "Partly approved",
  Denied: "Not approved",
  AppealPending: "Appealed, waiting for another reviewer",
  Cancelled: "Cancelled",
  AwaitingSecondApproval: "Large amount, waiting for a second reviewer",
  SettlementPending: "Payment on its way",
  SettlementFailed: "Payment did not succeed yet",
  Settled: "Paid (simulated)",
  Reversed: "Payment reversed (simulated)",
};

export const reasonText: Record<DecisionReason, string> = {
  MeetsPlan: "Meets the plan",
  PriceAbovePlan: "Price is above the plan's price",
  ServiceNotCovered: "Service is not covered",
  NotEnrolled: "Person was not enrolled",
  MissingEvidence: "Evidence is missing",
  PossibleDuplicate: "Possible duplicate",
  LimitReached: "Yearly limit reached",
  Other: "Other",
};

export const findingText: Record<Eligibility["reason"], string> = {
  None: "Covered",
  NotConfirmed: "Person not confirmed",
  NoContractOnDate: "No contract on that date",
  NotEnrolledOnDate: "Not enrolled on that date",
  PlanNotEffective: "Plan not in force",
  ServiceNotListed: "Not listed in the plan",
  ServiceNotCovered: "Not covered",
  WaitingPeriod: "Waiting period",
  BenefitUsedUp: "Benefit used up",
  YearlyLimitUsedUp: "Yearly limit used up",
  AuthorizationMissing: "Authorization missing",
  ExtraWithoutLens: "Only together with a paid lens",
};

/** Plain words first, then the letters many clinics use. A label only: it never changes how much is paid. */
export const eyeText: Record<EyeSide, string> = {
  NotStated: "Not stated", Right: "Right eye (OD)", Left: "Left eye (OS)", Both: "Both eyes (OU)", NotApplicable: "Not applicable",
};

/** Nothing for services where the eye does not matter. */
export const eyeNote = (eye: EyeSide): string => (eye === "NotStated" || eye === "NotApplicable" ? "" : eyeText[eye]);

export type ClaimAction = "edit" | "submit" | "cancel" | "appeal" | "take" | "ask" | "decide" | "release" | "accept" | "confirm";

/** Which buttons to show. This is only a convenience: the API and the database decide what is really allowed. */
export function actionsFor(role: string, state: ClaimState, isMine: boolean, isAccepted = false, decidedByMe = false): ClaimAction[] {
  if (role === "ProviderAdmin" || role === "ProviderClerk") {
    if (state === "Draft") return ["edit", "submit", "cancel"];
    if (state === "NeedsInformation") return ["edit", "submit"];
    if (state === "PartiallyApproved") return isAccepted ? [] : ["accept", "appeal"];
    return state === "Denied" ? ["appeal"] : [];
  }
  if (role === "ClaimsReviewer") {
    if (state === "Submitted" || state === "Resubmitted" || state === "AppealPending") return ["take"];
    if (state === "AwaitingSecondApproval") return decidedByMe ? [] : ["confirm"];
    if (state === "UnderReview") return isMine ? ["ask", "decide", "release"] : ["take"];
  }
  return role === "InsurerAdmin" && state === "UnderReview" ? ["release"] : [];
}

/** The same steps in words for the insured person. */
export const memberStateText: Record<ClaimState, string> = {
  ...stateText,
  Submitted: "Sent to your insurer",
  NeedsInformation: "Your insurer asked the clinic a question",
  Resubmitted: "The clinic answered",
  AwaitingSecondApproval: stateText.UnderReview, // never sent to members; the same words in case it ever were
  SettlementPending: "Payment to the clinic on its way",
  SettlementFailed: "Payment to the clinic on its way",
  Settled: "Clinic paid (simulated)",
};
