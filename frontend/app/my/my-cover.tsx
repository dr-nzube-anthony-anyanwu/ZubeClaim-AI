"use client";

import Link from "next/link";
import { Only } from "../../components/app-frame";
import { State, useList } from "../../components/list";
import type { MyClaimSummary, MyCoverage } from "../../lib/api-client";
import { memberStateText } from "../../lib/claim-text";
import { naira } from "../../lib/coverage-text";

export function MyCover() {
  return <Only member>{() => <Mine />}</Only>;
}

function Mine() {
  const coverage = useList<MyCoverage>("/my/coverage");
  const claims = useList<MyClaimSummary>("/my/claims");
  return (
    <>
      <div className="panel">
        <h2>My claims</h2>
        <State {...claims} empty="No claims yet. A clinic sends a claim after your visit." />
        {claims.items && claims.items.length > 0 && (
          <div className="table-scroll"><table>
            <thead><tr><th scope="col">Clinic</th><th scope="col">Date</th><th scope="col">Total</th><th scope="col">Status</th></tr></thead>
            <tbody>{claims.items.map((c) => (
              <tr key={c.id}><td><Link href={`/my/claims/${c.id}`}>{c.clinic}</Link></td><td>{c.serviceDate}</td><td>{naira(c.total)}</td><td>{memberStateText[c.state]}</td></tr>))}</tbody>
          </table></div>
        )}
      </div>
      <State {...coverage} empty="You are not enrolled in a plan." />
      {coverage.items?.map((c) => (
        <div className="panel" key={c.enrollmentId}>
          <h2>{c.planName}, {c.insurer}</h2>
          <p>{c.memberName}, member {c.memberNumber}. Covered from {c.startsOn} to {c.endsOn}.</p>
          <p>Yearly limit {naira(c.annualLimit)}, used {naira(c.used)}.</p>
          <div className="table-scroll"><table>
            <thead><tr><th scope="col">Service</th><th scope="col">Covered</th><th scope="col">You pay</th><th scope="col">Waiting period</th></tr></thead>
            <tbody>{c.services.map((s) => (
              <tr key={s.description}><td>{s.description}</td><td>{s.isCovered ? "Yes" : "No"}</td><td>{s.isCovered ? `${s.memberPercent}%` : "All of it"}</td>
                <td>{s.waitingDays === 0 ? "None" : `${s.waitingDays} days`}</td></tr>))}</tbody>
          </table></div>
        </div>))}
    </>
  );
}
