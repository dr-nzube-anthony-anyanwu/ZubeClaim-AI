import type { Duty, Me } from "./api-client";

export const dutyText: Record<Duty, string> = { FrontDesk: "Front desk", InsuranceDesk: "Insurance desk", Billing: "Billing" };
export const dutyHint: Record<Duty, string> = {
  FrontDesk: "Checks cover, opens visits and enters services. Sees no medical reasons and no documents.",
  InsuranceDesk: "Asks for authorizations, sends claims and works with outside insurers. Sees medical reasons and documents.",
  Billing: "Sees amounts and decisions, accepts a partly approved amount, and notes money that arrived and bills sent to outside insurers. Sees no medical reasons and no documents.",
};
export const everyDuty = Object.keys(dutyText) as Duty[];

/** Pages that need a duty at a clinic. Staff of an insurer are not limited by it. The API and the database decide. */
export function mayByDuty(me: Pick<Me, "organization">, wanted: Duty[]): boolean {
  return me.organization?.type !== "Provider" || wanted.some((d) => me.organization!.duties.includes(d));
}

export const dutiesOf = (duties: Duty[]): string => (duties.length === 0 ? "No duties, only the administration" : duties.map((d) => dutyText[d]).join(", "));

/** The ticked boxes of a form, which are named after the duties. */
export const chosenDuties = (values: Record<string, string>): Duty[] => everyDuty.filter((d) => values[d] !== undefined);
