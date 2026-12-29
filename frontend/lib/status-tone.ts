import type { ClaimState, SettlementState } from "./api-client";

/** Colour only supports the words beside it; it never carries the meaning alone. */
export type Tone = "neutral" | "info" | "good" | "warning" | "danger";

export const claimTone: Record<ClaimState, Tone> = {
  Draft: "neutral", Submitted: "info", UnderReview: "info", NeedsInformation: "warning", Resubmitted: "info",
  Approved: "good", PartiallyApproved: "warning", Denied: "danger", AppealPending: "info", Cancelled: "neutral",
  AwaitingSecondApproval: "warning", SettlementPending: "info", SettlementFailed: "danger", Settled: "good", Reversed: "neutral",
};

export const settlementTone: Record<SettlementState, Tone> = {
  Prepared: "warning", Sending: "info", Paid: "good", Failed: "danger", Cancelled: "neutral",
};
