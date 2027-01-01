"use client";

import Link from "next/link";
import { useState } from "react";
import { Only } from "../../../components/app-frame";
import { Field, Form } from "../../../components/form";
import { State, useList } from "../../../components/list";
import { MoneyForm, MoneyNoteCard, NoteTrace, type MoneyTarget } from "../../../components/money-note";
import { Pill } from "../../../components/pill";
import { Tabs } from "../../../components/tabs";
import { send, type OutsideBill, type OutsideBilled, type OutsideMoney, type OutsideReceived } from "../../../lib/api-client";
import { naira } from "../../../lib/coverage-text";
import { ageText, differenceLine, differenceTitle, expectedLine, outsideNote } from "../../../lib/money-text";

const root = "/clinic-money/outside";
const mostShown = 500;
type Billed = OutsideMoney & { bill: OutsideBilled };
const isBilled = (r: OutsideMoney): r is Billed => r.bill !== null;
const patient = (r: { patientNumber: string; insurer: string }) => `Patient ${r.patientNumber}, ${r.insurer}`;

export function OutsideMoneyLists() {
  return <Only roles={["ProviderAdmin", "ProviderClerk"]} duties={["Billing"]}>{() => <Lists />}</Only>;
}

function Lists() {
  const records = useList<OutsideMoney>(`${root}/records`);
  const bills = useList<OutsideBill>(`${root}/bills`);
  const money = useList<OutsideReceived>(`${root}/received`);
  const refresh = () => { records.load(); bills.load(); money.load(); };
  const open = records.items?.filter(isBilled) ?? null;
  const waiting = records.items?.filter((r) => !isBilled(r)) ?? null;
  return (
    <>
      <nav className="crumbs" aria-label="Back"><Link href="/money">Back to the sums</Link></nav>
      <p className="notice">{outsideNote}</p>
      {records.items && records.items.length >= mostShown && <p>Only the {mostShown} oldest are shown. The sums count all of them.</p>}
      <Tabs label="Bills to outside insurers" tabs={[
        { label: "Note a bill", content: (
          <div className="panel">
            <h2>Did you send a bill?</h2>
            <p>These insurers said yes, and the day of care has come. Without a noted bill, no money is expected.</p>
            <State items={waiting} problem={records.problem} empty="No answer waits for a bill." />
            {waiting?.map((r) => <ToBill key={r.recordId} record={r} onDone={refresh} />)}
          </div>) },
        { label: "Unpaid bills", content: (
          <div className="panel">
            <h2>Unpaid bills, oldest first</h2>
            <State items={open} problem={records.problem} empty="No bill is unpaid, and nothing differs." />
            {open?.map((r) => <Unpaid key={r.recordId} record={r} />)}
          </div>) },
        { label: "Money that arrived", content: (
          <>
            <MoneyForm path={`${root}/received`} thing="bill" idName="billId" empty="No bill is open. First note the bill that you sent." targets={open?.map(target) ?? null} onDone={refresh} />
            <div className="panel">
              <h2>What your clinic wrote down</h2>
              <State {...money} empty="No money is noted yet." />
              {money.items?.map((n) => <MoneyNoteCard key={n.id} thing="bill" path={`${root}/received`} onChange={refresh}
                note={{ ...n, lines: n.bills.map((b) => ({ id: b.billId, label: `Patient ${b.patientNumber}`, amount: b.amount })) }} />)}
            </div>
          </>) },
        { label: "Every noted bill", content: (
          <div className="panel">
            <h2>Every noted bill, newest first</h2>
            <State {...bills} empty="No bill is noted yet." />
            {bills.items?.map((b) => (
              <section className="card" key={b.id}>
                <div className="card-head"><h3>{patient(b)}</h3><Pill tone={b.takenBack ? "neutral" : "info"}>{b.takenBack ? "Taken back" : "Noted by your clinic"}</Pill></div>
                <p>Bill of {naira(b.amount)}, sent on {b.sentOn}.</p>
                <NoteTrace note={b} path={`${root}/bills`} onChange={refresh} />
              </section>))}
          </div>) },
      ]} />
    </>
  );
}

const target = (r: Billed): MoneyTarget => ({
  id: r.bill.billId, insurerId: r.insurerId, insurer: r.insurer, isLikely: false, isOpen: r.bill.open !== "0.00", label: `Patient ${r.patientNumber}, care on ${r.serviceDate}, billed ${naira(r.bill.amount)}`,
  hint: `Sent on ${r.bill.sentOn}, still open ${naira(r.bill.open)}`,
});

function Unpaid({ record: r }: { record: Billed }) {
  const { bill: b } = r;
  return (
    <section className="card">
      <div className="card-head"><h3>{patient(r)}</h3><Pill tone={b.difference?.kind === "TooMuch" ? "info" : "warning"}>{b.difference ? differenceTitle[b.difference.kind] : "Nothing noted as arrived"}</Pill></div>
      <p>{expectedLine(b.amount, r.named, b.expected)}. Sent on {b.sentOn} ({ageText[b.age].toLowerCase()}).</p>
      {b.difference && <p>{differenceLine(b.difference, b.expected, b.arrived)}</p>}
      <p className="small-note">Day of care {r.serviceDate}.{r.state === "Doubted" && " A colleague marked the answer as doubtful."}{r.state === "Ended" && " The record of the answer has ended."}</p>
    </section>
  );
}

function ToBill({ record: r, onDone }: { record: OutsideMoney; onDone: () => void }) {
  const [key] = useState(() => crypto.randomUUID()); // pressing twice writes it down once
  return (
    <section className="card">
      <div className="card-head"><h3>{patient(r)}</h3>{r.state === "Doubted" && <Pill tone="danger">Doubtful</Pill>}</div>
      <p>Day of care {r.serviceDate}. The insurer named {naira(r.named)}.</p>
      <details><summary>Note the bill<span className="sr-only"> for patient {r.patientNumber}, care on {r.serviceDate}</span></summary>
        <Form button="Note this bill" onSend={async ({ amount, sentOn }) => { await send("POST", `${root}/bills`, { recordId: r.recordId, amount, sentOn }, { "Idempotency-Key": key }); onDone(); }}>
          <Field label="Amount of the bill, in naira" name="amount" inputMode="decimal" pattern="\d{1,13}(\.\d{1,2})?" autoComplete="off" hint="Exactly as on your bill. It can differ from what the insurer named." />
          <Field label="On which day did you send it?" name="sentOn" type="date" min={r.serviceDate} />
        </Form></details>
    </section>
  );
}
