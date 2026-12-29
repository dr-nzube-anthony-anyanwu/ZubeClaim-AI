"use client";

import Link from "next/link";
import { useRouter } from "next/navigation";
import { useState } from "react";
import { Only } from "../../components/app-frame";
import { Icon } from "../../components/icons";
import { Pill } from "../../components/pill";
import { Table } from "../../components/table";
import { State, useList } from "../../components/list";
import { send, type ClaimNotice, type ClaimSummary } from "../../lib/api-client";
import { findClaims, orderText, type ClaimOrder } from "../../lib/claim-filter";
import { stateText } from "../../lib/claim-text";
import { naira } from "../../lib/coverage-text";
import { claimTone } from "../../lib/status-tone";

export function ClaimList() {
  return (
    <Only roles={["ProviderAdmin", "ProviderClerk", "InsurerAdmin", "ClaimsReviewer", "SettlementOfficer", "Auditor"]}>
      {() => <List />}
    </Only>
  );
}

function List() {
  const router = useRouter();
  const [showAll, setShowAll] = useState(false);
  const claims = useList<ClaimSummary>("/claims");
  const notices = useList<ClaimNotice>("/notices");
  const unread = notices.items?.filter((n) => !n.isRead) ?? [];
  const label = (id: string) => claims.items?.find((c) => c.id === id)?.memberNumber ?? "a claim";

  return (
    <>
      {unread.length > 0 && (
        <div className="panel">
          <h2>New for you</h2>
          <ul>{(showAll ? unread : unread.slice(0, 5)).map((n) => (
            <li key={n.id}><button type="button" className="link" onClick={async () => {
              await send("POST", `/notices/${n.id}/read`);
              router.push(`/claims/${n.claimId}`);
            }}>{label(n.claimId)}: {stateText[n.state]}</button></li>))}</ul>
          {!showAll && unread.length > 5 && <button type="button" className="quiet" onClick={() => setShowAll(true)}>Show all {unread.length}</button>}
        </div>
      )}
      <div className="panel">
        <h2>All claims</h2>
        <State {...claims} empty="No claims yet. A clinic starts one after checking a patient's coverage." />
        {claims.items && claims.items.length > 0 && <Claims claims={claims.items} />}
      </div>
    </>
  );
}

const perPage = 25;
const newestOnly = 200; // the API sends no more than this

/** Filters and pages work on the claims already loaded, and say so when there may be older ones. */
function Claims({ claims }: { claims: ClaimSummary[] }) {
  const [text, setText] = useState("");
  const [state, setState] = useState("");
  const [order, setOrder] = useState<ClaimOrder>("newest");
  const [page, setPage] = useState(0);
  const found = findClaims(claims, text, state, order);
  const pages = Math.max(1, Math.ceil(found.length / perPage));
  const states = [...new Set(claims.map((c) => c.state))];
  const change = <T,>(set: (value: T) => void) => (value: T) => { set(value); setPage(0); };
  const [setTextFirst, setStateFirst, setOrderFirst] = [change(setText), change(setState), change(setOrder)];
  return (
    <>
      <div className="filters">
        <label className="field"><span>Find a member number or partner</span><input type="search" value={text} maxLength={60} onChange={(e) => setTextFirst(e.target.value)} /></label>
        <label className="field"><span>Status</span><select value={state} onChange={(e) => setStateFirst(e.target.value)}><option value="">Every status</option>{states.map((s) => <option key={s} value={s}>{stateText[s]}</option>)}</select></label>
        <label className="field"><span>Order</span><select value={order} onChange={(e) => setOrderFirst(e.target.value as ClaimOrder)}>{Object.entries(orderText).map(([value, label]) => <option key={value} value={value}>{label}</option>)}</select></label>
      </div>
      {found.length === 0 ? <p className="nothing"><Icon name="questions" />No claim fits. Try fewer filters.</p> : (
        <Table label="Claims">
          <thead><tr><th scope="col">Member</th><th scope="col">Status</th><th scope="col">With</th><th scope="col">Service date</th><th scope="col">Total</th></tr></thead>
          <tbody>{found.slice(page * perPage, (page + 1) * perPage).map((c) => (
            <tr key={c.id}><td><Link href={`/claims/${c.id}`}>{c.memberNumber}</Link></td><td><Pill tone={claimTone[c.state]}>{stateText[c.state]}{c.isMine && c.state === "UnderReview" ? " by you" : ""}</Pill></td>
              <td>{c.partner}</td><td>{c.serviceDate}</td><td className="amount">{naira(c.total)}</td></tr>))}</tbody>
        </Table>)}
      <div className="pager">
        <p role="status">{found.length} of {claims.length} claims{claims.length === newestOnly && ". Only the newest 200 are loaded here"}. Page {page + 1} of {pages}.</p>
        {pages > 1 && <><button type="button" className="quiet" disabled={page === 0} onClick={() => setPage(page - 1)}>Previous</button>
          <button type="button" className="quiet" disabled={page === pages - 1} onClick={() => setPage(page + 1)}>Next</button></>}
      </div>
    </>
  );
}
