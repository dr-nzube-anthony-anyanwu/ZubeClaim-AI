"use client";

import Link from "next/link";
import { useEffect, useState } from "react";
import { Loading, Only } from "../../components/app-frame";
import { Tabs } from "../../components/tabs";
import { get, type MoneyAge, type MoneyOverview, type OutsideMoneyOverview } from "../../lib/api-client";
import { reasonText } from "../../lib/claim-text";
import { naira } from "../../lib/coverage-text";
import { ageText, answerCount, answerLine, billCount, claimCount, differenceTitle, outsideAnswerLine, ownNote, partText } from "../../lib/money-text";
import { refusalText } from "../../lib/outside-text";

/** Sums only. Patients are on the next page. */
export function MoneyOverviewPage() {
  return <Only roles={["ProviderAdmin", "ProviderClerk"]} duties={["Billing"]}>{() => <Overview />}</Only>;
}

function Overview() {
  const [found, setFound] = useState<{ here: MoneyOverview; outside: OutsideMoneyOverview } | null>(null);
  const [problem, setProblem] = useState<string | null>(null);
  useEffect(() => { Promise.all([get<MoneyOverview>("/clinic-money"), get<OutsideMoneyOverview>("/clinic-money/outside")]).then(([here, outside]) => setFound({ here, outside }), (error) => setProblem(error instanceof Error ? error.message : "Something went wrong.")); }, []);
  if (problem) return <p role="alert" className="problem">{problem}</p>;
  if (!found) return <Loading />;
  return <><p className="notice">{ownNote} All money here is pretend money.</p>
    <Tabs label="Money" tabs={[{ label: "Insurers on ZubeClaim", content: <Here found={found.here} /> }, { label: "Insurers outside ZubeClaim", content: <Outside found={found.outside} /> }]} /></>;
}

const Ages = ({ ages }: { ages: { age: MoneyAge; amount: string; count: string | null }[] }) =>
  <dl className="sum">{ages.map((a) => <div key={a.age}><dt>{ageText[a.age]}</dt><dd>{a.count === null ? "None" : <>{naira(a.amount)}<p className="small-note">{a.count}</p></>}</dd></div>)}</dl>;

function Here({ found }: { found: MoneyOverview }) {
  return (
    <>
      <div className="panel">
        <h2>Unpaid claims by age</h2>
        <p>Counted from the day you first sent the claim. The three parts mean different things, so we do not add them up.</p>
        {found.parts.map((p) => (
          <section className="card" key={p.part}>
            <div className="card-head"><h3>{partText[p.part].title}</h3><strong>{naira(p.amount)}, {claimCount(p.claims)}</strong></div>
            <p>{partText[p.part].why}</p>
            <Ages ages={p.ages.map((a) => ({ ...a, count: a.claims === 0 ? null : claimCount(a.claims) }))} />
          </section>))}
        <p className="after-cards"><Link className="button" href="/money/claims">Single claims and notes</Link></p>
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
          <dl className="facts">{found.refusals.map((r) => (
            <div key={r.insurer + r.reason}><dt>{r.insurer}</dt><dd>{reasonText[r.reason]}: {naira(r.notPaid)} not accepted, {claimCount(r.claims)}</dd></div>))}</dl>)}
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

/** Counted on their own, and never added to the sums about claims. */
function Outside({ found }: { found: OutsideMoneyOverview }) {
  return (
    <>
      <div className="panel">
        <h2>Bills that are not paid</h2>
        <p>Only bills that you noted here, counted from the day you sent them. ZubeClaim has no contact with these insurers.</p>
        <section className="card">
          <div className="card-head"><h3>Billed, not arrived</h3><strong>{naira(found.amount)}, {billCount(found.bills)}</strong></div>
          <Ages ages={found.ages.map((a) => ({ ...a, count: a.bills === 0 ? null : billCount(a.bills) }))} />
        </section>
        {found.notBilled > 0 && <p>{answerCount(found.notBilled)} without a noted bill. Nothing is expected for {found.notBilled === 1 ? "it" : "them"} yet.</p>}
        {found.differences.length > 0 && <ul>{found.differences.map((d) => <li key={d.kind}>{differenceTitle[d.kind]}: {billCount(d.bills)}, <strong>{naira(d.amount)}</strong></li>)}</ul>}
        <p className="after-cards"><Link className="button" href="/money/outside">Bills and notes</Link></p>
      </div>
      <div className="panel">
        <h2>Why outside insurers did not say yes</h2>
        <p>As your clinic wrote it down in the last 12 months. Doubtful and ended records do not count.</p>
        {found.refusals.length === 0 ? <p>No such answer is written down.</p> : (
          <dl className="facts">{found.refusals.map((r) => (
            <div key={r.insurer + r.reason}><dt>{r.insurer}</dt><dd>{r.reason ? refusalText[r.reason] : "No reason written down"}: {answerCount(r.answers)}</dd></div>))}</dl>)}
      </div>
      <div className="panel">
        <h2>How long outside insurers take</h2>
        <p>From the moment you asked to the answer, in the last 12 months.</p>
        {found.answerTimes.length === 0 ? <p>No answer is written down.</p>
          : <dl className="facts">{found.answerTimes.map((t) => <div key={t.insurer}><dt>{t.insurer}</dt><dd>{outsideAnswerLine(t)}</dd></div>)}</dl>}
      </div>
    </>
  );
}
