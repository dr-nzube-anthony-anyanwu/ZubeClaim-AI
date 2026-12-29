import type { BenefitRoom, PlanBenefit, ServiceCategory } from "./api-client";
import { naira } from "./coverage-text.ts";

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

export function leftText(room: BenefitRoom): string {
  const left = [room.unitsLeft === null ? "" : pieces(room.unitsLeft), room.amountLeft === null ? "" : `${naira(room.amountLeft)} of the insurer's part`].filter(Boolean).join(" and ");
  return left ? `${room.name}: ${left} left before this claim` : `${room.name}: no limit of its own`;
}
