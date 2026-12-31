"use client";

import { useRef, useState } from "react";
import { send, type ClaimDocument } from "../lib/api-client";
import { Icon } from "./icons";
import { Pill } from "./pill";

const scanText: Record<ClaimDocument["scan"], string> = {
  Waiting: "Locked: waiting for the virus scan",
  Clean: "Safe",
  Infected: "Infected: destroyed. Remove it to continue",
};

type StoredFile = Pick<ClaimDocument, "id" | "fileName" | "size" | "scan" | "canRemove">;

/** Files of a claim, or proof for an outside answer. Until the scan says safe, a file stays locked. */
export function Files({ title, empty, hint, path, files, canAdd, canScan = canAdd, onChange }:
  { title: string; empty: string; hint: string; path: string; files: StoredFile[]; canAdd: boolean; canScan?: boolean; onChange: () => void }) {
  const input = useRef<HTMLInputElement>(null);
  const [message, setMessage] = useState<string | null>(null);
  const [busy, setBusy] = useState(false);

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
      <h2>{title}</h2>
      {files.length === 0 && <p className="nothing"><Icon name="claims" />{empty}</p>}
      <ul className="files">{files.map((d) => (
        <li key={d.id}>
          <Icon name={d.scan === "Clean" ? "claims" : "lock"} />
          <span className="file-name">{d.scan === "Clean" ? <a href={`/api/v1${path}/${d.id}/content`} download>{d.fileName}</a> : d.fileName}</span>
          <span className="small-note">{Math.max(1, Math.round(d.size / 1024))} KB</span>
          <Pill tone={d.scan === "Clean" ? "good" : d.scan === "Infected" ? "danger" : "warning"}>{scanText[d.scan]}</Pill>
          {canScan && d.scan === "Waiting" && <button type="button" className="quiet" disabled={busy} onClick={() => run(() => send("POST", `${path}/${d.id}/scan`))}>Scan now</button>}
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
          <small>{hint}</small>
        </label>
      )}
      <p role="status" className={message ? "problem" : undefined}>{busy ? "Sending and scanning. Please wait." : message}</p>
    </div>
  );
}
