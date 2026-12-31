"use client";

import Link from "next/link";
import { useCallback, useEffect, useState } from "react";
import { Loading, Only } from "../../../../components/app-frame";
import { confirmFirst } from "../../../../components/confirm";
import { Form } from "../../../../components/form";
import { Pill } from "../../../../components/pill";
import { QuotedChoice } from "../../../../components/quoted";
import { ApiError, get, send, type Quotation, type Visit, type VisitService } from "../../../../lib/api-client";
import { naira } from "../../../../lib/coverage-text";
import { newestOnly } from "../../../../lib/newest-only";
import { estimateTitle, estimateWhy, optionName, quotationState } from "../../../../lib/quotation-text";
import { readRows, ServiceRows, useRows } from "../visit-editor";

export function VisitQuotation({ id }: { id: string }) {
  return (
    <Only roles={["ProviderAdmin", "ProviderClerk"]} duties={["FrontDesk", "InsuranceDesk"]}>
      {({ usedTwoSteps }) => usedTwoSteps ? <Detail id={id} />
        : <p role="alert">An estimate shows what is left of a patient&apos;s benefits. First turn on two-step sign-in under <Link href="/account">Account</Link>, then sign in again.</p>}
    </Only>
  );
}

function Detail({ id }: { id: string }) {
  const [found, setFound] = useState<{ visit: Visit; services: VisitService[]; quotations: Quotation[] } | null>(null);
  const [problem, setProblem] = useState<string | null>(null);
  const [asks] = useState(newestOnly);
  const path = `/visits/${encodeURIComponent(id)}`;
  const load = useCallback(() => {
    asks(Promise.all([get<Visit>(path), get<VisitService[]>(`${path}/services`), get<Quotation[]>(`${path}/quotations`)]), ([visit, services, quotations]) => setFound({ visit, services, quotations }),
      (error: unknown) => setProblem(error instanceof ApiError && error.status === 404 ? "This visit was not found." : "Please try again."));
  }, [path, asks]);
  useEffect(load, [load]);
  if (problem) return <p role="alert">{problem} <Link href="/visits">All visits</Link></p>;
  if (!found) return <Loading />;
  const { visit, services, quotations } = found;
  const [newest, ...older] = quotations;
  return (
    <>
      <nav className="crumbs" aria-label="Back"><Link href={`/visits/${id}`}>Back to the visit</Link></nav>
      <div className="split">
        <div>{newest ? <Newest key={newest.id} quotation={newest} visit={visit} path={path} onChange={load} /> : <div className="panel"><p className="nothing">No estimate yet. Make one, and show it to the patient before care.</p></div>}
          {older.length > 0 && <div className="panel no-print"><h2>Earlier estimates</h2><ul>{older.map((q) => <li key={q.id}>{new Date(q.createdAt).toLocaleString()}: patient {q.options.map((o) => naira(o.patientPays)).join(" or ")}. {q.chosenOption ? `Chosen: ${optionName(q.chosenOption).toLowerCase()}.` : "Ended."}</li>)}</ul></div>}
        </div>
        <div className="side">{visit.isUsable && <Make key={visit.version} visit={visit} services={services} path={path} onDone={load} />}</div>
      </div>
    </>
  );
}

function Newest({ quotation, visit, path, onChange }: { quotation: Quotation; visit: Visit; path: string; onChange: () => void }) {
  const says = quotationState(quotation);
  const choose = async (option: number) => {
    if (!await confirmFirst(option === 1 ? "Write down that the patient chose the services as entered?" : "Write down that the patient chose the other services? They replace the services of the visit.", "Yes, write it down")) return;
    await send("POST", `${path}/quotations/${quotation.id}/choose`, { option });
    onChange();
  };
  return (
    <div className="panel">
      <div className="card-head"><h2>{visit.memberNumber}, {visit.serviceDate}</h2><Pill tone={says.tone}>{says.text}</Pill></div>
      <p>{visit.insurer}, {visit.planName}. Made {new Date(quotation.createdAt).toLocaleString()}{quotation.chosenOption === null && `, good until ${new Date(quotation.validUntil).toLocaleString()} at the latest`}.</p>
      <div className="answer unsure"><h3>{estimateTitle}</h3><p>{estimateWhy}</p></div>
      {quotation.chosenOption !== null && quotation.isOutdated && <p className="notice">The visit was changed after this choice. Make a new estimate if the services differ.</p>}
      {quotation.chosenOption === null && !quotation.isCurrent && <p className="notice">This estimate has ended, because the visit changed or 24 hours have passed. Make a new one.</p>}
      {quotation.options.map((o) => (
        <QuotedChoice key={o.number} option={o} chosen={quotation.chosenOption === o.number}>
          {quotation.isCurrent && <div className="no-print"><Form quiet button={quotation.options.length === 1 ? "The patient agrees" : "The patient chooses this"} onSend={() => choose(o.number)}><span /></Form></div>}
        </QuotedChoice>))}
      <p className="notice">Writing down a choice is no signature and no contract. The patient sees this estimate under My cover, if they have an account.</p>
      <button type="button" className="quiet no-print" onClick={() => window.print()}>Print</button>
    </div>
  );
}

function Make({ visit, services, path, onDone }: { visit: Visit; services: VisitService[]; path: string; onDone: () => void }) {
  const [compares, setCompares] = useState(false);
  const [rows, setRows] = useRows(visit.lines);
  if (visit.lines.length === 0) return <div className="panel"><h2>New estimate</h2><p>First add services to <Link href={`/visits/${visit.id}`}>the visit</Link>.</p></div>;
  return (
    <div className="panel"><h2>New estimate</h2>
      <Form button="Make the estimate" onSend={async (values) => {
        try {
          await send("POST", `${path}/quotations`, { version: visit.version, other: compares ? readRows(rows, values) : null });
          onDone();
        } catch (error) {
          if (error instanceof ApiError && error.status === 429) throw new Error("Too many checks. Please wait up to an hour.");
          throw error;
        }
      }}>
        <p>For the {visit.lines.length === 1 ? "service" : `${visit.lines.length} services`} of this visit, {naira(visit.total)}. It asks about cover again, and the patient sees that you asked.</p>
        <label className="tick-box"><input type="checkbox" checked={compares} onChange={(e) => setCompares(e.target.checked)} /> <span>Show another choice beside it, such as a cheaper frame</span></label>
        {compares && <><p>Change what is different in the other choice:</p><ServiceRows rows={rows} setRows={setRows} services={services} /></>}
      </Form>
    </div>
  );
}
