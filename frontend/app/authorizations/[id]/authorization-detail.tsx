"use client";

import Link from "next/link";
import { useCallback, useEffect, useState } from "react";
import { Loading, Only } from "../../../components/app-frame";
import { confirmFirst } from "../../../components/confirm";
import { Files } from "../../../components/files";
import { Area, Field, Form } from "../../../components/form";
import { Pill } from "../../../components/pill";
import { Table } from "../../../components/table";
import { ApiError, get, send, type Authorization } from "../../../lib/api-client";
import { authorizationActions, authorizationText, authorizationTone, clockText, goodFor, isWaiting } from "../../../lib/authorization-text";
import { roomsLeft } from "../../../lib/benefit-text";
import { eyeNote, findingText } from "../../../lib/claim-text";
import { naira } from "../../../lib/coverage-text";
import { newestOnly } from "../../../lib/newest-only";
import { TreatedForm, TreatedNotes, WithdrawPanel } from "./waiting";

export function AuthorizationDetail({ id }: { id: string }) {
  return (
    <Only roles={["ProviderAdmin", "ProviderClerk", "InsurerAdmin", "ClaimsReviewer", "Auditor"]} duties={["InsuranceDesk"]}>
      {({ organization }) => <Detail id={id} role={organization!.role} />}
    </Only>
  );
}

function Detail({ id, role }: { id: string; role: string }) {
  const [request, setRequest] = useState<Authorization | null>(null);
  const [problem, setProblem] = useState<string | null>(null);
  const [asks] = useState(newestOnly);
  const path = `/authorizations/${encodeURIComponent(id)}`;
  const load = useCallback(() => {
    asks(get<Authorization>(path), setRequest, (error: unknown) => setProblem(error instanceof ApiError && error.status === 404 ? "This request was not found." : "Please try again."));
  }, [path, asks]);
  useEffect(load, [load]);
  // When the insurer's time ends while this page is open, ask once more. Only the server knows whether it is over.
  const dueAt = request?.summary.clock?.isOver ? null : request?.summary.clock?.dueAt;
  useEffect(() => {
    if (!dueAt) return;
    const later = setTimeout(load, Math.max(5000, new Date(dueAt).getTime() - Date.now() + 2000));
    return () => clearTimeout(later);
  }, [dueAt, load]);
  if (problem) return <p role="alert">{problem} <Link href="/authorizations">All requests</Link></p>;
  if (!request) return <Loading />;

  const { summary, decisions } = request;
  const last = decisions[decisions.length - 1];
  const actions = authorizationActions(role, summary.state, summary.isMine, summary.isUsed, last?.byMe);
  const approved = summary.state === "Approved" || summary.state === "PartiallyApproved";
  const question = summary.state === "NeedsInformation" ? request.history.findLast((e) => e.state === "NeedsInformation")?.note : null;
  const step = (name: string, extra: object = {}) => send("POST", `${path}/${name}`, { version: request.version, ...extra }).then(load);
  const isClinic = role === "ProviderAdmin" || role === "ProviderClerk";
  const time = clockText(summary);
  const pauses = summary.clock?.pauses ?? 0;
  const waits = isWaiting(summary.state) || summary.state === "NeedsInformation";
  const forInsurer = request.lines.some((l) => l.most !== null);

  return (
    <>
      <nav className="crumbs" aria-label="Back"><Link href="/authorizations">All requests</Link></nav>
      <div className="split">
        <div>
          <div className="panel">
            <div className="card-head"><h2>{authorizationText[summary.state]}</h2><Pill tone={authorizationTone[summary.state]}>{summary.code ?? "No code yet"}</Pill></div>
            {time && <p><Pill tone={time.tone}>{time.text}</Pill> <span className="small-note">Time to answer, set by the insurer: {summary.clock!.hours} {summary.clock!.hours === 1 ? "hour" : "hours"}.{pauses > 0 && ` Paused ${pauses === 1 ? "once" : `${pauses} times`} for a question.`}</span></p>}
            <TreatedNotes request={request} canChange={isClinic} path={path} onChange={load} />
            {summary.clock?.isOver && waits && !summary.isTreated && <div className="answer unsure"><h3>No answer in time</h3><p>{isClinic ? "Call the insurer. Urgent care never waits. No answer is not an approval." : "The clinic and the patient see this too. Please answer as soon as you can."}</p></div>}
            {summary.state === "Withdrawn" && <div className="answer no"><h3>Do not use this approval any more</h3><p>{request.history.findLast((e) => e.state === "Withdrawn")?.note}</p></div>}
            {approved && <div className="answer yes"><h3>Code {summary.code}</h3><p>{goodFor(summary)}.</p><p>This is not a payment. The insurer still decides the claim.</p></div>}
            <dl className="facts">
              <div><dt>Member</dt><dd>{summary.memberNumber}</dd></div><div><dt>Plan</dt><dd>{request.planName}</dd></div>
              <div><dt>Treatment</dt><dd>{summary.treatmentDate}</dd></div><div><dt>With</dt><dd>{summary.partner}</dd></div>
              {request.validFrom && <div><dt>For treatment</dt><dd>{request.validFrom} to {summary.validUntil}</dd></div>}
              {request.limitLeft !== null && <div><dt>Left of the yearly limit</dt><dd>{naira(request.limitLeft)}</dd></div>}
            </dl>
            {request.claimId && role !== "Auditor" && role !== "InsurerAdmin" && <p><Link href={`/claims/${request.claimId}`}>Open the claim that uses it</Link></p>}
            {question && <div className="answer unsure"><h3>Question from the insurer</h3><p>{question}</p></div>}
            {actions.includes("take") && <Form button="Take this request" onSend={() => step("take")}><p>You will be the only reviewer working on it.</p></Form>}
          </div>
          <div className="panel">
            <h2>What the clinic asks for</h2>
            <Table label="Services">
              <thead><tr><th scope="col">Service</th><th scope="col">Pieces</th><th scope="col">Price</th><th scope="col">Amount</th>{forInsurer && <><th scope="col">Plan says</th><th scope="col">At most</th></>}</tr></thead>
              <tbody>{request.lines.map((l) => (
                <tr key={l.id}><td>{l.description}<p className="small-note">{l.serviceCode}{eyeNote(l.eye) && `. ${eyeNote(l.eye)}`}</p></td><td>{l.quantity}</td><td className="amount">{naira(l.unitPrice)}</td><td className="amount">{naira(l.amount)}</td>
                  {forInsurer && <><td>{l.finding && <Pill tone={l.finding === "None" ? "good" : "warning"}>{findingText[l.finding]}</Pill>}</td><td className="amount">{l.most && naira(l.most)}</td></>}</tr>))}</tbody>
            </Table>
            {roomsLeft(request.lines, "request").map((text) => <p className="small-note" key={text}>{text}</p>)}
            {request.overlaps.length > 0 && (
              <div className="answer unsure"><h3>May be the same thing twice</h3>
                <ul>{request.overlaps.map((o, i) => <li key={i}>{o.serviceCode}: {o.otherRequest
                  ? <>also asked for treatment on {o.otherTreatment}. <Link href={`/authorizations/${o.otherRequest}`}>Open the other request</Link></>
                  : "another service in this request covers the same eye or the same part of the glasses."}</li>)}</ul>
                <p>There can be a good reason. Please look, then decide.</p></div>)}
            <p>Reason: {request.reason}</p>
            {request.lateReason && <p>Asked after treatment, because: {request.lateReason}</p>}
          </div>
          {decisions.map((d) => (
            <div className="panel" key={d.round}>
              <h2>Decision {d.round}: {authorizationText[d.outcome]}</h2>
              {d.note && <p>{d.note}</p>}
              <Table label={`Decision ${d.round}`}>
                <thead><tr><th scope="col">Service</th><th scope="col">Pieces</th><th scope="col">Up to</th><th scope="col">Insurer pays</th><th scope="col">Patient pays</th></tr></thead>
                <tbody>{d.lines.map((l) => (
                  <tr key={l.lineId}><td>{request.lines.find((x) => x.id === l.lineId)?.description}</td><td>{l.units}</td><td className="amount">{naira(l.allowed)}</td><td className="amount">{naira(l.insurerPays)}</td><td className="amount">{naira(l.memberPays)}</td></tr>))}</tbody>
              </Table>
              {d.needsSecondApproval && <p>Second reviewer: {d.secondReviewerAgreed === null ? "not answered yet" : d.secondReviewerAgreed ? "agreed" : `sent it back. ${d.secondReviewerNote}`}</p>}
            </div>))}
          {(isClinic || role === "ClaimsReviewer") && (waits || request.files.length > 0) && (
            <Files title="Files" empty="No files." path={`${path}/files`} files={request.files} canAdd={isClinic && waits} canScan={isClinic} onChange={load}
              hint="PDF, PNG or JPEG, up to 10 MB, at most five. Only what the insurer needs. Only your insurance desk and this insurer's reviewers can open them. A safe file cannot be removed." />)}
          <div className="panel"><h2>History</h2>
            <ol className="timeline">{request.history.map((e, i) => <li key={i}><strong>{e.state !== "Requested" ? authorizationText[e.state] : i === 0 ? "Request sent" : "Answered"}{e.byUs ? " (by us)" : ""}</strong><time dateTime={e.at}>{new Date(e.at).toLocaleString()}</time>{e.note && <p>&quot;{e.note}&quot;</p>}</li>)}</ol></div>
        </div>
        <div className="side">
          {actions.includes("answer") && <div className="panel"><h2>Answer</h2><Form button="Send answer" onSend={({ message }) => step("answer", { message })}><Area label="Your answer" name="message" /></Form></div>}
          {actions.includes("decide") && (
            <div className="panel"><h2>Decide</h2>
              <Form button="Record decision" onSend={async (values) => {
                if (!await confirmFirst("Record this decision? It cannot be edited afterwards.", "Yes, record it")) return;
                await step("decisions", { note: values.note || null, lines: request.lines.map((l) => ({ lineId: l.id, allowed: values[`allowed-${l.id}`] })) });
              }}>
                <p>An approval sets this benefit aside for the patient. To refuse a service, allow 0.</p>
                {roomsLeft(request.lines, "request").map((text) => <p className="small-note" key={text}>{text}</p>)}
                {request.lines.map((l) => (
                  <Field key={l.id} label={`Allow for ${l.description}${eyeNote(l.eye) && `, ${eyeNote(l.eye)}`}, asked ${naira(l.amount)}`} name={`allowed-${l.id}`} inputMode="decimal" pattern="\d{1,13}(\.\d{1,2})?" defaultValue={l.suggested ?? "0"}
                    hint={`${l.finding ? findingText[l.finding] : ""}. The plan allows at most ${naira(l.most ?? "0")}.`} />))}
                <Area label="Explanation for the clinic and the patient" name="note" required={false} hint="Needed when you allow less than was asked." />
              </Form></div>)}
          {actions.includes("confirm") && (
            <div className="panel"><h2>Second approval</h2>
              <p>The insurer would pay a large amount, so two reviewers must agree. The clinic does not see the decision yet.</p>
              <Form button="I agree" onSend={() => step("confirm", { agreed: true, note: null })}><span /></Form>
              <Form button="Send it back" onSend={({ note }) => step("confirm", { agreed: false, note })}><Area label="What should be looked at again?" name="note" /></Form></div>)}
          {actions.includes("ask") && <div className="panel"><h2>Ask the clinic</h2><Form button="Send question" onSend={({ message }) => step("ask", { message })}><Area label="What do you need?" name="message" /></Form></div>}
          {actions.includes("release") && <div className="panel"><Form button="Hand back to the queue" onSend={() => step("release")}><p>Another reviewer can then take it.</p></Form></div>}
          {isClinic && isWaiting(summary.state) && !summary.isTreated && !request.lateReason && <TreatedForm isOver={summary.clock?.isOver ?? false} path={path} onChange={load} />}
          <WithdrawPanel request={request} isReviewer={role === "ClaimsReviewer"} step={step} />
          {actions.includes("cancel") && (
            <div className="panel"><h2>No longer needed?</h2>
              <Form button="Cancel this request" onSend={async () => { if (await confirmFirst("Cancel this request? This cannot be undone.", "Yes, cancel it")) await step("cancel"); }}>
                <p>{approved ? "The benefit is then free again for the patient." : "The insurer then stops working on it."}</p></Form></div>)}
        </div>
      </div>
    </>
  );
}
