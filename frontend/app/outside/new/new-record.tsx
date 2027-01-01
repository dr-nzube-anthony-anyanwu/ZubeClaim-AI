"use client";

import Link from "next/link";
import { useRouter } from "next/navigation";
import { useState } from "react";
import { Only } from "../../../components/app-frame";
import { EyeField } from "../../../components/eye-field";
import { Field, Form } from "../../../components/form";
import { State, useList } from "../../../components/list";
import { send, type OutsideAnswer, type OutsideInsurer } from "../../../lib/api-client";
import { answerText, ownRecord, ownRecordNote, refusalText, wayText } from "../../../lib/outside-text";

export function NewRecord() {
  return <Only roles={["ProviderAdmin", "ProviderClerk"]} duties={["InsuranceDesk"]}>{() => <Record />}</Only>;
}

function Choice({ label, name, texts, onChange }: { label: string; name: string; texts: Record<string, string>; onChange?: (value: string) => void }) {
  return (
    <label className="field"><span>{label}</span>
      <select name={name} required defaultValue="" onChange={(e) => onChange?.(e.target.value)}><option value="" disabled>Please choose</option>
        {Object.entries(texts).map(([key, text]) => <option key={key} value={key}>{text}</option>)}</select></label>
  );
}

function Record() {
  const router = useRouter();
  const insurers = useList<OutsideInsurer>("/outside-insurers");
  const [rows, setRows] = useState([0]);
  const [answer, setAnswer] = useState<OutsideAnswer | "">("");
  const [key] = useState(() => crypto.randomUUID()); // pressing twice writes it down once
  return (
    <>
      <nav className="crumbs" aria-label="Back"><Link href="/outside">Back to outside insurers</Link></nav>
      <p className="notice"><strong>{ownRecord}.</strong> {ownRecordNote} Never write a full name, birth date, phone number or NIN.</p>
      <div className="panel">
        <h2>What did the insurer say?</h2>
        <p>Facts cannot be changed afterwards. If you make a mistake, end the record and write it down again.</p>
        <State {...insurers} empty="Your administrator must first add the insurer to your list." />
        {insurers.items && insurers.items.length > 0 && (
          <Form button="Write it down" onSend={async (v) => {
            const { id } = await send<{ id: string }>("POST", "/outside-records", {
              insurerId: v.insurerId, patientNumber: v.patientNumber, initials: v.initials, serviceDate: v.serviceDate, answer: v.answer, way: v.way, answeredBy: v.answeredBy,
              answeredAt: new Date(v.answeredAt).toISOString(), reference: v.reference || null, askedAt: v.askedAt ? new Date(v.askedAt).toISOString() : null, refusal: v.refusal || null, amount: v.amount || null, validUntil: v.validUntil || null,
              services: rows.map((r) => ({ description: v[`service-${r}`], quantity: Number(v[`quantity-${r}`]), eye: v[`eye-${r}`] })),
            }, { "Idempotency-Key": key });
            router.push(`/outside/${id}`);
          }}>
            <Choice label="Insurer" name="insurerId" texts={Object.fromEntries(insurers.items.map((i) => [i.id, i.name]))} />
            <Field label="Your file number for the patient" name="patientNumber" maxLength={30} pattern="(?=.*[0-9])[A-Za-z0-9\/\-]+" hint="For example F-1024. Not a member number and never a NIN." />
            <Field label="Initials" name="initials" maxLength={8} hint="For example A.O., not the full name." />
            <Field label="Day of care" name="serviceDate" type="date" />
            {rows.map((r, i) => (
              <fieldset key={r}><legend>Service {i + 1}</legend>
                <Field label="Service" name={`service-${r}`} minLength={2} maxLength={200} hint="In the insurer's words. No diagnosis and no prescription." />
                <Field label="Quantity" name={`quantity-${r}`} type="number" min={1} max={1000} defaultValue={1} />
                <EyeField name={`eye-${r}`} value="NotStated" optional />
                {rows.length > 1 && <button type="button" className="quiet" onClick={() => setRows(rows.filter((x) => x !== r))}>Remove<span className="sr-only"> service {i + 1}</span></button>}
              </fieldset>))}
            {rows.length < 20 && <button type="button" className="quiet" onClick={() => setRows([...rows, Math.max(...rows) + 1])}>Add another service</button>}
            <Choice label="Answer" name="answer" texts={answerText} onChange={(value) => setAnswer(value as OutsideAnswer)} />
            {answer && answer !== "No" && <>
              <Field label="Amount the insurer named, in naira" name="amount" inputMode="decimal" pattern="\d{1,13}(\.\d{1,2})?" hint="For all services together." />
              <Field label="Last day it is good for" name="validUntil" type="date" /></>}
            {answer && answer !== "Yes" && (
              <label className="field"><span>Why not everything? (optional)</span>
                <select name="refusal" defaultValue=""><option value="">Not written down</option>{Object.entries(refusalText).map(([key, text]) => <option key={key} value={key}>{text}</option>)}</select></label>)}
            <Choice label="How did the answer come?" name="way" texts={wayText} />
            <Field label="Who answered?" name="answeredBy" minLength={2} maxLength={100} hint="The person at the insurer, or the sender. Use a made-up name." />
            <Field label="When?" name="answeredAt" type="datetime-local" />
            <Field label="When had you asked? (optional)" name="askedAt" type="datetime-local" required={false} hint="Then the page Money can show how long this insurer takes." />
            <Field label="The insurer's number (optional)" name="reference" maxLength={40} required={false} hint="Exactly as you were told. Leave it empty if there was none." />
          </Form>)}
      </div>
    </>
  );
}
