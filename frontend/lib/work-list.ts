import type { AuthorizationState, ClaimState, OutsideState, WorkItem, WorkKind, WorkNext } from "./api-client";
import { authorizationText, authorizationTone } from "./authorization-text.ts";
import { stateText } from "./claim-text.ts";
import { ownRecord } from "./outside-text.ts";
import { claimTone, type Tone } from "./status-tone.ts";

export const kindText: Record<WorkKind, string> = { Visit: "Visit", Authorization: "Authorization", Claim: "Claim", Outside: ownRecord };

/** The most urgent first, as the API sorts them. */
export const nextText: Record<WorkNext, string> = {
  AnswerInsurer: "Answer the insurer's question",
  UseApprovalSoon: "Treat and send the claim: the approval ends within 3 days",
  NoAnswerInTime: "No answer in time. Call the insurer. If the patient was treated, note it",
  ReadWithdrawal: "The insurer took its approval back. Read why and tell the patient",
  AcceptOrAppeal: "Accept the amount, or appeal",
  CheckOutside: "Check what a colleague wrote down",
  SendClaim: "Finish and send the claim",
  ReadRefusal: "Read why, then appeal or tell the patient",
  ContinueVisit: "Continue the visit",
  CloseVisit: "Close the visit, its time is over",
  UseApproval: "Use the approval for treatment",
  WaitForInsurer: "Wait for the insurer. Urgent care never waits",
  WaitForPayment: "Wait for the payment",
  Nothing: "Nothing to do",
};

const outsideText: Record<OutsideState, { text: string; tone: Tone }> = {
  Recorded: { text: "Not checked", tone: "warning" }, Checked: { text: "Checked", tone: "info" }, Doubted: { text: "Doubtful", tone: "danger" }, Ended: { text: "Ended", tone: "neutral" },
};

export function workStatus(w: Pick<WorkItem, "kind" | "state">): { text: string; tone: Tone } {
  switch (w.kind) {
    case "Visit": return { text: "Open", tone: "info" };
    case "Outside": return outsideText[w.state as OutsideState];
    case "Authorization": return { text: authorizationText[w.state as AuthorizationState], tone: authorizationTone[w.state as AuthorizationState] };
    case "Claim": return { text: stateText[w.state as ClaimState], tone: claimTone[w.state as ClaimState] };
  }
}

const pages: Record<WorkKind, string> = { Visit: "/visits", Authorization: "/authorizations", Claim: "/claims", Outside: "/outside" };
export const workHref = (w: Pick<WorkItem, "kind" | "id">): string => `${pages[w.kind]}/${w.id}`;

export type WorkView = "me" | "mine" | "all";
export const viewText: Record<WorkView, string> = { me: "I can do now", mine: "Taken by me", all: "Everything" };

/** Only chooses from what the API already sent for this person's duties. */
export function findWork(work: WorkItem[], text: string, kind: string, view: WorkView): WorkItem[] {
  const wanted = text.trim().toLowerCase();
  return work.filter((w) => (view === "all" || (view === "mine" ? w.isMine : w.forMe)) && (!kind || w.kind === kind) && (!wanted || `${w.person} ${w.partner}`.toLowerCase().includes(wanted)));
}
