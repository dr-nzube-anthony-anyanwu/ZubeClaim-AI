"use client";

import Link from "next/link";
import { useState } from "react";
import { Only } from "../../components/app-frame";
import { Pill } from "../../components/pill";
import { Table } from "../../components/table";
import { State, useList } from "../../components/list";
import { get, send, type Colleague, type WorkItem } from "../../lib/api-client";
import { everyDuty } from "../../lib/duty-text";
import { findWork, kindText, nextText, viewText, workHref, workStatus, type WorkView } from "../../lib/work-list";

const perPage = 25;

export function WorkList() {
  return <Only roles={["ProviderAdmin", "ProviderClerk"]} duties={everyDuty}>{({ organization }) => <List isAdministrator={organization?.role === "ProviderAdmin"} />}</Only>;
}

function List({ isAdministrator }: { isAdministrator: boolean }) {
  const { items, problem, load } = useList<WorkItem>("/work");
  const [text, setText] = useState("");
  const [kind, setKind] = useState("");
  const [view, setView] = useState<WorkView>("me");
  const [page, setPage] = useState(0);
  const [message, setMessage] = useState<string | null>(null);
  const found = findWork(items ?? [], text, kind, view);
  const pages = Math.max(1, Math.ceil(found.length / perPage));
  const run = async (step: () => Promise<unknown>) => {
    setMessage(null);
    try { await step(); } catch (error) { setMessage(error instanceof Error ? error.message : "Something went wrong."); }
    load();
  };
  return (
    <div className="panel">
      <h2>What to do next</h2>
      <p>The most urgent is first. Taking work shows your colleagues that you are on it. Anybody with the right duty can still help, so nobody&apos;s absence stops care.</p>
      <div className="filters">
        <label className="field"><span>Show</span><select value={view} onChange={(e) => { setView(e.target.value as WorkView); setPage(0); }}>{Object.entries(viewText).map(([key, label]) => <option key={key} value={key}>{label}</option>)}</select></label>
        <label className="field"><span>Kind</span><select value={kind} onChange={(e) => { setKind(e.target.value); setPage(0); }}><option value="">Every kind</option>{Object.entries(kindText).map(([key, label]) => <option key={key} value={key}>{label}</option>)}</select></label>
        <label className="field"><span>Find a patient or insurer</span><input type="search" value={text} maxLength={60} onChange={(e) => { setText(e.target.value); setPage(0); }} /></label>
      </div>
      <p role="status" className={message ? "problem" : undefined}>{message}</p>
      <State items={items} problem={problem} empty="No work yet. It starts with a coverage check." />
      {items && items.length > 0 && found.length === 0 && <p className="nothing">{view === "me" ? "Nothing is waiting for you right now." : "Nothing fits."}</p>}
      {found.length > 0 && (
        <Table label="All work">
          <thead><tr><th scope="col">Patient</th><th scope="col">Next</th><th scope="col">Status</th><th scope="col">Insurer</th><th scope="col">Day of care</th><th scope="col">Who</th></tr></thead>
          <tbody>{found.slice(page * perPage, (page + 1) * perPage).map((w) => (
            <tr key={w.kind + w.id}>
              <td>{w.canOpen ? <Link href={workHref(w)}>{w.person}</Link> : w.person}<p className="small-note">{kindText[w.kind]}</p></td>
              <td>{nextText[w.next]}</td><td><Pill tone={workStatus(w).tone}>{workStatus(w).text}</Pill></td><td>{w.partner}</td><td>{w.careOn}</td>
              <td><Who work={w} mayHandOver={w.isMine || (isAdministrator && w.takenBy !== null)} run={run} /></td>
            </tr>))}</tbody>
        </Table>)}
      <div className="pager">
        <p role="status">{found.length} of {items?.length ?? 0}. Page {page + 1} of {pages}.</p>
        {pages > 1 && <><button type="button" className="quiet" disabled={page === 0} onClick={() => setPage(page - 1)}>Previous</button>
          <button type="button" className="quiet" disabled={page === pages - 1} onClick={() => setPage(page + 1)}>Next</button></>}
      </div>
      <p className="small-note">Only the newest 200 of each kind are loaded here.</p>
    </div>
  );
}

function Who({ work: w, mayHandOver, run }: { work: WorkItem; mayHandOver: boolean; run: (step: () => Promise<unknown>) => Promise<void> }) {
  const [colleagues, setColleagues] = useState<Colleague[] | null>(null);
  const path = `/work/${w.kind}/${w.id}`;
  if (w.canTake) return <button type="button" className="quiet" onClick={() => run(() => send("POST", `${path}/take`))}>Take<span className="sr-only"> {w.person}</span></button>;
  if (!w.takenBy) return w.next === "Nothing" ? null : <span>Free</span>;
  return (
    <>
      <span>{w.isMine ? "You" : w.takenBy}</span>
      {mayHandOver && (
        <details onToggle={(e) => { if (e.currentTarget.open && !colleagues) void run(async () => setColleagues(await get<Colleague[]>(`/work/colleagues/${w.kind}`))); }}>
          <summary>Hand over<span className="sr-only"> {w.person}</span></summary>
          <button type="button" className="quiet" onClick={() => run(() => send("POST", `${path}/give-back`))}>Give back<span className="sr-only"> {w.person}</span></button>
          {colleagues && colleagues.length > 0 && (
            <label className="field"><span>Pass to</span>
              <select value="" onChange={(e) => { const colleagueId = e.target.value; void run(() => send("POST", `${path}/pass`, { colleagueId })); }}>
                <option value="" disabled>Choose a colleague</option>{colleagues.map((c) => <option key={c.id} value={c.id}>{c.name}</option>)}</select></label>)}
          {colleagues?.length === 0 && <p className="small-note">No colleague has this duty.</p>}
        </details>)}
    </>
  );
}
