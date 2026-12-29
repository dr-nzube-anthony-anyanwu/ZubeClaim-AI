"use client";

import Link from "next/link";
import { useCallback, useEffect, useState } from "react";
import { Form, Area } from "../../../components/form";
import { Table } from "../../../components/table";
import { ApiError, get, send, type Claim, type Hints as Found, type Me } from "../../../lib/api-client";
import { actionsFor, findingText, reasonText, stateText } from "../../../lib/claim-text";
import { naira } from "../../../lib/coverage-text";
import { needsAnswer } from "../../../lib/hint-text";
import { Documents } from "./documents";
import { DecisionForm } from "./decision-form";
import { Hints } from "./hints";
import { Summary } from "./summary";
import { ContentEditor } from "./content-editor";

export function ClaimDetail({ id }: { id: string }) {
  const [claim, setClaim] = useState<Claim | null>(null);
  const [role, setRole] = useState<string | null>(null);
  const [problem, setProblem] = useState<string | null>(null);
  const [found, setFound] = useState<Found | null>(null);
  const [looks, setLooks] = useState(0);
  const path = `/claims/${encodeURIComponent(id)}`;

  const load = useCallback(() => {
    Promise.all([get<Me>("/me"), get<Claim>(path)]).then(([me, found]) => {
      setRole(me.organization?.role ?? "");
      setClaim(found);
    }, (error: unknown) => setProblem(error instanceof ApiError && error.status === 404 ? "This claim was not found." : "Please sign in, or try again."));
  }, [path]);
  useEffect(load, [load]);

  // Hints arrive a few seconds after submission. They are extra: if they cannot be loaded, the page works without them.
  const loadHints = useCallback(() => { get<Found>(`${path}/hints`).then(setFound, () => setFound(null)); }, [path]);
  const seesHints = role === "ClaimsReviewer" || role === "Auditor";
  useEffect(() => { if (seesHints) loadHints(); }, [seesHints, loadHints]);
  const checking = found?.state === "Waiting" || found?.state === "Running";
  useEffect(() => {
    if (!checking || looks >= 12) return;
    const timer = setTimeout(() => { setLooks(looks + 1); loadHints(); }, 5000);
    return () => clearTimeout(timer);
  }, [checking, looks, loadHints]);

  if (problem) return <p role="alert">{problem} <Link href="/claims">All claims</Link></p>;
  if (!claim || role === null) return <p role="status">Loading</p>;

  const actions = actionsFor(role, claim.state, claim.isMine, claim.isAccepted, claim.decisions[claim.decisions.length - 1]?.byMe);
  const current = claim.revisions[claim.revisions.length - 1];
  const question = claim.state === "NeedsInformation" ? claim.history.findLast((e) => e.state === "NeedsInformation")?.note : null;
  // After a question the next revision does not exist until the clinic changes something.
  const openRevision = claim.state === "NeedsInformation" && current?.submittedAt ? current.number + 1 : current?.number ?? 1;
  const step = (name: string, extra: object = {}) => send("POST", `${path}/${name}`, { version: claim.version, ...extra }).then(load);

  return (
    <>
      <p><Link href="/claims">All claims</Link></p>
      <div className="split">
      <div>
      <div className="panel">
        <h2>{stateText[claim.state]}</h2>
        <p>Member {claim.memberNumber}, plan {claim.planName}, service date {claim.serviceDate}, with {claim.partner}</p>
        {claim.limitLeft !== null && <p>Left of the yearly limit: {naira(claim.limitLeft)}</p>}
        {question && <div className="answer no"><h3>Question from the insurer</h3><p>{question}</p></div>}
        {actions.includes("take") && <Form button="Take this claim" onSend={() => step("take")}><p>You will be the only reviewer working on it.</p></Form>}
      </div>

      {actions.includes("edit")
        ? <ContentEditor key={claim.version} claim={claim} revision={current} onSaved={load} />
        : claim.revisions.map((r) => <Revision key={r.number} claim={claim} number={r.number} />).reverse()}
      <Documents claim={claim} canAdd={actions.includes("edit")} onChange={load} />
      {seesHints && <Summary claimId={claim.id} canAsk={role === "ClaimsReviewer"} />}
      {found && <Hints claimId={claim.id} found={found} canAnswer={actions.includes("decide")} onChange={loadHints} />}

      {claim.decisions.map((d) => (
        <div className="panel" key={d.round}>
          <h2>Decision {d.round}: {stateText[d.outcome]}</h2>
          <p>{reasonText[d.reason]}{d.note && `. ${d.note}`}</p>
          <p>Claimed {naira(d.submitted)}, allowed {naira(d.allowed)}: insurer pays {naira(d.insurerPays)}, member pays {naira(d.memberPays)}.</p>
          {d.needsSecondApproval && <p>Second reviewer: {d.secondReviewerAgreed === null ? "not answered yet" : d.secondReviewerAgreed ? "agreed" : `sent it back. ${d.secondReviewerNote}`}</p>}
        </div>))}
      {claim.payments.map((p) => (
        <div className="panel" key={p.reference}>
          <h2>{p.isReversal ? "Payment taken back" : "Paid"} (simulated)</h2>
          <p>{naira(p.amount)}, reference {p.reference}, {new Date(p.completedAt).toLocaleString()}. No real money moved.</p>
        </div>))}
      <div className="panel"><h2>History</h2>
        <ol>{claim.history.map((e, i) => <li key={i}>{new Date(e.at).toLocaleString()}: {stateText[e.state]}{e.byUs ? " (by us)" : e.byMember ? " (by the member)" : ""}{e.note && `. "${e.note}"`}</li>)}</ol></div>
      </div>
      <div className="side">
      {actions.includes("submit") && (
        <div className="panel">
          <h2>{claim.state === "Draft" ? "Submit" : "Send your answer"}</h2>
          <Form button="Submit to the insurer" onSend={async () => { await send("POST", `${path}/submit`, { revision: openRevision }); load(); }}>
            <p>Total {naira(current?.total ?? "0")}. Save your changes first. After you submit, this version cannot be changed.</p>
          </Form>
          {actions.includes("cancel") && <Form button="Cancel this claim" onSend={async () => { if (window.confirm("Cancel this claim? This cannot be undone.")) await step("cancel"); }}><span /></Form>}
        </div>
      )}
      {actions.includes("decide") && current && (found && needsAnswer(found.hints)
        ? <div className="panel"><h2>Decide</h2><p>Answer the marked hints first. You are then free to approve or refuse.</p></div>
        : <DecisionForm claim={claim} revision={current} onDone={load} />)}
      {actions.includes("confirm") && (
        <div className="panel"><h2>Second approval</h2>
          <p>The insurer would pay a large amount, so two reviewers must agree. The clinic does not see the decision yet.</p>
          <Form button="I agree" onSend={() => step("confirm", { agreed: true, note: null })}><span /></Form>
          <Form button="Send it back" onSend={({ note }) => step("confirm", { agreed: false, note })}><Area label="What should be looked at again?" name="note" /></Form></div>
      )}
      {actions.includes("ask") && (
        <div className="panel"><h2>Ask the clinic</h2>
          <Form button="Send question" onSend={({ message }) => step("ask", { message })}><Area label="What do you need?" name="message" /></Form></div>
      )}
      {actions.includes("release") && <div className="panel"><Form button="Hand back to the queue" onSend={() => step("release")}><p>Another reviewer can then take it.</p></Form></div>}
      {actions.includes("accept") && (
        <div className="panel"><h2>Accept this decision</h2>
          <Form button="Accept" onSend={async () => { if (window.confirm("Accept this amount? Your clinic can then no longer appeal. The member still can, until payment starts.")) await step("accept"); }}>
            <p>The insurer can then pay. If you do nothing, it can pay after 14 days.</p></Form></div>
      )}
      {actions.includes("appeal") && (
        <div className="panel"><h2>Ask for a second look</h2>
          <Form button="Appeal" onSend={({ message }) => step("appeal", { message })}>
            <p>A different reviewer will decide. The first decision stays on record.</p><Area label="Why should it be looked at again?" name="message" /></Form></div>
      )}
      </div>
      </div>
    </>
  );
}

function Revision({ claim, number }: { claim: Claim; number: number }) {
  const revision = claim.revisions.find((r) => r.number === number)!;
  const forInsurer = revision.lines.some((l) => l.most !== null);
  return (
    <div className="panel">
      <h2>{claim.revisions.length > 1 ? `Version ${revision.number}` : "Services"}</h2>
      <Table label="Services">
        <thead><tr><th scope="col">Service</th><th scope="col">Quantity</th><th scope="col">Price</th><th scope="col">Amount</th>{forInsurer && <><th scope="col">Plan says</th><th scope="col">At most</th></>}</tr></thead>
        <tbody>{revision.lines.map((l) => (
          <tr key={l.id}><td>{l.serviceCode}, {l.description}</td><td>{l.quantity}</td><td>{naira(l.unitPrice)}</td><td>{naira(l.amount)}</td>
            {forInsurer && <><td>{l.finding && findingText[l.finding]}</td><td>{l.most && naira(l.most)}</td></>}</tr>))}</tbody>
      </Table>
      <p>Total {naira(revision.total)}</p>
      {revision.note && <p>Note: {revision.note}</p>}
    </div>
  );
}
