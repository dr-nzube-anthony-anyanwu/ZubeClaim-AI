"use client";

import Link from "next/link";
import { useState } from "react";
import { Only } from "../../../components/app-frame";
import { State, useList } from "../../../components/list";
import { MoneyForm, MoneyNoteCard, type MoneyTarget } from "../../../components/money-note";
import { Pill } from "../../../components/pill";
import { Table } from "../../../components/table";
import { Tabs } from "../../../components/tabs";
import type { MoneyClaim, MoneyPart, Received } from "../../../lib/api-client";
import { stateText } from "../../../lib/claim-text";
import { naira } from "../../../lib/coverage-text";
import { ageText, differenceLine, differenceTitle, ownNote, partText } from "../../../lib/money-text";

const mostShown = 500;
const received = "/clinic-money/received";

export function MoneyClaims() {
  return <Only roles={["ProviderAdmin", "ProviderClerk"]} duties={["Billing"]}>{() => <Lists />}</Only>;
}

function Lists() {
  const claims = useList<MoneyClaim>("/clinic-money/claims");
  const notes = useList<Received>(received);
  const refresh = () => { claims.load(); notes.load(); };
  return (
    <>
      <nav className="crumbs" aria-label="Back"><Link href="/money">Back to the sums</Link></nav>
      <p className="notice">{ownNote}</p>
      <Tabs label="Money by claim" tabs={[
        { label: "What differs", content: <Differences {...claims} /> },
        { label: "Unpaid claims", content: <Unpaid {...claims} /> },
        { label: "Money that arrived", content: <><MoneyForm path={received} thing="claim" idName="claimId" empty="No claim is open, so there is nothing to match." targets={claims.items?.map(target) ?? null} onDone={refresh} /><Notes {...notes} onChange={refresh} /></> },
      ]} />
    </>
  );
}

interface Found<T> { items: T[] | null; problem: string | null }

function Differences({ items, problem }: Found<MoneyClaim>) {
  const different = items?.filter((c) => c.difference) ?? null;
  return (
    <div className="panel">
      <h2>Agreed and arrived do not fit</h2>
      <State items={different} problem={problem} empty="Nothing differs." />
      {different?.map((c) => (
        <section className="card" key={c.claimId}>
          <div className="card-head"><h3><Link href={`/claims/${c.claimId}`}>Member {c.memberNumber}, {c.insurer}</Link></h3>
            <Pill tone={c.difference!.kind === "TooMuch" ? "info" : "warning"}>{differenceTitle[c.difference!.kind]}</Pill></div>
          <p>{differenceLine(c.difference!, c.agreed, c.arrived)}</p>
          <p className="small-note">Day of care {c.serviceDate}. {stateText[c.state]}.</p>
        </section>))}
    </div>
  );
}

function Unpaid({ items, problem }: Found<MoneyClaim>) {
  const [part, setPart] = useState<MoneyPart | "">("");
  const open = items?.filter((c) => c.part !== null && (part === "" || c.part === part)) ?? null;
  return (
    <div className="panel">
      <h2>Unpaid claims, oldest first</h2>
      <div className="filters"><label className="field"><span>Show</span><select value={part} onChange={(e) => setPart(e.target.value as MoneyPart | "")}>
        <option value="">Every claim</option>{Object.entries(partText).map(([key, text]) => <option key={key} value={key}>{text.title}</option>)}</select></label></div>
      <State items={open} problem={problem} empty="Nothing is unpaid here." />
      {items && items.length >= mostShown && <p>Only the {mostShown} oldest claims are shown. The sums count all of them.</p>}
      {open && open.length > 0 && (
        <Table label="Unpaid claims">
          <thead><tr><th scope="col">Patient</th><th scope="col">Insurer</th><th scope="col">Whose turn</th><th scope="col">First sent</th><th scope="col">Amount</th></tr></thead>
          <tbody>{open.map((c) => (
            <tr key={c.claimId}><td><Link href={`/claims/${c.claimId}`}>{c.memberNumber}</Link></td><td>{c.insurer}</td><td>{partText[c.part!].title}<p className="small-note">{stateText[c.state]}</p></td>
              <td>{c.sentOn}<p className="small-note">{ageText[c.age]}</p></td><td className="amount">{naira(c.open)}</td></tr>))}</tbody>
        </Table>)}
    </div>
  );
}

/** Agreed claims first, because money is most likely for them. */
const target = (c: MoneyClaim): MoneyTarget => ({
  id: c.claimId, insurerId: c.insurerId, insurer: c.insurer, isLikely: c.part === "Agreed", isOpen: c.part !== null, label: `Member ${c.memberNumber}, care on ${c.serviceDate}, billed ${naira(c.billed)}`,
  hint: c.part === "Agreed" ? `Agreed ${naira(c.agreed)}, still open ${naira(c.open)}` : c.part ? `${partText[c.part].title}: nothing is agreed yet` : "",
});

function Notes({ items, problem, onChange }: Found<Received> & { onChange: () => void }) {
  return (
    <div className="panel">
      <h2>What your clinic wrote down</h2>
      <State items={items} problem={problem} empty="No money is noted yet." />
      {items?.map((r) => <MoneyNoteCard key={r.id} thing="claim" path={received} onChange={onChange}
        note={{ ...r, lines: r.claims.map((c) => ({ id: c.claimId, label: `Member ${c.memberNumber}`, href: `/claims/${c.claimId}`, amount: c.amount })) }} />)}
    </div>
  );
}
