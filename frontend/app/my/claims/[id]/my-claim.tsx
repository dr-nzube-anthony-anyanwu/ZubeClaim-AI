"use client";

import Link from "next/link";
import { useCallback, useEffect, useState } from "react";
import { Loading, Only } from "../../../../components/app-frame";
import { Pill } from "../../../../components/pill";
import { Table } from "../../../../components/table";
import { Area, Form } from "../../../../components/form";
import { ApiError, get, send, type MyClaim } from "../../../../lib/api-client";
import { eyeNote, memberStateText, reasonText } from "../../../../lib/claim-text";
import { recordsOf, stepBy } from "../../../../lib/family-text";
import { naira } from "../../../../lib/coverage-text";
import { claimTone } from "../../../../lib/status-tone";

/** The person's own claim, or the claim of a child. The API answers only if the child is linked to this person. */
export function MyClaimDetail({ id, child = null }: { id: string; child?: string | null }) {
  return <Only member>{() => <Detail id={id} child={child} />}</Only>;
}

function Detail({ id, child }: { id: string; child: string | null }) {
  const [mine, setMine] = useState<MyClaim | null>(null);
  const [problem, setProblem] = useState<string | null>(null);
  const back = recordsOf(child);
  const path = `${back}/claims/${encodeURIComponent(id)}`;
  const load = useCallback(() => {
    get<MyClaim>(path).then(setMine, (error: unknown) =>
      setProblem(error instanceof ApiError && error.status === 404 ? "This claim was not found." : "Please try again."));
  }, [path]);
  useEffect(load, [load]);

  if (problem) return <p role="alert">{problem} <Link href={back}>Go back</Link></p>;
  if (!mine) return <Loading />;
  const { claim } = mine;
  return (
    <>
      <nav className="crumbs" aria-label="Back"><Link href={back}>{child ? "Back to your child's cover" : "Back to my cover"}</Link></nav>
      <div className="panel">
        <div className="card-head"><h2>{memberStateText[claim.state]}</h2><Pill tone={claimTone[claim.state]}>Total {naira(claim.total)}</Pill></div>
        <dl className="facts"><div><dt>Clinic</dt><dd>{claim.clinic}</dd></div><div><dt>Date</dt><dd>{claim.serviceDate}</dd></div><div><dt>Plan</dt><dd>{claim.planName}</dd></div><div><dt>Insurer</dt><dd>{claim.insurer}</dd></div></dl>
        <Table label="Services">
          <thead><tr><th scope="col">Service</th><th scope="col">Quantity</th><th scope="col">Amount</th></tr></thead>
          <tbody>{mine.lines.map((l, i) => <tr key={i}><td>{l.description}{eyeNote(l.eye) && <p className="small-note">{eyeNote(l.eye)}</p>}</td><td>{l.quantity}</td><td>{naira(l.amount)}</td></tr>)}</tbody>
        </Table>
      </div>
      {mine.decisions.map((d) => (
        <div className="panel" key={d.number}>
          <h2>Decision {d.number}: {memberStateText[d.outcome]}</h2>
          <p>{reasonText[d.reason]}{d.note && `. ${d.note}`}</p>
          <p>Your insurer pays {naira(d.insurerPays)}. You pay {naira(d.memberPays)}.</p>
          <p className="small-note">Your part is of the amount the insurer allowed. If the clinic charged more than that, ask it about the rest.</p>
        </div>))}
      {mine.payments.map((p) => (
        <div className="panel" key={p.at}>
          <h2>{p.isReversal ? "Payment taken back" : "Clinic paid"} (simulated)</h2>
          <p>{naira(p.amount)}, {new Date(p.at).toLocaleString()}. No real money moved.</p>
        </div>))}
      {claim.mayAppeal && (
        <div className="panel">
          <h2>Not satisfied? Ask for a second look</h2>
          <Form button="Appeal" onSend={async ({ message }) => { await send("POST", `${path}/appeal`, { version: claim.version, message }); load(); }}>
            <p>A different reviewer will decide. You can appeal until the insurer starts the payment.{claim.clinicAccepted && " Your clinic accepted the decision, but you can still appeal."}{child && " The record will say that a parent or guardian appealed for the child."}</p>
            <Area label="Why should it be looked at again?" name="message" hint="The insurer and the clinic will read this." />
          </Form>
        </div>
      )}
      <div className="panel"><h2>What happened so far</h2>
        <ol className="timeline">{mine.steps.map((s) => <li key={s.at}><strong>{memberStateText[s.state]}{stepBy(s)}</strong><time dateTime={s.at}>{new Date(s.at).toLocaleString()}</time></li>)}</ol></div>
    </>
  );
}
