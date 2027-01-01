"use client";

import Link from "next/link";
import { useState, type FormEvent } from "react";
import { Only } from "../../../components/app-frame";
import { Area, Field, Form } from "../../../components/form";
import { State, useList } from "../../../components/list";
import { Pill } from "../../../components/pill";
import { Table } from "../../../components/table";
import { Tabs } from "../../../components/tabs";
import { ApiError, send, type MoneyClaim, type MoneyPart, type Received } from "../../../lib/api-client";
import { stateText } from "../../../lib/claim-text";
import { naira } from "../../../lib/coverage-text";
import { ageText, differenceLine, differenceTitle, notMatched, ownNote, partText, receivedWayText } from "../../../lib/money-text";

const mostShown = 500;

export function MoneyClaims() {
  return <Only roles={["ProviderAdmin", "ProviderClerk"]} duties={["Billing"]}>{() => <Lists />}</Only>;
}

function Lists() {
  const claims = useList<MoneyClaim>("/clinic-money/claims");
  const notes = useList<Received>("/clinic-money/received");
  const refresh = () => { claims.load(); notes.load(); };
  return (
    <>
      <nav className="crumbs" aria-label="Back"><Link href="/money">Back to the sums</Link></nav>
      <p className="notice">{ownNote}</p>
      <Tabs label="Money by claim" tabs={[
        { label: "What differs", content: <Differences {...claims} /> },
        { label: "Unpaid claims", content: <Unpaid {...claims} /> },
        { label: "Money that arrived", content: <><Note claims={claims.items} onDone={refresh} /><Notes {...notes} onChange={refresh} /></> },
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

/** Nothing is filled in beforehand: the expected amount stands beside the field, so that nobody confirms without looking. */
function Note({ claims, onDone }: { claims: MoneyClaim[] | null; onDone: () => void }) {
  const [insurer, setInsurer] = useState("");
  const [left, setLeft] = useState<string | null>(null);
  const [isSimilar, setSimilar] = useState(false);
  const [key, setKey] = useState(() => crypto.randomUUID()); // pressing twice writes it down once
  const names = new Map(claims?.map((c) => [c.insurerId, c.insurer]));
  const isAgreed = (c: MoneyClaim) => Number(c.part === "Agreed");
  const theirs = claims?.filter((c) => c.insurerId === insurer && c.part !== null).sort((a, b) => isAgreed(b) - isAgreed(a)) ?? []; // the likely ones first
  const count = (event: FormEvent<HTMLDivElement>) => {
    const values = new FormData((event.target as HTMLInputElement).form!);
    setLeft(notMatched(String(values.get("amount") ?? ""), theirs.map((c) => String(values.get(`claim-${c.claimId}`) ?? ""))));
  };
  if (!claims) return null;
  return (
    <div className="panel">
      <h2>Money arrived?</h2>
      <p>Look at your bank statement or the cheque, and write down what really arrived. A note cannot be changed afterwards, only taken back.</p>
      {names.size === 0 ? <p>No claim is open, so there is nothing to match.</p> : (
        <Form key={key} button="Write it down" onSend={async (v) => {
          try {
            await send("POST", "/clinic-money/received", {
              insurerId: v.insurerId, amount: v.amount, arrivedOn: v.arrivedOn, way: v.way, reference: v.reference || null, isAnother: v.isAnother === "on",
              claims: theirs.filter((c) => v[`claim-${c.claimId}`]).map((c) => ({ claimId: c.claimId, amount: v[`claim-${c.claimId}`] })),
            }, { "Idempotency-Key": key });
          } catch (error) {
            if (error instanceof ApiError && error.status === 409) setSimilar(true);
            throw error;
          }
          setKey(crypto.randomUUID());
          setInsurer("");
          setLeft(null);
          setSimilar(false);
          onDone();
        }}>
          <div className="form" onInput={count}>
            <label className="field"><span>From which insurer?</span><select name="insurerId" required value={insurer} onChange={(e) => { setInsurer(e.target.value); setLeft(null); }}>
              <option value="" disabled>Please choose</option>{[...names].map(([id, name]) => <option key={id} value={id}>{name}</option>)}</select></label>
            <Field label="How much arrived, in naira?" name="amount" inputMode="decimal" pattern="\d{1,13}(\.\d{1,2})?" autoComplete="off" />
            <Field label="On which day?" name="arrivedOn" type="date" />
            <label className="field"><span>How?</span><select name="way" required defaultValue=""><option value="" disabled>Please choose</option>
              {Object.entries(receivedWayText).map(([way, text]) => <option key={way} value={way}>{text}</option>)}</select></label>
            <Field label="Text on the statement or cheque (optional)" name="reference" maxLength={60} required={false} autoComplete="off" hint="For example the transfer number. No name and no account number." />
            {theirs.length > 0 && (
              <fieldset><legend>For which claims?</legend>
                <p>Fill in only the claims that this money was for.</p>
                {theirs.map((c) => <Field key={c.claimId} label={`Member ${c.memberNumber}, care on ${c.serviceDate}, billed ${naira(c.billed)}`} name={`claim-${c.claimId}`} required={false} inputMode="decimal" pattern="\d{1,13}(\.\d{1,2})?" autoComplete="off"
                  hint={c.part === "Agreed" ? `Agreed ${naira(c.agreed)}, still open ${naira(c.open)}` : `${partText[c.part!].title}: nothing is agreed yet`} />)}
              </fieldset>)}
            <p role="status">{left !== null && (left.startsWith("-") ? `The claims are ${naira(left.slice(1))} more than what arrived.` : `Not matched to a claim: ${naira(left)}`)}</p>
            {isSimilar && <label className="tick-box"><input type="checkbox" name="isAnother" /> <span>I looked: this is another payment</span></label>}
          </div>
        </Form>)}
    </div>
  );
}

function Notes({ items, problem, onChange }: Found<Received> & { onChange: () => void }) {
  return (
    <div className="panel">
      <h2>What your clinic wrote down</h2>
      <State items={items} problem={problem} empty="No money is noted yet." />
      {items?.map((r) => (
        <section className="card" key={r.id}>
          <div className="card-head"><h3>{naira(r.amount)}, {r.insurer}</h3><Pill tone={r.takenBack ? "neutral" : "info"}>{r.takenBack ? "Taken back" : "Noted by your clinic"}</Pill></div>
          <p>Arrived on {r.arrivedOn}. {receivedWayText[r.way]}{r.reference && `, ${r.reference}`}.</p>
          {r.claims.length > 0 && <ul>{r.claims.map((c) => <li key={c.claimId}><Link href={`/claims/${c.claimId}`}>Member {c.memberNumber}</Link>: {naira(c.amount)}</li>)}</ul>}
          {r.notMatched !== "0.00" && <p>Not matched to a claim: {naira(r.notMatched)}</p>}
          <p className="small-note">Written down by {r.notedBy} on {new Date(r.notedAt).toLocaleString()}.</p>
          {r.takenBack ? <p>Taken back by {r.takenBack.by} on {new Date(r.takenBack.at).toLocaleString()}: {r.takenBack.reason}</p> : (
            <details><summary>This is a mistake</summary>
              <Form button="Take this note back" onSend={async ({ reason }) => { await send("POST", `/clinic-money/received/${r.id}/take-back`, { reason }); onChange(); }}>
                <Area label="Why?" name="reason" minLength={5} maxLength={300} hint="The note stays visible, but no longer counts. Then write it down again." /></Form></details>)}
        </section>))}
    </div>
  );
}
