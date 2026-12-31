"use client";

import { Only } from "../../../components/app-frame";
import { ClaimDetail } from "./claim-detail";
import { ClaimMoneyDetail } from "./claim-money";

/** Billing at a clinic gets the page with amounts only. The API would refuse the full one. */
export function ClaimView({ id }: { id: string }) {
  return <Only anyone>{({ organization }) => organization?.type === "Provider" && organization.duties.includes("Billing") && !organization.duties.includes("InsuranceDesk")
    ? <ClaimMoneyDetail id={id} /> : <ClaimDetail id={id} />}</Only>;
}
