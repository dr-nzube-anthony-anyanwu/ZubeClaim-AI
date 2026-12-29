import type { Eligibility } from "./api-client";

const reasons: Record<Eligibility["reason"], string> = {
  None: "",
  NotConfirmed: "We could not confirm this person. Check the member number and date of birth.",
  NoContractOnDate: "Your organization had no contract with this insurer on that date.",
  NotEnrolledOnDate: "The person was not enrolled on that date.",
  PlanNotEffective: "The plan was not in force on that date.",
  ServiceNotListed: "The plan does not mention this service. Ask the insurer.",
  ServiceNotCovered: "The plan does not cover this service.",
  WaitingPeriod: "The waiting period for this service has not ended.",
};

/** Formats without converting to a number, so no kobo can be lost. */
export function naira(amount: string): string {
  const negative = amount.startsWith("-");
  const [whole, kobo = "00"] = amount.replace("-", "").split(".");
  return `${negative ? "-" : ""}NGN ${whole.replace(/\B(?=(\d{3})+$)/g, ",")}.${kobo.padEnd(2, "0")}`;
}

/** Only a clear "Covered" is ever shown as covered. */
export function explain(answer: Pick<Eligibility, "outcome" | "reason" | "memberShare">): { title: string; detail: string } {
  if (answer.outcome === "Covered" && answer.memberShare !== null) {
    return { title: "Covered", detail: `The member pays ${naira(answer.memberShare)}.` };
  }
  return {
    title: answer.outcome === "NotCovered" ? "Not covered" : "Cannot confirm",
    detail: reasons[answer.reason] || "Ask the insurer.",
  };
}
