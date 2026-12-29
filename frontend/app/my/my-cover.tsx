"use client";

import Link from "next/link";
import { Only } from "../../components/app-frame";
import { Pill } from "../../components/pill";
import { Table } from "../../components/table";
import { State, useList } from "../../components/list";
import type { MyClaimSummary, MyCoverage } from "../../lib/api-client";
import { benefitRule, categoryText, shareText } from "../../lib/benefit-text";
import { memberStateText } from "../../lib/claim-text";
import { naira } from "../../lib/coverage-text";
import { claimTone } from "../../lib/status-tone";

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
          <Table label="My claims">
            <thead><tr><th scope="col">Clinic</th><th scope="col">Status</th><th scope="col">Date</th><th scope="col">Total</th></tr></thead>
            <tbody>{claims.items.map((c) => (
              <tr key={c.id}><td><Link href={`/my/claims/${c.id}`}>{c.clinic}</Link></td><td><Pill tone={claimTone[c.state]}>{memberStateText[c.state]}</Pill></td><td>{c.serviceDate}</td><td className="amount">{naira(c.total)}</td></tr>))}</tbody>
          </Table>
        )}
      </div>
      <State {...coverage} empty="You are not enrolled in a plan." />
      {coverage.items?.map((c) => (
        <div className="panel" key={c.enrollmentId}>
          <h2>{c.planName}, {c.insurer}</h2>
          <dl className="facts"><div><dt>Name</dt><dd>{c.memberName}</dd></div><div><dt>Member number</dt><dd>{c.memberNumber}</dd></div><div><dt>Covered from</dt><dd>{c.startsOn}</dd></div><div><dt>Covered until</dt><dd>{c.endsOn}</dd></div></dl>
          <div className="limit"><p>Yearly limit {naira(c.annualLimit)}, used {naira(c.used)}.</p>
            <meter min={0} max={Number(c.annualLimit)} value={Number(c.used)} aria-label="Used part of the yearly limit">{naira(c.used)}</meter></div>
          <Table label="Services in my plan">
            <thead><tr><th scope="col">Service</th><th scope="col">Covered</th><th scope="col">You pay</th><th scope="col">Limits</th><th scope="col">Waiting period</th></tr></thead>
            <tbody>{c.services.map((s) => (
              <tr key={s.description}><td>{s.description}{s.category !== "Other" && <p className="small-note">{categoryText[s.category]}</p>}</td><td><Pill tone={s.isCovered ? "good" : "danger"}>{s.isCovered ? "Yes" : "No"}</Pill></td><td>{s.isCovered ? shareText(s.memberPercent, s.memberFixed) : "All of it"}</td>
                <td>{s.benefit ? <>{benefitRule(s)}{s.exclusions && <p className="small-note">Not included: {s.exclusions}</p>}</> : "Yearly limit only"}</td>
                <td>{s.waitingDays === 0 ? "None" : `${s.waitingDays} days`}</td></tr>))}</tbody>
          </Table>
        </div>))}
    </>
  );
}
