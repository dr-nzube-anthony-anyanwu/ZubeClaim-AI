"use client";

import Link from "next/link";
import { useState, type FormEvent } from "react";
import { ApiError, send, type ReceivedWay, type TakenBack } from "../lib/api-client";
import { naira } from "../lib/coverage-text";
import { notMatched, receivedWayText } from "../lib/money-text";
import { Area, Field, Form } from "./form";
import { Pill } from "./pill";

/** A claim or a bill that money can be for. Likely ones stand first. If it is no longer open, only its insurer can be chosen. */
export interface MoneyTarget { id: string; insurerId: string; insurer: string; label: string; hint: string; isLikely: boolean; isOpen: boolean }
export interface MoneyNoteShown {
  id: string; insurer: string; amount: string; arrivedOn: string; way: ReceivedWay; reference: string | null; notedBy: string; notedAt: string; notMatched: string; takenBack: TakenBack | null;
  lines: { id: string; label: string; href?: string; amount: string }[];
}

/** Nothing is filled in beforehand: the expected amount stands beside the field, so that nobody confirms without looking. */
export function MoneyForm({ path, thing, idName, targets, empty, onDone }:
  { path: string; thing: "claim" | "bill"; idName: "claimId" | "billId"; targets: MoneyTarget[] | null; empty: string; onDone: () => void }) {
  const [insurer, setInsurer] = useState("");
  const [left, setLeft] = useState<string | null>(null);
  const [isSimilar, setSimilar] = useState(false);
  const [key, setKey] = useState(() => crypto.randomUUID()); // pressing twice writes it down once
  const names = new Map(targets?.map((t) => [t.insurerId, t.insurer]));
  const theirs = targets?.filter((t) => t.insurerId === insurer && t.isOpen).sort((a, b) => Number(b.isLikely) - Number(a.isLikely)) ?? [];
  const count = (event: FormEvent<HTMLDivElement>) => {
    const values = new FormData((event.target as HTMLInputElement).form!);
    setLeft(notMatched(String(values.get("amount") ?? ""), theirs.map((t) => String(values.get(`part-${t.id}`) ?? ""))));
  };
  if (!targets) return null;
  return (
    <div className="panel">
      <h2>Money arrived?</h2>
      <p>Look at your bank statement or the cheque, and write down what really arrived. A note cannot be changed afterwards, only taken back.</p>
      {names.size === 0 ? <p>{empty}</p> : (
        <Form key={key} button="Write it down" onSend={async (v) => {
          try {
            await send("POST", path, {
              insurerId: v.insurerId, amount: v.amount, arrivedOn: v.arrivedOn, way: v.way, reference: v.reference || null, isAnother: v.isAnother === "on",
              [`${thing}s`]: theirs.filter((t) => v[`part-${t.id}`]).map((t) => ({ [idName]: t.id, amount: v[`part-${t.id}`] })),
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
              <fieldset><legend>For which {thing}s?</legend>
                <p>Fill in only the {thing}s that this money was for.</p>
                {theirs.map((t) => <Field key={t.id} label={t.label} name={`part-${t.id}`} required={false} inputMode="decimal" pattern="\d{1,13}(\.\d{1,2})?" autoComplete="off" hint={t.hint} />)}
              </fieldset>)}
            <p role="status">{left !== null && (left.startsWith("-") ? `The ${thing}s are ${naira(left.slice(1))} more than what arrived.` : `Not matched to a ${thing}: ${naira(left)}`)}</p>
            {isSimilar && <label className="tick-box"><input type="checkbox" name="isAnother" /> <span>I looked: this is another payment</span></label>}
          </div>
        </Form>)}
    </div>
  );
}

export function MoneyNoteCard({ note: n, thing, path, onChange }: { note: MoneyNoteShown; thing: "claim" | "bill"; path: string; onChange: () => void }) {
  return (
    <section className="card">
      <div className="card-head"><h3>{naira(n.amount)}, {n.insurer}</h3><Pill tone={n.takenBack ? "neutral" : "info"}>{n.takenBack ? "Taken back" : "Noted by your clinic"}</Pill></div>
      <p>Arrived on {n.arrivedOn}. {receivedWayText[n.way]}{n.reference && `, ${n.reference}`}.</p>
      {n.lines.length > 0 && <ul>{n.lines.map((l) => <li key={l.id}>{l.href ? <Link href={l.href}>{l.label}</Link> : l.label}: {naira(l.amount)}</li>)}</ul>}
      {n.notMatched !== "0.00" && <p>Not matched to a {thing}: {naira(n.notMatched)}</p>}
      <NoteTrace note={n} path={path} onChange={onChange} />
    </section>
  );
}

/** Who wrote it down, and the way to take it back. A note is never edited. */
export function NoteTrace({ note: n, path, onChange }: { note: Pick<MoneyNoteShown, "id" | "notedBy" | "notedAt" | "takenBack">; path: string; onChange: () => void }) {
  return (
    <>
      <p className="small-note">Written down by {n.notedBy} on {new Date(n.notedAt).toLocaleString()}.</p>
      {n.takenBack ? <p>Taken back by {n.takenBack.by} on {new Date(n.takenBack.at).toLocaleString()}: {n.takenBack.reason}</p> : (
        <details><summary>This is a mistake</summary>
          <Form button="Take this note back" onSend={async ({ reason }) => { await send("POST", `${path}/${n.id}/take-back`, { reason }); onChange(); }}>
            <Area label="Why?" name="reason" minLength={5} maxLength={300} hint="The note stays visible, but no longer counts. Then write it down again." /></Form></details>)}
    </>
  );
}
