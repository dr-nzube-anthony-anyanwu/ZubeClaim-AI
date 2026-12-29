import type { ClaimSummary } from "./api-client";

export type ClaimOrder = "newest" | "oldest" | "highest";
export const orderText: Record<ClaimOrder, string> = { newest: "Newest first", oldest: "Oldest first", highest: "Highest total first" };

/** Only chooses and orders what the API already allowed this person to see. */
export function findClaims(claims: ClaimSummary[], text: string, state: string, order: ClaimOrder): ClaimSummary[] {
  const wanted = text.trim().toLowerCase();
  const found = claims.filter((c) => (!state || c.state === state) && (!wanted || `${c.memberNumber} ${c.partner}`.toLowerCase().includes(wanted)));
  if (order === "highest") return found.sort((a, b) => Number(b.total) - Number(a.total));
  return found.sort((a, b) => (order === "oldest" ? 1 : -1) * (Date.parse(a.createdAt) - Date.parse(b.createdAt)));
}
