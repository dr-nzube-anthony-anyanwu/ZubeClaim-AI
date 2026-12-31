import type { GuardianProof, GuardianRelation, MyClaim } from "./api-client.ts";

export const relationText: Record<GuardianRelation, string> = { Parent: "Parent", LegalGuardian: "Legal guardian" };
export const proofText: Record<GuardianProof, string> = {
  BirthCertificate: "Birth certificate", CourtPaper: "Court paper", FamilyPlanRecords: "Family plan records",
};

/** The address of the person's own records, or of one child's. Used for the website and, in the same way, for the API. */
export const recordsOf = (child: string | null): string => (child === null ? "/my" : `/my/children/${encodeURIComponent(child)}`);

/** Who took a step, for the patient or a parent. Nobody is named. */
export function stepBy(step: Pick<MyClaim["steps"][number], "byMe" | "byMember" | "byGuardian">): string {
  if (step.byMe) return " (by you)";
  if (step.byGuardian) return " (by a parent or guardian)";
  return step.byMember ? " (by the patient)" : "";
}

/** The same for the clinic and the insurer. */
export function eventBy(event: { byUs: boolean; byMember: boolean; byGuardian: boolean }): string {
  if (event.byUs) return " (by us)";
  if (event.byGuardian) return " (by a parent or guardian)";
  return event.byMember ? " (by the member)" : "";
}

/** Why a link gives no access any more, or until when it does. */
export function linkText(link: { isActive: boolean; endedAt: string | null; lastDay: string }): string {
  if (link.isActive) return `Until ${link.lastDay}, the day before the child turns 18`;
  return link.endedAt ? "Ended" : "The child is 18, so it stopped by itself";
}
