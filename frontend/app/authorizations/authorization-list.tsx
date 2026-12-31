"use client";

import Link from "next/link";
import { useState } from "react";
import { Only } from "../../components/app-frame";
import { State, useList } from "../../components/list";
import { Notices } from "../../components/notices";
import { Pill } from "../../components/pill";
import { Table } from "../../components/table";
import type { AuthorizationSummary } from "../../lib/api-client";
import { authorizationText, authorizationTone, clockText, goodFor } from "../../lib/authorization-text";

export function AuthorizationList() {
  return (
    <Only roles={["ProviderAdmin", "ProviderClerk", "InsurerAdmin", "ClaimsReviewer", "Auditor"]} duties={["InsuranceDesk"]}>
      {({ organization }) => <List isClinic={organization?.type === "Provider"} />}
    </Only>
  );
}

function List({ isClinic }: { isClinic: boolean }) {
  const { items, problem } = useList<AuthorizationSummary>("/authorizations");
  const [text, setText] = useState("");
  const [state, setState] = useState("");
  const wanted = text.trim().toLowerCase();
  const found = items?.filter((a) => (!state || a.state === state) && [a.memberNumber, a.partner, a.code ?? ""].some((x) => x.toLowerCase().includes(wanted))) ?? [];
  return (
    <>
      <Notices about={(n) => n.authorizationId && n.authorizationState
        ? { href: `/authorizations/${n.authorizationId}`, text: `${items?.find((a) => a.id === n.authorizationId)?.memberNumber ?? "A request"}: ${authorizationText[n.authorizationState]}` } : null} />
      <div className="panel">
        <h2>All requests</h2>
        <p>{isClinic ? <>Some services need the insurer&apos;s agreement before treatment. Start a request from a <Link href="/coverage">coverage check</Link>.</>
          : "Clinics ask before treatment. An approval sets the benefit aside; the claim is still decided separately."}</p>
        <State items={items} problem={problem} empty="No requests yet." />
        {items && items.length > 0 && (
          <>
            <div className="filters">
              <label className="field"><span>Find a member number, code or partner</span><input type="search" value={text} maxLength={60} onChange={(e) => setText(e.target.value)} /></label>
              <label className="field"><span>Status</span><select value={state} onChange={(e) => setState(e.target.value)}><option value="">Every status</option>
                {[...new Set(items.map((a) => a.state))].map((s) => <option key={s} value={s}>{authorizationText[s]}</option>)}</select></label>
            </div>
            <Table label="Authorizations">
              <thead><tr><th scope="col">Member</th><th scope="col">Status</th><th scope="col">With</th><th scope="col">Treatment</th><th scope="col">Code</th></tr></thead>
              <tbody>{found.map((a) => (
                <tr key={a.id}><td><Link href={`/authorizations/${a.id}`}>{a.memberNumber}</Link></td>
                  <td><Pill tone={authorizationTone[a.state]}>{authorizationText[a.state]}{a.isMine && a.state === "UnderReview" ? " by you" : ""}</Pill><Waiting request={a} /></td>
                  <td>{a.partner}</td><td>{a.treatmentDate}{a.isLate && <p className="small-note">Asked after treatment</p>}</td>
                  <td>{a.code ?? "None"}{goodFor(a) && <p className="small-note">{goodFor(a)}</p>}</td></tr>))}</tbody>
            </Table>
            <p role="status">{found.length} of {items.length} requests{items.length === 200 && ". Only the newest 200 are loaded here"}.</p>
          </>
        )}
      </div>
    </>
  );
}

/** The insurer's time, while it runs or when it is over. In the list, an answer in time needs no words. */
function Waiting({ request }: { request: AuthorizationSummary }) {
  const time = request.clock?.isAnswered ? null : clockText(request);
  return <>{time && <p className="small-note">{time.tone === "danger" ? <Pill tone="danger">{time.text}</Pill> : time.text}</p>}{request.isTreated && <p className="small-note">Treated without an answer</p>}</>;
}
