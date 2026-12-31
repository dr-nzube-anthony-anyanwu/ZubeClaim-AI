"use client";

import Link from "next/link";
import { useCallback, useEffect, useState } from "react";
import { Loading } from "../../../components/app-frame";
import { confirmFirst } from "../../../components/confirm";
import { Form } from "../../../components/form";
import { Pill } from "../../../components/pill";
import { ApiError, get, send, type ClaimMoney } from "../../../lib/api-client";
import { stateText } from "../../../lib/claim-text";
import { naira } from "../../../lib/coverage-text";
import { claimTone } from "../../../lib/status-tone";

/** For billing: numbers and decisions. Services, reasons, notes and documents stay at the insurance desk, and the API does not send them. */
export function ClaimMoneyDetail({ id }: { id: string }) {
  const [claim, setClaim] = useState<ClaimMoney | null>(null);
  const [problem, setProblem] = useState<string | null>(null);
  const path = `/claims/${encodeURIComponent(id)}`;
  const load = useCallback(() => {
    get<ClaimMoney>(`${path}/money`).then(setClaim, (error: unknown) => setProblem(error instanceof ApiError && error.status === 404 ? "This claim was not found." : "Please try again."));
  }, [path]);
  useEffect(load, [load]);
  if (problem) return <p role="alert">{problem} <Link href="/claims">All claims</Link></p>;
  if (!claim) return <Loading />;
  return (
    <>
      <nav className="crumbs" aria-label="Back"><Link href="/claims">All claims</Link></nav>
      <div className="panel">
        <div className="card-head"><h2>Total {naira(claim.total)}</h2><Pill tone={claimTone[claim.state]}>{stateText[claim.state]}</Pill></div>
        <dl className="facts"><div><dt>Member</dt><dd>{claim.memberNumber}</dd></div><div><dt>Insurer</dt><dd>{claim.partner}</dd></div><div><dt>Service date</dt><dd>{claim.serviceDate}</dd></div></dl>
        <p className="small-note">You see the amounts. Services, reasons and documents are with the insurance desk.</p>
      </div>
      {claim.decisions.map((d) => (
        <div className="panel" key={d.number}>
          <h2>Decision {d.number}: {stateText[d.outcome]}</h2>
          <dl className="sum"><div><dt>Asked for</dt><dd>{naira(d.submitted)}</dd></div><div><dt>Allowed</dt><dd>{naira(d.allowed)}</dd></div><div><dt>Insurer pays</dt><dd>{naira(d.insurerPays)}</dd></div><div><dt>Patient pays</dt><dd>{naira(d.memberPays)}</dd></div></dl>
        </div>))}
      {claim.state === "PartiallyApproved" && (claim.isAccepted ? <div className="panel"><h2>Accepted</h2><p>Your clinic accepted this amount.</p></div> : (
        <div className="panel"><h2>Accept this amount?</h2>
          <Form button="Accept" onSend={async () => {
            if (!await confirmFirst("Accept this amount? Your clinic can then no longer appeal. The member still can, until payment starts.", "Yes, accept")) return;
            await send("POST", `${path}/accept`, { version: claim.version });
            load();
          }}><p>If you do not agree, ask the insurance desk to appeal instead.</p></Form></div>))}
      {claim.payments.map((p) => (
        <div className="panel" key={p.completedAt}><h2>{p.isReversal ? "Payment taken back" : "Paid"} (simulated)</h2><p>{naira(p.amount)}, {new Date(p.completedAt).toLocaleString()}, reference {p.reference}.</p></div>))}
    </>
  );
}
