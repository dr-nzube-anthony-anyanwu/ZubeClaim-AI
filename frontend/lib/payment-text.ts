import type { Reconciliation, SettlementState } from "./api-client";

export const settlementText: Record<SettlementState, string> = {
  Prepared: "Prepared, waiting for another officer",
  Sending: "Sent, waiting for an answer",
  Paid: "Paid",
  Failed: "Refused by the payment service",
  Cancelled: "Cancelled",
};

export const differenceText: Record<Reconciliation["differences"][number]["kind"], string> = {
  PaidButNotRecorded: "The service paid, but we do not have its answer. Use \"Ask what happened\" on that payment",
  RecordedButUnknownToService: "We recorded a payment the service does not know. Investigate",
  AmountDiffers: "The amounts differ. Investigate",
  UnknownToUs: "The service has a payment we never prepared. Investigate",
};
