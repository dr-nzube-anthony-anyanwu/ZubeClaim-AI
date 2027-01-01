"use client";

import Link from "next/link";
import { useEffect, useState } from "react";
import { Loading, Only } from "../../components/app-frame";
import { Table } from "../../components/table";
import { get, type MoneyOverview } from "../../lib/api-client";
import { reasonText } from "../../lib/claim-text";
import { naira } from "../../lib/coverage-text";
import { ageText, answerLine, claimCount, differenceTitle, ownNote, partText } from "../../lib/money-text";

/** Sums only. Patients are on the next page. */
export function MoneyOverviewPage() {
  return <Only roles={["ProviderAdmin", "ProviderClerk"]} duties={["Billing"]}>{() => <Overview />}</Only>;
}

function Overview() {
  const [found, setFound] = useState<MoneyOverview | null>(null);
  const [problem, setProblem] = useState<string | null>(null);
  useEffect(() => { get<MoneyOverview>("/clinic-money").then(setFound, (error) => setProblem(error instanceof Error ? error.message : "Something went wrong.")); }, []);
  if (problem) return <p role="alert" className="problem">{problem}</p>;
  if (!found) return <Loading />;
  return (
    <>
      <p className="notice">{ownNote} All money here is pretend money.</p>
      <div className="panel">
        <h2>Unpaid claims by age</h2>
        <p>Counted from the day you first sent the claim. The three parts mean different things, so we do not add them up.</p>
        {found.parts.map((p) => (
          <section className="card" key={p.part}>
            <div className="card-head"><h3>{partText[p.part].title}</h3><strong>{naira(p.amount)}, {claimCount(p.claims)}</strong></div>
            <p>{partText[p.part].why}</p>
            <dl className="sum">{p.ages.map((a) => <div key={a.age}><dt>{ageText[a.age]}</dt><dd>{a.claims === 0 ? "None" : <>{naira(a.amount)}<p className="small-note">{claimCount(a.claims)}</p></>}</dd></div>)}</dl>
          </section>))}
        <p><Link className="button" href="/money/claims">Single claims and notes</Link></p>
      </div>
      <div className="panel">
        <h2>Does the money fit?</h2>
        {found.differences.length === 0 ? <p>Nothing differs between what was agreed and what you noted.</p>
          : <ul>{found.differences.map((d) => <li key={d.kind}>{differenceTitle[d.kind]}: {claimCount(d.claims)}, <strong>{naira(d.amount)}</strong></li>)}</ul>}
      </div>
      <div className="panel">
        <h2>Why insurers accept less than your bill</h2>
        <p>The last 12 months. Only the newest decision of each claim counts.</p>
        {found.refusals.length === 0 ? <p>No claim was refused or reduced.</p> : (
          <Table label="Reasons">
            <thead><tr><th scope="col">Insurer</th><th scope="col">Reason</th><th scope="col">Claims</th><th scope="col">Not accepted</th></tr></thead>
            <tbody>{found.refusals.map((r) => <tr key={r.insurer + r.reason}><td>{r.insurer}</td><td>{reasonText[r.reason]}</td><td>{r.claims}</td><td className="amount">{naira(r.notPaid)}</td></tr>)}</tbody>
          </Table>)}
      </div>
      <div className="panel">
        <h2>How long insurers take</h2>
        <p>From sending a claim to the first answer, in the last 12 months. Time in which you had to answer a question is left out.</p>
        {found.answerTimes.length === 0 ? <p>No claim was sent yet.</p>
          : <dl className="facts">{found.answerTimes.map((t) => <div key={t.insurer}><dt>{t.insurer}</dt><dd>{answerLine(t)}</dd></div>)}</dl>}
      </div>
    </>
  );
}
