import type { BenefitRoom, GlassesPart, MyBenefit, OverviewService, PlanBenefit, ServiceCategory } from "./api-client";
import { findingText } from "./claim-text.ts";
import { naira } from "./coverage-text.ts";
import type { Tone } from "./status-tone.ts";

export const categoryText: Record<ServiceCategory, string> = {
  Consultation: "Consultation", Refraction: "Eye test for glasses", Lenses: "Spectacle lenses", Frames: "Frames", ContactLenses: "Contact lenses",
  Medication: "Eye medication", Investigation: "Investigation", Procedure: "Procedure", Other: "Other",
};

export const partText: Record<GlassesPart, string> = {
  None: "Not part of a pair", Frame: "One frame", Lens: "One lens", CompleteGlasses: "Complete glasses: one frame and two lenses", Extra: "Extra on a lens, such as a coating",
};

export function shareText(percent: number, fixed: string | null): string {
  return fixed === null ? `${percent}%` : `${naira(fixed)} fixed`;
}

const some = (count: number, one: string, more = `${one}s`) => `${count} ${count === 1 ? one : more}`;
const pieces = (count: number) => some(count, "piece");

/** Counted as pieces, or as frames and lenses. Empty when the benefit does not count at all. */
const countLeft = (r: Pick<BenefitRoom, "unitsLeft" | "framesLeft" | "lensesLeft">): string[] => [
  r.unitsLeft === null ? "" : pieces(r.unitsLeft),
  r.framesLeft === null ? "" : some(r.framesLeft, "frame"),
  r.lensesLeft === null ? "" : some(r.lensesLeft, "lens", "lenses"),
].filter(Boolean);

const together = (parts: string[]): string => parts.length < 2 ? parts.join("") : `${parts.slice(0, -1).join(", ")} and ${parts[parts.length - 1]}`;

/** The rule of a benefit in one line. The money limit is the insurer's part. */
export function benefitRule(b: Pick<PlanBenefit, "amountLimit" | "times" | "everyMonths" | "moneyMonths"> & { counting: PlanBenefit["counting"] | null }): string {
  const parts = [
    b.amountLimit === null ? "" : `insurer pays up to ${naira(b.amountLimit)} in ${b.moneyMonths === null ? "this plan period" : `${b.moneyMonths} months`}`,
    b.times === null || b.everyMonths === null ? "" : `${b.counting === "Pairs" ? `${some(b.times, "pair")} of glasses` : pieces(b.times)} in ${b.everyMonths} months`,
  ].filter(Boolean).join(", ");
  return parts ? parts[0].toUpperCase() + parts.slice(1) : "No limit of its own";
}

export function leftText(room: BenefitRoom, before = "claim"): string {
  const left = together([...countLeft(room), room.amountLeft === null ? "" : `${naira(room.amountLeft)} of the insurer's part`].filter(Boolean));
  const own = left ? `${room.name}: ${left} left before this ${before}` : `${room.name}: no limit of its own`;
  return room.larger?.amountLeft ? `${own}. ${room.larger.name}, the larger limit: ${naira(room.larger.amountLeft)} left` : own;
}

/** Each benefit once, however many services use it. */
export const roomsLeft = (lines: { benefit: BenefitRoom | null }[], before = "claim"): string[] =>
  [...new Set(lines.flatMap((l) => (l.benefit ? [leftText(l.benefit, before)] : [])))];

/** What the plan says about one service, in the overview for a clinic. Only a clear yes is green. */
export function overviewSays(s: Pick<OverviewService, "outcome" | "reason" | "isPartlyUsed">): { text: string; tone: Tone; detail: string } {
  if (s.outcome !== "Covered") return { text: findingText[s.reason], tone: "danger", detail: "" };
  return s.isPartlyUsed
    ? { text: "Covered in part", tone: "warning", detail: "Less than the full price is left." }
    : { text: "Covered", tone: "good", detail: "" };
}

export function overviewLeft(s: Pick<OverviewService, "outcome" | "benefit">): string {
  if (!s.benefit) return s.outcome === "Covered" ? "Yearly limit only" : "Nothing";
  const parts = together([...countLeft(s.benefit), s.benefit.amountLeft === null ? "" : naira(s.benefit.amountLeft)].filter(Boolean));
  const own = `${s.benefit.name}: ${parts || "no limit of its own"}`;
  return s.benefit.larger?.amountLeft ? `${own}. ${s.benefit.larger.name}: ${naira(s.benefit.larger.amountLeft)}` : own;
}

/** Nothing more is paid: no piece, no part of a pair, or no money is left. */
export const isUsedUp = (b: Pick<MyBenefit, "unitsLeft" | "amountLeft" | "framesLeft" | "lensesLeft">): boolean =>
  b.unitsLeft === 0 || (b.framesLeft === 0 && b.lensesLeft === 0) || (b.amountLeft !== null && Number(b.amountLeft) === 0);

/** The insured person's own view of one benefit. */
export function myLeft(b: MyBenefit): string {
  if (isUsedUp(b)) return "Used up";
  const parts = together([...countLeft(b), b.amountLeft === null ? "" : `${naira(b.amountLeft)} from your insurer`].filter(Boolean));
  return parts ? `${parts} left` : "No limit of its own";
}
