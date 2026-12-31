"use client";

import { useList } from "../../../components/list";
import type { ReadinessItem } from "../../../lib/api-client";
import { readinessSummary, readinessText } from "../../../lib/quotation-text";

/** "Is this claim complete?" Fixed rules that advise. Only what already stopped a claim before stops it now. */
export function Readiness({ claimId }: { claimId: string }) {
  const { items } = useList<ReadinessItem>(`/claims/${claimId}/readiness`);
  if (!items) return null; // extra help: without it the page works as before
  const { title, tone } = readinessSummary(items);
  return (
    <div className="panel">
      <h2>Is this claim complete?</h2>
      <div className={`answer ${tone}`}><h3>{title}</h3>
        {items.length === 0 ? <p>This does not say what the insurer will decide.</p>
          : <><ul>{items.map((i, n) => <li key={n}>{readinessText(i)}</li>)}</ul>{items.every((i) => !i.stops) && <p>You can still send the claim.</p>}</>}
      </div>
      <p className="small-note">Checked with fixed rules when this page opened. Save your changes first.</p>
    </div>
  );
}
