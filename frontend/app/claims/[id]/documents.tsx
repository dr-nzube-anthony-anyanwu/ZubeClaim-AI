"use client";

import { useRef, useState } from "react";
import { Icon } from "../../../components/icons";
import { Pill } from "../../../components/pill";
import { send, type Claim, type ClaimDocument } from "../../../lib/api-client";

const scanText: Record<ClaimDocument["scan"], string> = {
  Waiting: "Locked: waiting for the virus scan",
  Clean: "Safe",
  Infected: "Infected: destroyed. Remove it to continue",
};

export function Documents({ claim, canAdd, onChange }: { claim: Claim; canAdd: boolean; onChange: () => void }) {
  const input = useRef<HTMLInputElement>(null);
  const [message, setMessage] = useState<string | null>(null);
  const [busy, setBusy] = useState(false);
  const path = `/claims/${claim.id}/documents`;

  async function run(work: () => Promise<unknown>) {
    setBusy(true);
    setMessage(null);
    try {
      await work();
      onChange();
    } catch (error) {
      setMessage(error instanceof Error ? error.message : "Something went wrong.");
    } finally {
      setBusy(false);
    }
  }

  return (
    <div className="panel">
      <h2>Documents</h2>
      {claim.documents.length === 0 && <p className="nothing"><Icon name="claims" />No documents on this claim.</p>}
      <ul className="files">{claim.documents.map((d) => (
        <li key={d.id}>
          <Icon name={d.scan === "Clean" ? "claims" : "lock"} />
          <span className="file-name">{d.scan === "Clean" ? <a href={`/api/v1${path}/${d.id}/content`} download>{d.fileName}</a> : d.fileName}</span>
          <span className="small-note">{Math.max(1, Math.round(d.size / 1024))} KB</span>
          <Pill tone={d.scan === "Clean" ? "good" : d.scan === "Infected" ? "danger" : "warning"}>{scanText[d.scan]}</Pill>
          {canAdd && d.scan === "Waiting" && <button type="button" className="quiet" disabled={busy} onClick={() => run(() => send("POST", `${path}/${d.id}/scan`))}>Scan now</button>}
          {canAdd && d.canRemove && <button type="button" className="quiet" disabled={busy} onClick={() => run(() => send("DELETE", `${path}/${d.id}`))}>Remove<span className="sr-only"> {d.fileName}</span></button>}
        </li>))}</ul>
      {canAdd && (
        <label className="field"><span>Add a document</span>
          <input ref={input} type="file" accept=".pdf,.png,.jpg,.jpeg" disabled={busy} onChange={(event) => {
            const file = event.target.files?.[0];
            if (!file) return;
            void run(async () => {
              await send("POST", `${path}?name=${encodeURIComponent(file.name)}`, file);
            }).finally(() => { if (input.current) input.current.value = ""; });
          }} />
          <small>PDF, JPG or PNG, up to 10 MB. Use fictional documents only. Save your services before adding one.</small>
        </label>
      )}
      <p role="status" className={message ? "problem" : undefined}>{busy ? "Sending and scanning. Please wait." : message}</p>
    </div>
  );
}
