"use client";

import { Only } from "../../components/app-frame";
import { CheckCoverage } from "./check-coverage";
import { InsurerCoverage } from "./insurer-coverage";

export function Coverage() {
  return (
    <Only roles={["ProviderAdmin", "ProviderClerk", "InsurerAdmin", "ClaimsReviewer", "SettlementOfficer", "Auditor"]}>
      {({ organization }) => organization?.type === "Provider"
        ? <CheckCoverage />
        : <InsurerCoverage canChange={organization?.role === "InsurerAdmin"} />}
    </Only>
  );
}
