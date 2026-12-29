"use client";

import { useEffect, useState } from "react";
import { Only } from "../../components/app-frame";
import { Table } from "../../components/table";
import { get, type AuditLine } from "../../lib/api-client";
import { actionText, areas, detailText } from "../../lib/portal-text";

const pageSize = 50;

export function Activity() {
  return <Only roles={["PlatformOperator", "ProviderAdmin", "InsurerAdmin", "Auditor"]}>{() => <Entries />}</Only>;
}

function Entries() {
  const [area, setArea] = useState("");
  return (
    <div className="panel">
      <h2>Who did what, and when</h2>
      <p>Entries can only be added, never changed. They hold no medical details.</p>
      <label className="field short"><span>Show</span>
        <select value={area} onChange={(event) => setArea(event.target.value)}>
          <option value="">Everything</option>
          {Object.entries(areas).map(([value, text]) => <option key={value} value={value}>{text}</option>)}
        </select></label>
      <Lines key={area} area={area} />
    </div>
  );
}

function Lines({ area }: { area: string }) {
  const [lines, setLines] = useState<AuditLine[]>([]);
  const [before, setBefore] = useState("");
  const [status, setStatus] = useState<"loading" | "more" | "end" | "failed">("loading");

  useEffect(() => {
    let current = true;
    const query = new URLSearchParams({ ...(area && { area }), ...(before && { before }) });
    get<AuditLine[]>(`/audit?${query}`).then((page) => {
      if (!current) return;
      setLines((known) => before ? [...known, ...page] : page);
      setStatus(page.length === pageSize ? "more" : "end");
    }, () => { if (current) setStatus("failed"); });
    return () => { current = false; };
  }, [area, before]);

  return (
    <>
      {lines.length > 0 && (
        <Table label="Activity">
          <thead><tr><th scope="col">When</th><th scope="col">What</th><th scope="col">Who</th></tr></thead>
          <tbody>{lines.map((l, i) => (
            <tr key={i}><td>{new Date(l.at).toLocaleString()}</td><td>{actionText(l.action)}{l.detail && `: ${detailText(l.detail)}`}{!l.succeeded && " (did not succeed)"}</td><td>{l.who}</td></tr>))}</tbody>
        </Table>
      )}
      <p role="status">{status === "loading" ? "Loading" : status === "failed" ? "The service is not available right now." : lines.length === 0 ? "Nothing here yet." : ""}</p>
      {status === "more" && <button type="button" className="quiet" onClick={() => { setStatus("loading"); setBefore(lines[lines.length - 1].at); }}>Show older</button>}
    </>
  );
}
