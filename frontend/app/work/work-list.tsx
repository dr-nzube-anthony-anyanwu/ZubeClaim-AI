"use client";

import Link from "next/link";
import { useState } from "react";
import { Loading, Only } from "../../components/app-frame";
import { Pill } from "../../components/pill";
import { Table } from "../../components/table";
import { State, useList } from "../../components/list";
import type { AuthorizationSummary, ClaimSummary, OutsideSummary } from "../../lib/api-client";
import { allWork, findWork, kindText } from "../../lib/work-list";

const perPage = 25;
const newestOnly = 200; // the API sends no more than this for each kind

export function WorkList() {
  return <Only roles={["ProviderAdmin", "ProviderClerk"]}>{() => <List />}</Only>;
}

function List() {
  const authorizations = useList<AuthorizationSummary>("/authorizations");
  const claims = useList<ClaimSummary>("/claims");
  const outside = useList<OutsideSummary>("/outside-records");
  const [text, setText] = useState("");
  const [kind, setKind] = useState("");
  const [page, setPage] = useState(0);
  const failed = [authorizations, claims, outside].find((l) => l.problem);
  if (failed) return <State {...failed} />; // a list with a part missing would look complete
  if (!authorizations.items || !claims.items || !outside.items) return <Loading />;
  const work = allWork(authorizations.items, claims.items, outside.items);
  const found = findWork(work, text, kind);
  const pages = Math.max(1, Math.ceil(found.length / perPage));
  const maybeMore = [authorizations.items, claims.items, outside.items].some((l) => l.length === newestOnly);
  return (
    <div className="panel">
      <h2>Everything in one list</h2>
      <p>Authorizations and claims come from insurers on ZubeClaim. <strong>{kindText.Outside}</strong> marks what your own staff wrote down about <Link href="/outside">outside insurers</Link>.</p>
      <div className="filters">
        <label className="field"><span>Find a patient or insurer</span><input type="search" value={text} maxLength={60} onChange={(e) => { setText(e.target.value); setPage(0); }} /></label>
        <label className="field"><span>Kind</span><select value={kind} onChange={(e) => { setKind(e.target.value); setPage(0); }}><option value="">Every kind</option>{Object.entries(kindText).map(([key, label]) => <option key={key} value={key}>{label}</option>)}</select></label>
      </div>
      {found.length === 0 ? <p className="nothing">Nothing fits.</p> : (
        <Table label="All work">
          <thead><tr><th scope="col">Patient</th><th scope="col">Kind</th><th scope="col">Status</th><th scope="col">Insurer</th><th scope="col">Day of care</th></tr></thead>
          <tbody>{found.slice(page * perPage, (page + 1) * perPage).map((w) => (
            <tr key={w.key}><td><Link href={w.href}>{w.person}</Link></td><td>{kindText[w.kind]}</td><td><Pill tone={w.tone}>{w.status}</Pill></td><td>{w.partner}</td><td>{w.careOn}</td></tr>))}</tbody>
        </Table>)}
      <div className="pager">
        <p role="status">{found.length} of {work.length}{maybeMore && ". Only the newest 200 of each kind are loaded here"}. Page {page + 1} of {pages}.</p>
        {pages > 1 && <><button type="button" className="quiet" disabled={page === 0} onClick={() => setPage(page - 1)}>Previous</button>
          <button type="button" className="quiet" disabled={page === pages - 1} onClick={() => setPage(page + 1)}>Next</button></>}
      </div>
    </div>
  );
}
