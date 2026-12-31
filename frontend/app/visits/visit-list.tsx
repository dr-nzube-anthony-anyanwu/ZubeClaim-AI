"use client";

import Link from "next/link";
import { useState } from "react";
import { Only } from "../../components/app-frame";
import { State, useList } from "../../components/list";
import { Pill } from "../../components/pill";
import { Table } from "../../components/table";
import type { VisitSummary } from "../../lib/api-client";
import { naira } from "../../lib/coverage-text";
import { visitSays } from "../../lib/visit-text";

export function VisitList() {
  return <Only roles={["ProviderAdmin", "ProviderClerk"]} duties={["FrontDesk", "InsuranceDesk"]}>{() => <List />}</Only>;
}

function List() {
  const { items, problem } = useList<VisitSummary>("/visits");
  const [text, setText] = useState("");
  const wanted = text.trim().toLowerCase();
  const found = items?.filter((v) => [v.memberNumber, v.insurer].some((x) => x.toLowerCase().includes(wanted))) ?? [];
  return (
    <div className="panel">
      <h2>All visits</h2>
      <p>One patient on one day: cover, services, authorizations and the claim. Start one from a <Link href="/coverage">coverage check</Link>. Only your clinic sees visits.</p>
      <State items={items} problem={problem} empty="No visits yet." />
      {items && items.length > 0 && (
        <>
          <div className="filters"><label className="field"><span>Find a member number or insurer</span><input type="search" value={text} maxLength={60} onChange={(e) => setText(e.target.value)} /></label></div>
          <Table label="Visits">
            <thead><tr><th scope="col">Member</th><th scope="col">Status</th><th scope="col">Day of care</th><th scope="col">Insurer</th><th scope="col">Total</th></tr></thead>
            <tbody>{found.map((v) => (
              <tr key={v.id}><td><Link href={`/visits/${v.id}`}>{v.memberNumber}</Link></td><td><Pill tone={visitSays(v).tone}>{visitSays(v).text}</Pill></td><td>{v.serviceDate}</td><td>{v.insurer}</td>
                <td className="amount">{naira(v.total)}</td></tr>))}</tbody>
          </Table>
          <p role="status">{found.length} of {items.length} visits{items.length === 200 && ". Only the newest 200 are loaded here"}.</p>
        </>
      )}
    </div>
  );
}
