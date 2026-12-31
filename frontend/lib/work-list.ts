import type { AuthorizationSummary, ClaimSummary, OutsideSummary } from "./api-client";
import { authorizationText, authorizationTone } from "./authorization-text.ts";
import { stateText } from "./claim-text.ts";
import { ownRecord, outsideSays } from "./outside-text.ts";
import { claimTone, type Tone } from "./status-tone.ts";

export type WorkKind = "Authorization" | "Claim" | "Outside";
export const kindText: Record<WorkKind, string> = { Authorization: "Authorization", Claim: "Claim", Outside: ownRecord };

export interface Work { key: string; kind: WorkKind; href: string; person: string; partner: string; careOn: string; status: string; tone: Tone; at: string }

/** Everything of the clinic in one list, newest first. It only joins what the API already sent, and marks what comes from outside. */
export function allWork(authorizations: AuthorizationSummary[], claims: ClaimSummary[], outside: OutsideSummary[]): Work[] {
  return [
    ...authorizations.map((a): Work => ({ key: `a${a.id}`, kind: "Authorization", href: `/authorizations/${a.id}`, person: a.memberNumber, partner: a.partner, careOn: a.treatmentDate, status: authorizationText[a.state], tone: authorizationTone[a.state], at: a.createdAt })),
    ...claims.map((c): Work => ({ key: `c${c.id}`, kind: "Claim", href: `/claims/${c.id}`, person: c.memberNumber, partner: c.partner, careOn: c.serviceDate, status: stateText[c.state], tone: claimTone[c.state], at: c.createdAt })),
    ...outside.map((o): Work => ({ key: `o${o.id}`, kind: "Outside", href: `/outside/${o.id}`, person: `${o.patientNumber}, ${o.initials}`, partner: o.insurer, careOn: o.serviceDate, status: outsideSays(o).text, tone: outsideSays(o).tone, at: o.recordedAt })),
  ].sort((a, b) => Date.parse(b.at) - Date.parse(a.at));
}

export function findWork(work: Work[], text: string, kind: string): Work[] {
  const wanted = text.trim().toLowerCase();
  return work.filter((w) => (!kind || w.kind === kind) && (!wanted || `${w.person} ${w.partner}`.toLowerCase().includes(wanted)));
}
