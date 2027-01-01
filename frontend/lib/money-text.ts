import type { AnswerTime, MoneyAge, MoneyDifference, MoneyDifferenceKind, MoneyPart, ReceivedWay } from "./api-client";
import { naira } from "./coverage-text.ts";

/** Said wherever a note stands. "Noted as arrived" is the clinic's own word, and never "paid". */
export const ownNote = "These are your clinic's own notes. They pay nobody, change no claim, and are not connected to a bank.";

export const partText: Record<MoneyPart, { title: string; why: string }> = {
  WithInsurer: { title: "With the insurer", why: "No decision yet. This is what you billed." },
  YourTurn: { title: "Your turn", why: "A question to answer, or an offer to accept." },
  Agreed: { title: "Agreed, not arrived", why: "The insurer agreed, but the money is not noted as arrived." },
};

export const ageText: Record<MoneyAge, string> = { UpTo30: "0 to 30 days", UpTo60: "31 to 60 days", UpTo90: "61 to 90 days", Over90: "Over 90 days" };

export const receivedWayText: Record<ReceivedWay, string> = { BankTransfer: "Bank transfer", Cheque: "Cheque", Other: "Another way" };

export const differenceTitle: Record<MoneyDifferenceKind, string> = { NothingArrived: "Nothing noted as arrived", TooLittle: "Less arrived than agreed", TooMuch: "More arrived than agreed" };

export function differenceLine(d: MoneyDifference, agreed: string, arrived: string): string {
  if (d.kind === "NothingArrived") return `The insurer says it paid ${naira(d.amount)} on ${d.since}. Nothing is noted as arrived.`;
  const line = `${naira(arrived)} arrived for ${naira(agreed)}`;
  return d.kind === "TooLittle" ? `${line}: ${naira(d.amount)} missing since ${d.since}.` : `${line}: ${naira(d.amount)} too much since ${d.since}.`;
}

export const claimCount = (claims: number): string => `${claims} ${claims === 1 ? "claim" : "claims"}`;

/** Short times in hours, longer ones in days. */
export function hoursText(hours: number): string {
  if (hours < 1) return "under 1 hour";
  if (hours < 48) return `${Math.round(hours)} ${Math.round(hours) === 1 ? "hour" : "hours"}`;
  return `${Math.round(hours / 24)} days`;
}

/** Always with the number of answers behind it: two answers say little. */
export function answerLine(t: AnswerTime): string {
  const waiting = `${t.waiting} still waiting`;
  if (t.medianHours === null || t.longestHours === null) return `No answer yet, ${waiting}.`;
  return `${t.answers} ${t.answers === 1 ? "answer" : "answers"}: usually ${hoursText(t.medianHours)}, longest ${hoursText(t.longestHours)}, ${waiting}.`;
}

/** What is left of the money after the claims, counted in whole kobo so that nothing is lost by rounding. Null while something is not a number. */
export function notMatched(amount: string, parts: string[]): string | null {
  const all = [amount, ...parts.filter((p) => p !== "")];
  if (!all.every((text) => /^\d{1,13}(\.\d{1,2})?$/.test(text))) return null;
  const [whole, ...claims] = all.map((text) => { const [naira, kobo = ""] = text.split("."); return Number(naira) * 100 + Number(kobo.padEnd(2, "0")); });
  const left = claims.reduce((sum, kobo) => sum - kobo, whole);
  const size = Math.abs(left);
  return `${left < 0 ? "-" : ""}${Math.floor(size / 100)}.${String(size % 100).padStart(2, "0")}`;
}
