import type { BenefitRoom, MyBenefit, OverviewService, PlanBenefit, ServiceCategory } from "./api-client";
import { findingText } from "./claim-text.ts";
import { naira } from "./coverage-text.ts";
import type { Tone } from "./status-tone.ts";

export const categoryText: Record<ServiceCategory, string> = {
  Consultation: "Consultation", Refraction: "Eye test for glasses", Lenses: "Spectacle lenses", Frames: "Frames", ContactLenses: "Contact lenses",
  Medication: "Eye medication", Investigation: "Investigation", Procedure: "Procedure", Other: "Other",
};

export function shareText(percent: number, fixed: string | null): string {
  return fixed === null ? `${percent}%` : `${naira(fixed)} fixed`;
}

const pieces = (count: number) => `${count} ${count === 1 ? "piece" : "pieces"}`;

/** The rule of a benefit in one line. The money limit is the insurer's part. */
export function benefitRule(b: Pick<PlanBenefit, "amountLimit" | "times" | "everyMonths">): string {
  const parts = [
    b.amountLimit === null ? "" : `insurer pays up to ${naira(b.amountLimit)} in this plan period`,
    b.times === null || b.everyMonths === null ? "" : `${pieces(b.times)} in ${b.everyMonths} months`,
  ].filter(Boolean).join(", ");
  return parts ? parts[0].toUpperCase() + parts.slice(1) : "No limit of its own";
}

export function leftText(room: BenefitRoom, before = "claim"): string {
  const left = [room.unitsLeft === null ? "" : pieces(room.unitsLeft), room.amountLeft === null ? "" : `${naira(room.amountLeft)} of the insurer's part`].filter(Boolean).join(" and ");
  return left ? `${room.name}: ${left} left before this ${before}` : `${room.name}: no limit of its own`;
}

/** What the plan says about one service, in the overview for a clinic. Only a clear yes is green. */
export function overviewSays(s: Pick<OverviewService, "outcome" | "reason" | "isPartlyUsed">): { text: string; tone: Tone; detail: string } {
  if (s.outcome !== "Covered") return { text: findingText[s.reason], tone: "danger", detail: "" };
  return s.isPartlyUsed
    ? { text: "Covered in part", tone: "warning", detail: "Less than the full price is left." }
    : { text: "Covered", tone: "good", detail: "" };
}

export function overviewLeft(s: Pick<OverviewService, "outcome" | "benefit">): string {
  if (!s.benefit) return s.outcome === "Covered" ? "Yearly limit only" : "Nothing";
  const parts = [s.benefit.unitsLeft === null ? "" : pieces(s.benefit.unitsLeft), s.benefit.amountLeft === null ? "" : naira(s.benefit.amountLeft)].filter(Boolean).join(" and ");
  return `${s.benefit.name}: ${parts || "no limit of its own"}`;
}

/** The insured person's own view of one benefit. */
export function myLeft(b: MyBenefit): string {
  if (b.unitsLeft === 0) return "Used up";
  const parts = [b.unitsLeft === null ? "" : pieces(b.unitsLeft), b.amountLeft === null ? "" : `${naira(b.amountLeft)} from your insurer`].filter(Boolean).join(" and ");
  return parts ? `${parts} left` : "No limit of its own";
}
