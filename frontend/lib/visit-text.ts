import type { Visit, VisitLine, VisitRequest, VisitService, VisitState, VisitSummary } from "./api-client";
import { isWaiting } from "./authorization-text.ts";
import type { Tone } from "./status-tone.ts";

export const visitText: Record<VisitState, string> = { Open: "Open", Sent: "Claim sent", Closed: "Closed without a claim" };

/** An open visit is over when its fourteen days are, even if nobody closed it. */
export function visitSays(v: Pick<VisitSummary, "state" | "isUsable">): { text: string; tone: Tone } {
  if (v.state === "Open") return v.isUsable ? { text: visitText.Open, tone: "info" } : { text: "Time is over", tone: "neutral" };
  return { text: visitText[v.state], tone: v.state === "Sent" ? "good" : "neutral" };
}

/** Services of the visit that need the insurer's agreement and were not asked for yet. A refused or cancelled request can be asked again. */
export function stillToAsk(visit: Pick<Visit, "lines" | "requests">, services: VisitService[]): VisitLine[] {
  const asked = new Set(visit.requests.flatMap((r) => r.lineIds));
  const needs = new Set(services.filter((s) => s.needsAuthorization).map((s) => s.code));
  return visit.lines.filter((l) => needs.has(l.serviceCode) && !asked.has(l.id));
}

/** The insurer's own time is over and it is still its turn. */
export const isLate = (r: Pick<VisitRequest, "state" | "isOver">): boolean => r.isOver && isWaiting(r.state);

/** The next thing to do, in short sentences. */
export function nextStep(visit: Pick<Visit, "state" | "isUsable" | "lines" | "requests" | "claim">, toAsk: number): string {
  if (visit.state === "Sent") return "The claim is with the insurer. This visit can no longer change.";
  if (visit.state === "Closed") return "This visit was closed without a claim.";
  if (!visit.isUsable) return "Fourteen days after care have passed. You can still start a claim without a visit.";
  if (visit.lines.length === 0) return "Add the services of this visit.";
  if (visit.requests.some((r) => r.state === "NeedsInformation")) return "The insurer has a question. Open the request and answer.";
  if (toAsk > 0) return "Ask the insurer before treatment. Urgent care never waits for this.";
  // Before the claim: whoever sends it now would lose what is still being decided.
  if (visit.requests.some((r) => isLate(r) && !r.isTreated)) return "The insurer has not answered in time. Call them. If you treat now, open the request and note it. It is not an approval.";
  if (visit.requests.some((r) => r.state === "Requested" || r.state === "UnderReview")) return "Waiting for the insurer's answer. Send the claim afterwards. Urgent care never waits for this.";
  return visit.claim ? "If something changed, take it over into the claim again. Then check the claim, add documents and send it." : "Prepare the claim.";
}

/** For the front desk, which neither asks the insurer nor sends the claim. */
export function frontDeskNext(visit: Pick<Visit, "state" | "isUsable" | "lines" | "requests" | "claim">): string {
  if (visit.state !== "Open" || !visit.isUsable || visit.lines.length === 0) return nextStep(visit, 0);
  if (visit.requests.some((r) => isLate(r) && !r.isTreated)) return "The insurer has not answered in time. The insurance desk is on it. Urgent care never waits for this.";
  if (visit.requests.some((r) => r.state === "Requested" || r.state === "UnderReview" || r.state === "NeedsInformation")) return "The insurance desk is waiting for the insurer. Urgent care never waits for this.";
  return "Your part is done. The insurance desk asks the insurer if needed, and sends the claim.";
}
