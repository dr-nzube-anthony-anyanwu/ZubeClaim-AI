"use client";

import Link from "next/link";
import { Loading, Only } from "../../components/app-frame";
import { Pill } from "../../components/pill";
import { Table } from "../../components/table";
import { QuotedChoice } from "../../components/quoted";
import { State, useList } from "../../components/list";
import type { MyAuthorization, MyClaimSummary, MyChild, MyCoverage, MyCoverCheck, MyQuotation } from "../../lib/api-client";
import { authorizationText, authorizationTone, myUseText } from "../../lib/authorization-text";
import { benefitRule, categoryText, isUsedUp, myLeft, shareText } from "../../lib/benefit-text";
import { eyeNote, memberStateText } from "../../lib/claim-text";
import { recordsOf, relationText } from "../../lib/family-text";
import { naira } from "../../lib/coverage-text";
import { estimateTitle, estimateWhy, quotationState } from "../../lib/quotation-text";
import { claimTone } from "../../lib/status-tone";

export function MyCover() {
  return <Only member>{() => <><Children /><Records /></>}</Only>;
}

/** Children this person may see. Without any, nothing is shown. */
function Children() {
  const children = useList<MyChild>("/my/children");
  if (!children.items || children.items.length === 0) return null;
  return (
    <div className="panel">
      <h2>My children</h2>
      <ul className="files">{children.items.map((c) => (
        <li key={c.id}><Link className="file-name" href={recordsOf(c.id)}>{c.name}</Link>{c.memberNumber}, {c.insurer}</li>))}</ul>
    </div>
  );
}

/** One child, for a parent or guardian whom the insurer has verified. */
export function ChildCover({ child }: { child: string }) {
  return <Only member>{() => <Child id={child} />}</Only>;
}

function Child({ id }: { id: string }) {
  const children = useList<MyChild>("/my/children");
  const child = children.items?.find((c) => c.id === id);
  if (children.problem) return <State {...children} />;
  if (!children.items) return <Loading />;
  if (!child) return <p role="alert">You cannot see this. The link may have ended, or the child is 18 now. <Link href="/my">My cover</Link></p>;
  return (
    <>
      <nav className="crumbs" aria-label="Back"><Link href="/my">Back to my cover</Link></nav>
      <p className="notice">You see this as the {relationText[child.relation].toLowerCase()} of <strong>{child.name}</strong>, until {child.lastDay}. It ends by itself on the 18th birthday.</p>
      <Records child={child} />
    </>
  );
}

function Records({ child }: { child?: MyChild }) {
  const base = recordsOf(child?.id ?? null);
  const whose = child ? `${child.name}: claims` : "My claims";
  const coverage = useList<MyCoverage>(`${base}/coverage`);
  const claims = useList<MyClaimSummary>(`${base}/claims`);
  const requests = useList<MyAuthorization>(`${base}/authorizations`);
  const quotations = useList<MyQuotation>(`${base}/quotations`);
  const checks = useList<MyCoverCheck>(`${base}/cover-checks`);
  return (
    <>
      <div className="panel">
        <h2>{whose}</h2>
        <State {...claims} empty="No claims yet. A clinic sends a claim after the visit." />
        {claims.items && claims.items.length > 0 && (
          <Table label={whose}>
            <thead><tr><th scope="col">Clinic</th><th scope="col">Status</th><th scope="col">Date</th><th scope="col">Total</th></tr></thead>
            <tbody>{claims.items.map((c) => (
              <tr key={c.id}><td><Link href={`${base}/claims/${c.id}`}>{c.clinic}</Link></td><td><Pill tone={claimTone[c.state]}>{memberStateText[c.state]}</Pill></td><td>{c.serviceDate}</td><td className="amount">{naira(c.total)}</td></tr>))}</tbody>
          </Table>
        )}
      </div>
      {requests.items && requests.items.length > 0 && (
        <div className="panel">
          <h2>Asked before treatment</h2>
          <p>Some services need your insurer&apos;s agreement first. The clinic asks for you.</p>
          {requests.items.map((a) => (
            <section className="card" key={a.id}>
              <div className="card-head"><h3>{a.clinic}, {a.treatmentDate}</h3><Pill tone={authorizationTone[a.state]}>{authorizationText[a.state]}</Pill></div>
              <ul>{a.lines.map((l) => <li key={`${l.description}-${l.eye}`}>{l.description}{eyeNote(l.eye) && `, ${eyeNote(l.eye)}`}{a.state === "Cancelled" || a.state === "Withdrawn" ? "" : l.allowed === null ? `, ${l.quantity} asked` : l.units === 0 ? ", not approved" : `, ${l.units} of ${l.quantity} approved. You pay ${naira(l.memberPays!)}`}</li>)}</ul>
              {a.note && <p>Your insurer says: {a.note}</p>}
              {a.code && a.state !== "Cancelled" && a.state !== "Withdrawn" && <p>Code {a.code}</p>}
              <p>{myUseText(a)}</p>
            </section>))}
        </div>
      )}
      {quotations.items && quotations.items.length > 0 && (
        <div className="panel">
          <h2>Cost estimates</h2>
          <p><strong>{estimateTitle}.</strong> {estimateWhy}</p>
          {quotations.items.map((q) => {
            const says = quotationState(q);
            return (
              <details key={q.id} open={q.isCurrent}><summary>{q.clinic}, {q.serviceDate} <Pill tone={says.tone}>{says.text}</Pill></summary>
                {q.options.map((o) => <QuotedChoice key={o.number} option={o} chosen={q.chosenOption === o.number} />)}</details>);
          })}
        </div>
      )}
      <State {...coverage} empty={child ? "This child is not enrolled in a plan." : "You are not enrolled in a plan."} />
      {coverage.items?.map((c) => (
        <div className="panel" key={c.enrollmentId}>
          <h2>{c.planName}, {c.insurer}</h2>
          <dl className="facts"><div><dt>Name</dt><dd>{c.memberName}</dd></div><div><dt>Member number</dt><dd>{c.memberNumber}</dd></div><div><dt>Covered from</dt><dd>{c.startsOn}</dd></div><div><dt>Covered until</dt><dd>{c.endsOn}</dd></div></dl>
          <div className="limit"><p>Yearly limit {naira(c.annualLimit)}, used {naira(c.used)}.{Number(c.held) > 0 && ` Set aside for approved treatment: ${naira(c.held)}.`}</p>
            <meter min={0} max={Number(c.annualLimit)} value={Number(c.used)} aria-label="Used part of the yearly limit">{naira(c.used)}</meter></div>
          {c.benefits.length > 0 && (
            <Table label="What is left of the benefits">
              <thead><tr><th scope="col">Benefit</th><th scope="col">Left today</th><th scope="col">Rule</th></tr></thead>
              <tbody>{c.benefits.map((b) => (
                <tr key={b.name}><td>{b.name}{b.larger && <p className="small-note">Also counts in {b.larger}</p>}{b.isLarger && <p className="small-note">A larger limit over other benefits</p>}</td><td>{isUsedUp(b) ? <><Pill tone="warning">{myLeft(b)}</Pill>{b.freeAgainOn && <p className="small-note">Free again from {b.freeAgainOn}</p>}</> : myLeft(b)}</td><td>{benefitRule(b)}</td></tr>))}</tbody>
            </Table>
          )}
          <Table label="Services in the plan">
            <thead><tr><th scope="col">Service</th><th scope="col">Covered</th><th scope="col">You pay</th><th scope="col">Limits</th><th scope="col">Waiting period</th></tr></thead>
            <tbody>{c.services.map((s) => (
              <tr key={s.description}><td>{s.description}{s.category !== "Other" && <p className="small-note">{categoryText[s.category]}</p>}{s.needsAuthorization && <p className="small-note">Your clinic must ask your insurer first</p>}</td><td><Pill tone={s.isCovered ? "good" : "danger"}>{s.isCovered ? "Yes" : "No"}</Pill></td><td>{s.isCovered ? shareText(s.memberPercent, s.memberFixed) : "All of it"}</td>
                <td>{s.benefit ? <>{benefitRule(s)}{s.exclusions && <p className="small-note">Not included: {s.exclusions}</p>}</> : "Yearly limit only"}</td>
                <td>{s.waitingDays === 0 ? "None" : `${s.waitingDays} days`}</td></tr>))}</tbody>
          </Table>
        </div>))}
      <div className="panel">
        <h2>Who asked about this cover</h2>
        <p>Clinics in the last 12 months. If you do not know a clinic, tell your insurer.</p>
        <State {...checks} empty="No clinic has asked." />
        {checks.items && checks.items.length > 0 && (
          <Table label="Who asked about this cover">
            <thead><tr><th scope="col">Clinic</th><th scope="col">What it saw</th><th scope="col">When</th></tr></thead>
            <tbody>{checks.items.map((k, i) => <tr key={i}><td>{k.clinic}</td><td>{k.allBenefits ? "All your benefits" : "One service"}</td><td>{new Date(k.at).toLocaleString()}</td></tr>)}</tbody>
          </Table>
        )}
      </div>
    </>
  );
}
