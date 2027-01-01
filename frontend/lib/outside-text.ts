import type { OutsideAnswer, OutsideCheck, OutsideEvent, OutsideRefusal, OutsideState, OutsideSummary, OutsideWay } from "./api-client";
import type { Tone } from "./status-tone.ts";

/** On every page, list and print. ZubeClaim never says "approved" about an outside answer. */
export const ownRecord = "Recorded by your clinic";
export const ownRecordNote = "ZubeClaim cannot know whether the insurer really said this. Nothing here was sent to it or came from it.";

export const answerText: Record<OutsideAnswer, string> = { Yes: "The insurer said yes", Partly: "The insurer said yes to a part", No: "The insurer said no" };
export const wayText: Record<OutsideWay, string> = { Telephone: "Telephone", Email: "Email", Letter: "Letter", Portal: "The insurer's portal" };
export const checkText: Record<OutsideCheck, string> = { ComparedDocument: "compared with the document", LookedInPortal: "looked in the insurer's portal", CalledBack: "called the insurer back" };
export const refusalText: Record<OutsideRefusal, string> = {
  NotCovered: "It does not pay for this service", PriceTooHigh: "The price is too high", LimitReached: "A limit is reached", NotInsured: "The patient was not insured", PapersMissing: "Papers were missing",
  NoReasonGiven: "It gave no reason", Other: "Another reason",
};
const eventText: Record<OutsideState, string> = { Recorded: "Written down", Checked: "Checked", Doubted: "Doubtful", Ended: "Ended" };

type Status = Pick<OutsideSummary, "state" | "way" | "hasDocument" | "checkedHow" | "isOver">;

/** How far an answer can be trusted. Checked is blue, not green: it is still not an approval. */
export function outsideSays(r: Status): { text: string; tone: Tone } {
  if (r.state === "Ended") return { text: "Ended", tone: "neutral" };
  const over = r.isOver ? ". The last day has passed" : "";
  if (r.state === "Doubted") return { text: `Doubtful${over}`, tone: "danger" };
  if (r.state === "Checked") return { text: `Checked: ${checkText[r.checkedHow!]}${over}`, tone: r.isOver ? "neutral" : "info" };
  return { text: `Not checked${r.hasDocument ? "" : r.way === "Telephone" ? ": by telephone, no document" : ": no document"}${over}`, tone: "warning" };
}

/** The next thing to do, in one sentence. */
export function outsideNext(r: Status & Pick<OutsideSummary, "iCanCheck">): string {
  if (r.state === "Ended") return "This record has ended. If something is still valid, write it down again.";
  if (r.state === "Checked") return "Keep the insurer's number for your claim to it. If something changes, mark this as doubtful.";
  if (r.iCanCheck) return "Compare it with the document or the portal, or call the insurer back.";
  return "A colleague must check this. Whoever wrote it down or added the proof cannot. Urgent care never waits for this.";
}

export function outsideEvent(e: Pick<OutsideEvent, "state" | "how" | "spokeTo" | "who">): string {
  const how = e.how ? `, ${checkText[e.how]}${e.spokeTo ? ` and spoke to ${e.spokeTo}` : ""}` : "";
  return `${eventText[e.state]}${how}, by ${e.who}`;
}
