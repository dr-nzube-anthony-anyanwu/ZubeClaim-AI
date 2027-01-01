"use client";

import Link from "next/link";
import { useCallback, useEffect, useState } from "react";
import { Loading, Only } from "../../../components/app-frame";
import { confirmFirst } from "../../../components/confirm";
import { Files } from "../../../components/files";
import { Area, Field, Form } from "../../../components/form";
import { Pill } from "../../../components/pill";
import { ApiError, get, send, type OutsideCheck, type OutsideRecord } from "../../../lib/api-client";
import { eyeNote } from "../../../lib/claim-text";
import { naira } from "../../../lib/coverage-text";
import { answerText, outsideEvent, outsideNext, outsideSays, ownRecord, ownRecordNote, refusalText, wayText } from "../../../lib/outside-text";

export function OutsideDetail({ id }: { id: string }) {
  return <Only roles={["ProviderAdmin", "ProviderClerk"]} duties={["InsuranceDesk"]}>{() => <Detail id={id} />}</Only>;
}

function Detail({ id }: { id: string }) {
  const [record, setRecord] = useState<OutsideRecord | null>(null);
  const [problem, setProblem] = useState<string | null>(null);
  const path = `/outside-records/${encodeURIComponent(id)}`;
  const load = useCallback(() => {
    get<OutsideRecord>(path).then(setRecord, (error: unknown) => setProblem(error instanceof ApiError && error.status === 404 ? "This record was not found." : "Please try again."));
  }, [path]);
  useEffect(load, [load]);
  if (problem) return <p role="alert">{problem} <Link href="/outside">Outside insurers</Link></p>;
  if (!record) return <Loading />;
  const { summary: r } = record;
  const says = outsideSays(r);
  const isOpen = r.state !== "Ended";
  return (
    <>
      <nav className="crumbs" aria-label="Back"><Link href="/outside">Back to outside insurers</Link></nav>
      <p className="notice"><strong>{ownRecord}.</strong> {ownRecordNote}</p>
      <div className="panel">
        <div className="card-head"><h2>{answerText[r.answer]}</h2><Pill tone={says.tone}>{says.text}</Pill></div>
        <p><strong>Next:</strong> {outsideNext(r)}</p>
        {record.reason && <p>Reason: {record.reason}</p>}
        <dl className="facts">
          <div><dt>Insurer</dt><dd>{r.insurer}</dd></div><div><dt>Patient</dt><dd>{r.patientNumber}, {r.initials}</dd></div><div><dt>Day of care</dt><dd>{r.serviceDate}</dd></div>
          {r.answer !== "No" && <><div><dt>Amount named</dt><dd>{naira(r.amount)}</dd></div><div><dt>Good until</dt><dd>{r.validUntil}</dd></div></>}
          <div><dt>Insurer&apos;s number</dt><dd>{record.reference ?? "None was given"}</dd></div><div><dt>How</dt><dd>{wayText[r.way]}</dd></div><div><dt>Answered by</dt><dd>{record.answeredBy}</dd></div>
          {record.askedAt && <div><dt>Asked at</dt><dd>{new Date(record.askedAt).toLocaleString()}</dd></div>}
          <div><dt>Answered at</dt><dd>{new Date(record.answeredAt).toLocaleString()}</dd></div><div><dt>Written down by</dt><dd>{record.recordedBy}</dd></div>
        </dl>
        {record.refusal && <p>Why not everything: {refusalText[record.refusal]}</p>}
        <h3>Services</h3>
        <ul>{record.services.map((s, i) => <li key={i}>{s.quantity} × {s.description}{eyeNote(s.eye) && `, ${eyeNote(s.eye)}`}</li>)}</ul>
      </div>
      <Files title="Proof" empty="No document. A telephone answer often has none." path={`${path}/files`} files={record.files} canAdd={record.canTakeFiles && record.files.length < 5} canScan={isOpen} onChange={load}
        hint="A letter, an email or a picture of the portal, as PDF, JPG or PNG, up to 10 MB. Fictional documents only. Safe proof cannot be taken away again, and whoever adds it cannot check the record." />
      {r.iCanCheck && <Check record={record} path={path} onChange={load} />}
      {isOpen && (
        <div className="panel"><h2>Something wrong?</h2>
          {r.state !== "Doubted" && (
            <details><summary>Mark as doubtful</summary>
              <Form button="Mark as doubtful" onSend={async ({ reason }) => { await send("POST", `${path}/doubt`, { version: record.version, reason }); load(); }}>
                <Area label="What does not fit?" name="reason" maxLength={500} hint="Your colleagues read this. No patient details." /></Form></details>)}
          <details><summary>End this record</summary>
            <Form button="End this record" onSend={async ({ reason }) => {
              if (!await confirmFirst("End this record? It stays readable but cannot be used again.", "Yes, end it")) return;
              await send("POST", `${path}/end`, { version: record.version, reason });
              load();
            }}><Area label="Why?" name="reason" maxLength={500} hint="For example: written down by mistake, or no longer valid." /></Form></details>
        </div>)}
      <div className="panel"><h2>What happened so far</h2>
        <ol className="timeline">{record.history.map((e) => <li key={e.at}><strong>{outsideEvent(e)}</strong>{e.reason && <p className="small-note">{e.reason}</p>}<time dateTime={e.at}>{new Date(e.at).toLocaleString()}</time></li>)}</ol></div>
    </>
  );
}

function Check({ record, path, onChange }: { record: OutsideRecord; path: string; onChange: () => void }) {
  const [how, setHow] = useState<OutsideCheck | "">("");
  return (
    <div className="panel"><h2>Check it</h2>
      <p>A colleague wrote this down. Compare the insurer&apos;s number, the services, the amount and the last day.</p>
      <Form button="I checked it, everything fits" onSend={async (v) => {
        await send("POST", `${path}/check`, { version: record.version, how: v.how, spokeTo: v.spokeTo || null, spokeAt: v.spokeAt ? new Date(v.spokeAt).toISOString() : null });
        onChange();
      }}>
        <label className="field"><span>How did you check?</span>
          <select name="how" required value={how} onChange={(e) => setHow(e.target.value as OutsideCheck)}><option value="" disabled>Please choose</option>
            {record.summary.hasDocument && <option value="ComparedDocument">I compared the document</option>}
            <option value="LookedInPortal">I looked in the insurer&apos;s portal</option><option value="CalledBack">I called the insurer back</option></select></label>
        {how === "CalledBack" && <>
          <Field label="Who answered your call?" name="spokeTo" minLength={2} maxLength={100} hint="Use a made-up name." />
          <Field label="When did you call?" name="spokeAt" type="datetime-local" /></>}
      </Form>
    </div>
  );
}
