"use client";

import Link from "next/link";
import { useRouter } from "next/navigation";
import { useCallback, useEffect, useState } from "react";
import { Loading, Only } from "../../../components/app-frame";
import { confirmFirst } from "../../../components/confirm";
import { Area, Form } from "../../../components/form";
import { Pill } from "../../../components/pill";
import { Table } from "../../../components/table";
import { ApiError, get, send, type Eligibility, type Visit, type VisitLine, type VisitService } from "../../../lib/api-client";
import { authorizationText, authorizationTone } from "../../../lib/authorization-text";
import { eyeNote, stateText } from "../../../lib/claim-text";
import { explain, naira } from "../../../lib/coverage-text";
import { newestOnly } from "../../../lib/newest-only";
import { claimTone } from "../../../lib/status-tone";
import { frontDeskNext, isLate, nextStep, stillToAsk, visitSays } from "../../../lib/visit-text";
import { VisitEditor } from "./visit-editor";

export function VisitDetail({ id }: { id: string }) {
  return <Only roles={["ProviderAdmin", "ProviderClerk"]} duties={["FrontDesk", "InsuranceDesk"]}>{({ organization }) => <Detail id={id} isInsuranceDesk={organization!.duties.includes("InsuranceDesk")} />}</Only>;
}

function Detail({ id, isInsuranceDesk }: { id: string; isInsuranceDesk: boolean }) {
  const [found, setFound] = useState<{ visit: Visit; services: VisitService[] } | null>(null);
  const [problem, setProblem] = useState<string | null>(null);
  const [asks] = useState(newestOnly);
  const path = `/visits/${encodeURIComponent(id)}`;
  const load = useCallback(() => {
    asks(Promise.all([get<Visit>(path), get<VisitService[]>(`${path}/services`)]), ([visit, services]) => setFound({ visit, services }),
      (error: unknown) => setProblem(error instanceof ApiError && error.status === 404 ? "This visit was not found." : "Please try again."));
  }, [path, asks]);
  useEffect(load, [load]);
  if (problem) return <p role="alert">{problem} <Link href="/visits">All visits</Link></p>;
  if (!found) return <Loading />;

  const { visit, services } = found;
  const toAsk = isInsuranceDesk ? stillToAsk(visit, services) : [];
  const says = visitSays(visit);
  return (
    <>
      <nav className="crumbs" aria-label="Back"><Link href="/visits">All visits</Link></nav>
      <div className="split">
        <div>
          <div className="panel">
            <div className="card-head"><h2>{visit.memberNumber}, {visit.serviceDate}</h2><Pill tone={says.tone}>{says.text}</Pill></div>
            <p><strong>Next:</strong> {isInsuranceDesk ? nextStep(visit, toAsk.length) : frontDeskNext(visit)}</p>
            <dl className="facts">
              <div><dt>Insurer</dt><dd>{visit.insurer}</dd></div><div><dt>Plan</dt><dd>{visit.planName}</dd></div>
              <div><dt>Total</dt><dd>{naira(visit.total)}</dd></div>{visit.isUsable && <div><dt>Can be used until</dt><dd>{visit.lastDay}</dd></div>}
            </dl>
          </div>
          {visit.isUsable ? <VisitEditor key={visit.version} visit={visit} services={services} onSaved={load} /> : <Services lines={visit.lines} />}
        </div>
        <div className="side">
          {visit.isUsable && <Cover visit={visit} path={path} onChange={load} />}
          {(visit.isUsable && visit.lines.length > 0 || visit.state === "Sent") && <div className="panel"><h2>What will the patient pay?</h2><p>{visit.state === "Sent" ? "Estimates made in this visit." : "An estimate, with a cheaper choice beside it if you like."}</p><p><Link href={`/visits/${visit.id}/quotation`} className={visit.isUsable ? "button" : undefined}>Cost estimate</Link></p></div>}
          {(visit.requests.length > 0 || (visit.isUsable && toAsk.length > 0)) && <Requests visit={visit} canOpen={isInsuranceDesk} toAsk={visit.isUsable ? toAsk : []} path={path} onChange={load} />}
          {isInsuranceDesk ? <ClaimPanel visit={visit} path={path} /> : visit.claim && <div className="panel"><h2>Claim</h2><p><Pill tone={claimTone[visit.claim.state]}>{stateText[visit.claim.state]}</Pill></p></div>}
          {visit.isUsable && !visit.claim && (
            <div className="panel"><h2>No claim needed?</h2>
              <Form button="Close this visit" onSend={async () => {
                if (!await confirmFirst("Close this visit without a claim? This cannot be undone.", "Yes, close it")) return;
                await send("POST", `${path}/close`, { version: visit.version });
                load();
              }}><p>For example when the patient leaves without treatment.</p></Form></div>)}
        </div>
      </div>
    </>
  );
}

function Services({ lines }: { lines: VisitLine[] }) {
  return (
    <div className="panel"><h2>Services</h2>
      {lines.length === 0 ? <p>None.</p> : (
        <Table label="Services"><thead><tr><th scope="col">Service</th><th scope="col">Quantity</th><th scope="col">Amount</th></tr></thead>
          <tbody>{lines.map((l) => <tr key={l.id}><td>{l.description}{eyeNote(l.eye) && <p className="small-note">{eyeNote(l.eye)}</p>}</td><td>{l.quantity}</td><td className="amount">{naira(l.amount)}</td></tr>)}</tbody></Table>)}
    </div>
  );
}

function Cover({ visit, path, onChange }: { visit: Visit; path: string; onChange: () => void }) {
  const [answer, setAnswer] = useState<Pick<Eligibility, "outcome" | "reason"> | null>(null);
  // Read once: the page is loaded again after each step, and the server decides anyway.
  const [now] = useState(() => Date.now());
  const isOld = new Date(visit.checkedUntil).getTime() < now;
  const text = answer && explain({ ...answer, memberShare: null, isPartlyUsed: false });
  return (
    <div className="panel"><h2>Cover</h2>
      <p>{isOld ? "The coverage check is older than 24 hours. Check again before you ask the insurer or prepare the claim." : `Checked. Good until ${new Date(visit.checkedUntil).toLocaleString()}.`}</p>
      <Form button="Check cover again" onSend={async () => {
        try {
          setAnswer(await send<Pick<Eligibility, "outcome" | "reason">>("POST", `${path}/check`, { version: visit.version }));
          onChange();
        } catch (error) {
          if (error instanceof ApiError && error.status === 429) throw new Error("Too many checks. Please wait up to an hour.");
          throw error;
        }
      }}><p>You do not need the birth date again. The patient sees that you asked.</p></Form>
      <div role="status">{text && <p><strong>{text.title}.</strong> {answer.outcome !== "Covered" && text.detail}</p>}</div>
    </div>
  );
}

function Requests({ visit, canOpen, toAsk, path, onChange }: { visit: Visit; canOpen: boolean; toAsk: VisitLine[]; path: string; onChange: () => void }) {
  // One key for each set of services, so a double click sends one request.
  const [key, setKey] = useState(() => crypto.randomUUID());
  return (
    <div className="panel"><h2>Agreement before treatment</h2>
      {visit.requests.map((r) => (
        <section className="card" key={r.id}>
          <p>{r.services.join(", ")}</p>
          <p><Pill tone={authorizationTone[r.state]}>{authorizationText[r.state]}</Pill>{isLate(r) && <> <Pill tone="danger">No answer in time</Pill></>}</p>
          {r.isTreated && <p className="small-note">The insurance desk noted: treated without an answer. This is not an approval.</p>}
          <p className="small-note">{canOpen && <Link href={`/authorizations/${r.id}`}>{r.code ?? "Open the request"}</Link>}{r.validUntil && `${canOpen ? ", until" : "Until"} ${r.validUntil}`}</p>
        </section>))}
      {toAsk.length > 0 && (
        <Form button="Ask the insurer" onSend={async (values) => {
          const lineIds = toAsk.map((l) => l.id).filter((lineId) => values[lineId] === "on");
          if (lineIds.length === 0) throw new Error("Choose at least one service.");
          await send("POST", `${path}/authorizations`, { reason: values.reason, lateReason: values.lateReason || null, lineIds }, { "Idempotency-Key": key });
          setKey(crypto.randomUUID());
          onChange();
        }}>
          <p>The plan wants to agree to these first. Save changes to the services before you ask.</p>
          {toAsk.map((l) => <label className="tick-box" key={l.id}><input type="checkbox" name={l.id} defaultChecked /> <span>{l.description}{eyeNote(l.eye) && `, ${eyeNote(l.eye)}`}, {naira(l.amount)}</span></label>)}
          <Area label="Why does the patient need this?" name="reason" hint="Short and only what the insurer needs." />
          <Area label="Only if treatment already happened: why could you not ask before?" name="lateReason" required={false} />
        </Form>)}
    </div>
  );
}

function ClaimPanel({ visit, path }: { visit: Visit; path: string }) {
  const router = useRouter();
  const { claim } = visit;
  const prepare = async (again: boolean) => {
    const { id } = await send<{ id: string }>("POST", `${path}/claim`, { again });
    router.push(`/claims/${id}`);
  };
  if (!claim && !visit.isUsable) return null;
  return (
    <div className="panel"><h2>Claim</h2>
      {claim && <p><Pill tone={claimTone[claim.state]}>{stateText[claim.state]}</Pill> <Link href={`/claims/${claim.id}`}>Open the claim</Link></p>}
      {!claim && <Form button="Prepare the claim" onSend={() => prepare(false)}><p>Takes over the services and every approved authorization. You check it and send it.</p></Form>}
      {claim?.state === "Draft" && visit.isUsable && (
        <Form button="Take over again" onSend={async () => { if (await confirmFirst("Replace the services in the claim draft with the services of this visit?", "Yes, replace them")) await prepare(true); }}>
          <p>Use this after you changed the visit or got another approval.</p></Form>)}
    </div>
  );
}
