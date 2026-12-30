import type { Hint, HintKind, Reading, ReadingStatus, ReadingValue } from "./api-client";
import { naira } from "./coverage-text.ts";

export const hintText: Record<HintKind, { title: string; why: string }> = {
  SameBillTwice: { title: "Looks like the same bill twice", why: "Another claim has the same member, clinic, day and service." },
  SimilarBill: { title: "Similar to another claim", why: "The same service was claimed on the same day elsewhere, or the same amount one day earlier." },
  PriceFarAbovePlan: { title: "Price far above the plan", why: "At least one price is much higher than the plan's price." },
  ManyVisits: { title: "Many visits", why: "This member had eight or more other claims in the last 30 days. A course of treatment is a common reason." },
  JustBelowSecondApproval: { title: "Just below the second approval", why: "The amount is slightly under the limit that needs a second reviewer." },
  SplitBill: { title: "May be one bill in parts", why: "Together with claims from the same clinic within 7 days, the amount passes the second-approval limit." },
  MayOverlap: { title: "Two services may be the same thing", why: "For example both eyes and one eye, or complete glasses and their parts, on the same day. There can be a good reason, such as a second pair, so please look." },
  DocumentDiffers: { title: "Document and claim differ", why: "Compare the values below." },
  DocumentNotReadable: { title: "A document could not be read", why: "Please read it yourself." },
  UnusualPattern: { title: "Unusual combination of numbers", why: "A learned model noticed this. It has seen only made-up claims, so treat it as a weak hint." },
};

const featureText: Record<string, string> = {
  priceRatio: "price compared with the plan", shareOfApprovalLimit: "amount compared with the limit", sameServiceLast30Days: "same service in 30 days",
  memberClaimsLast30Days: "claims in 30 days", clinicMemberClaimsLast7Days: "claims at this clinic in 7 days", daysSinceSameService: "days since the same service",
  sameDaySameService: "same service on the same day", lines: "number of services", largestQuantity: "quantity",
};

export const readingText: Record<ReadingStatus, string> = {
  Read: "Read", NothingFound: "No known values found", Unreadable: "Could not be read", Locked: "Protected with a password", TooManyPages: "More than 50 pages",
  TooLarge: "Too large to read", TookTooLong: "Took too long to read",
};

export const valueText: Record<ReadingValue["name"], string> = { ClinicName: "Clinic", MemberNumber: "Member number", ServiceDate: "Date of service", Total: "Total", Item: "Service" };

/** The specific reason, in words. Unknown words from the server are left out rather than shown. */
export function hintDetail(hint: Hint): string | null {
  const parts = (hint.detail ?? "").split(",").filter(Boolean);
  if (hint.kind === "UnusualPattern") return parts.map((p) => featureText[p]).filter(Boolean).join(", ") || null;
  if (hint.kind === "DocumentDiffers") return parts.map((p) => valueText[p as ReadingValue["name"]]).filter(Boolean).join(", ") || null;
  return hint.kind === "DocumentNotReadable" ? readingText[hint.detail as ReadingStatus] ?? null : null;
}

export function readValue(value: ReadingValue): string {
  if (value.status === "Unclear") return "Unclear, please look yourself";
  if (value.status === "NotFound" || value.value === null) return "Not found";
  if (value.name === "Item") return `${value.quantity} x ${value.code}, ${naira(value.value)}`;
  return value.name === "Total" ? naira(value.value) : value.value;
}

export const needsAnswer = (hints: Hint[]): boolean => hints.some((h) => h.strength === "Strong" && h.isUseful === null);

export const allSame = (reading: Reading): boolean => reading.values.every((v) => v.agreement !== "Differs");
