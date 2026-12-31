"use client";

import Link from "next/link";
import { Only } from "../../components/app-frame";
import { confirmFirst } from "../../components/confirm";
import { Field, Form } from "../../components/form";
import { State, useList } from "../../components/list";
import { Pill } from "../../components/pill";
import { Table } from "../../components/table";
import { send, type OutsideInsurer, type OutsideSummary } from "../../lib/api-client";
import { naira } from "../../lib/coverage-text";
import { answerText, outsideSays, ownRecord, ownRecordNote } from "../../lib/outside-text";

export function OutsideList() {
  return <Only roles={["ProviderAdmin", "ProviderClerk"]} duties={["InsuranceDesk"]}>{({ organization }) => <Outside isAdministrator={organization?.role === "ProviderAdmin"} />}</Only>;
}

function Outside({ isAdministrator }: { isAdministrator: boolean }) {
  const records = useList<OutsideSummary>("/outside-records");
  const insurers = useList<OutsideInsurer>("/outside-insurers");
  return (
    <>
      <p className="notice"><strong>{ownRecord}.</strong> {ownRecordNote} Use made-up data only.</p>
      <div className="panel">
        <h2>Answers you wrote down</h2>
        <p>For insurers that do not use ZubeClaim and answer by telephone, email, letter or their own portal.{insurers.items && insurers.items.length > 0 && <> <Link href="/outside/new">Write down an answer</Link></>}</p>
        <State {...records} empty="Nothing written down yet." />
        {records.items && records.items.length > 0 && (
          <Table label="Answers of outside insurers">
            <thead><tr><th scope="col">Patient</th><th scope="col">Status</th><th scope="col">Answer</th><th scope="col">Insurer</th><th scope="col">Day of care</th><th scope="col">Amount</th></tr></thead>
            <tbody>{records.items.map((r) => (
              <tr key={r.id}><td><Link href={`/outside/${r.id}`}>{r.patientNumber}, {r.initials}</Link></td><td><Pill tone={outsideSays(r).tone}>{outsideSays(r).text}</Pill></td><td>{answerText[r.answer]}</td>
                <td>{r.insurer}</td><td>{r.serviceDate}</td><td className="amount">{r.answer === "No" ? "None" : naira(r.amount)}</td></tr>))}</tbody>
          </Table>)}
        {records.items?.length === 200 && <p className="small-note">Only the newest 200 are loaded here.</p>}
      </div>
      <div className="panel">
        <h2>Your list of outside insurers</h2>
        <State {...insurers} empty={isAdministrator ? "None yet. Add the first one." : "None yet. Your administrator adds them."} />
        {insurers.items && insurers.items.length > 0 && <ul className="files">{insurers.items.map((i) => (
          <li key={i.id}><span className="file-name">{i.name}</span>
            {isAdministrator && <Form button="Take off the list" onSend={async () => {
              if (!await confirmFirst(`Take ${i.name} off the list? Answers you wrote down stay.`, "Yes, take it off")) return;
              await send("POST", `/outside-insurers/${i.id}/close`);
              insurers.load();
            }}><span /></Form>}</li>))}</ul>}
        {isAdministrator && (
          <Form button="Add insurer" onSend={async ({ name }) => { await send("POST", "/outside-insurers", { name }); insurers.load(); return "Added."; }}>
            <Field label="Name" name="name" maxLength={100} hint="A made-up name that starts with ZC-Fictional. Real insurers are not allowed yet." /></Form>)}
      </div>
    </>
  );
}
