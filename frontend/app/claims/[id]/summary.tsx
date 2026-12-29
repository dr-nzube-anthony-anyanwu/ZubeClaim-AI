"use client";

import { useCallback, useEffect, useState } from "react";
import { Form } from "../../../components/form";
import { get, send, type SummaryStatus } from "../../../lib/api-client";
import { newestOnly } from "../../../lib/newest-only";
import { originText } from "../../../lib/assistant-text";

/** Made only when a reviewer asks. It describes and names its sources; it never says what to decide. */
export function Summary({ claimId, canAsk }: { claimId: string; canAsk: boolean }) {
  const path = `/claims/${claimId}/summary`;
  const [status, setStatus] = useState<SummaryStatus | null>(null);
  const [looks, setLooks] = useState(0);
  const [ask] = useState(newestOnly);
  const load = useCallback(() => { ask(get<SummaryStatus>(path), setStatus, () => setStatus(null)); }, [path, ask]);
  useEffect(load, [load]);
  const busy = status?.state === "Waiting" || status?.state === "Running";
  useEffect(() => {
    if (!busy || looks >= 60) return;
    const timer = setTimeout(() => { setLooks(looks + 1); load(); }, 1500);
    return () => clearTimeout(timer);
  }, [busy, looks, load]);
  if (!status) return null;
  const { summary } = status;

  return (
    <div className="panel">
      <h2>Summary</h2>
      {busy && <p role="status">Preparing the summary. You can keep working.</p>}
      {status.state === "Failed" && <p role="status">The summary could not be made. Everything else works as usual.</p>}
      {summary && (
        <>
          {!summary.isCurrent && <p className="notice">The clinic has sent a newer version since this summary.</p>}
          <ul className="summary">{summary.sentences.map((s, i) => (
            <li key={i}>{s.text} <span className="sources">[{s.facts.join(", ")}]</span>{s.addedByRules && summary.model && <span className="tag">Added by our rules</span>}</li>))}</ul>
          <details><summary>Sources: the facts behind it</summary>
            <ul>{summary.facts.map((f) => <li key={f.id}><strong>{f.id}</strong> {f.text}</li>)}</ul></details>
          <p className="origin">{originText(summary)} You decide.</p>
        </>
      )}
      {!summary && !busy && <p>A short description of this claim with its sources.</p>}
      {canAsk && !busy && (
        <Form button={summary ? "Prepare again" : "Prepare summary"} onSend={async () => { await send("POST", path); setLooks(0); load(); }}>
          <p>{status.modelIsLive ? "Codes, amounts and rule results are sent to a language model. Names, member numbers and document texts are not." : "Uses our own rules. Nothing leaves this computer."}</p>
        </Form>
      )}
    </div>
  );
}
