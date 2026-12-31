import type { Eligibility, Quotation, QuotedOption, ReadinessItem } from "./api-client";
import { findingText } from "./claim-text.ts";
import { naira } from "./coverage-text.ts";
import type { Tone } from "./status-tone.ts";

/** Said wherever an estimate stands. It must never sound like an approval. */
export const estimateTitle = "Estimate, not a guarantee";
export const estimateWhy = "The insurer decides after the claim, and other care can use up the benefit first.";

export const optionName = (number: number): string => (number === 1 ? "As entered in the visit" : "The other choice");

type Line = Pick<QuotedOption["lines"][number], "finding" | "allowed" | "amount">;

/** Why the insurer does not pay for all of a service. Nothing if the plan counts the full price. */
export function lineNote(line: Line): string {
  if (line.finding === "AuthorizationMissing") return "The insurer must agree first";
  if (line.finding !== "None") return findingText[line.finding as Eligibility["reason"]];
  return Number(line.allowed) < Number(line.amount) ? `The plan counts ${naira(line.allowed)} of it` : "";
}

export function quotationState(q: Pick<Quotation, "isCurrent" | "chosenOption">): { text: string; tone: Tone } {
  if (q.chosenOption !== null) return { text: "Choice written down", tone: "info" };
  return q.isCurrent ? { text: "Good for now", tone: "info" } : { text: "Ended", tone: "neutral" };
}

export function readinessText({ kind, codes: list, until }: ReadinessItem): string {
  const codes = list.join(", ");
  switch (kind) {
    case "NoServices": return "There are no services yet.";
    case "FileNotScanned": return `Not scanned, or infected: ${codes}. Scan or remove it.`;
    case "EyeMissing": return `${codes}: say which eye. The plan asks for it.`;
    case "ApprovalMissing": return `${codes}: the plan wants an authorization, and none that fits is linked.`;
    case "ApprovalChoice": return `${codes}: two authorizations fit. Choose one under the service.`;
    case "ApprovalEndsSoon": return `Authorization ${codes} must be used by ${until}. Send the claim before that.`;
    case "NotPaid": return `${codes}: the plan does not pay for this, or not yet, or only together with a lens.`;
    case "PriceAbovePlan": return `${codes}: your price is above the plan's limit. The insurer counts only its own limit.`;
    case "MoreThanLeft": return `${codes}: more than what is left of a benefit or of the year.`;
    case "DiffersFromVisit": return "The services differ from the visit. Check that this is on purpose.";
    case "CheckTooOld": return "The coverage check is older than 24 hours, so prices and limits were not looked at. Check cover again in the visit.";
  }
}

/** Never "will be paid": the check knows only our fixed rules. */
export function readinessSummary(items: ReadinessItem[]): { title: string; tone: "yes" | "unsure" | "no" } {
  if (items.some((i) => i.stops)) return { title: "Something must be done first", tone: "no" };
  return items.length > 0 ? { title: "Please look at this first", tone: "unsure" } : { title: "We found no gaps", tone: "yes" };
}
