"use client";

import { Only } from "../../components/app-frame";
import { CheckCoverage } from "./check-coverage";
import { InsurerCoverage } from "./insurer-coverage";

export function Coverage() {
  return (
    <Only roles={["ProviderAdmin", "ProviderClerk", "InsurerAdmin", "ClaimsReviewer", "SettlementOfficer", "Auditor"]}>
      {({ organization, usedTwoSteps }) => organization?.type === "Provider"
        ? <CheckCoverage usedTwoSteps={usedTwoSteps} />
        : <InsurerCoverage canChange={organization?.role === "InsurerAdmin"} />}
    </Only>
  );
}
