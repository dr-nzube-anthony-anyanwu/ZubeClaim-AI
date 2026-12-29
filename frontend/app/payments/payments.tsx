"use client";

import { useCallback, useEffect, useState } from "react";
import { Only } from "../../components/app-frame";
import { confirmFirst } from "../../components/confirm";
import { Pill } from "../../components/pill";
import { Table } from "../../components/table";
import { Area, Form } from "../../components/form";
import { State, useList } from "../../components/list";
import { get, send, type Ledger, type Payable, type Reconciliation, type Settlement } from "../../lib/api-client";
import { naira } from "../../lib/coverage-text";
import { newestOnly } from "../../lib/newest-only";
import { settlementTone } from "../../lib/status-tone";
import { differenceText, settlementText } from "../../lib/payment-text";

export function Payments() {
  return (
    <Only roles={["SettlementOfficer", "InsurerAdmin", "Auditor"]}>
      {({ organization }) => <Books isOfficer={organization?.role === "SettlementOfficer"} />}
    </Only>
  );
}

function Books({ isOfficer }: { isOfficer: boolean }) {
  const settlements = useList<Settlement>("/settlements");
  const [ledger, setLedger] = useState<Ledger | null>(null);
  const [round, setRound] = useState(0);
  const [ask] = useState(newestOnly);
  const loadLedger = useCallback(() => { ask(get<Ledger>("/ledger"), setLedger, () => setLedger(null)); }, [ask]);
  useEffect(loadLedger, [loadLedger]);
  const { load: loadSettlements } = settlements;
  const refresh = useCallback(() => { loadSettlements(); loadLedger(); setRound((r) => r + 1); }, [loadSettlements, loadLedger]);

  return (
    <>
      <p className="notice">Pretend money only. Nothing here is connected to a bank.</p>
      {isOfficer && <Ready key={round} onChange={refresh} />}
      <div className="panel">
        <h2>Payments</h2>
        <State {...settlements} empty="No payments yet." />
        {settlements.items?.map((s) => <Item key={`${s.id}-${s.state}`} settlement={s} isOfficer={isOfficer} onChange={refresh}
          isReversed={settlements.items?.some((r) => r.reversesId === s.id && r.state !== "Cancelled") ?? false} />)}
      </div>
      {ledger && (
        <div className="panel">
          <h2>Ledger</h2>
          <dl className="sum"><div><dt>Claims cost</dt><dd>{naira(ledger.claimsCost)}</dd></div><div><dt>Simulated bank</dt><dd>{naira(ledger.simulatedBank)}</dd></div><div><dt>Payments shown</dt><dd>{settlements.items?.length ?? 0}</dd></div></dl>
          <p>Together {naira(ledger.total)}: {ledger.total === "0.00" ? "balanced" : "NOT BALANCED"}.</p>
          {ledger.entries.length > 0 && (
            <Table label="Ledger">
              <thead><tr><th scope="col">When</th><th scope="col">Account</th><th scope="col">Amount</th></tr></thead>
              <tbody>{ledger.entries.map((e) => <tr key={e.settlementId + e.account}><td>{new Date(e.at).toLocaleString()}</td><td>{e.account === "ClaimsCost" ? "Claims cost" : "Simulated bank"}</td><td className="amount">{naira(e.amount)}</td></tr>)}</tbody>
            </Table>
          )}
        </div>
      )}
      {isOfficer && <Compare onChange={refresh} />}
    </>
  );
}

function Ready({ onChange }: { onChange: () => void }) {
  const payable = useList<Payable>("/settlements/payable");
  return (
    <div className="panel">
      <h2>Ready to pay</h2>
      <State {...payable} empty="Nothing is waiting to be paid." />
      {payable.items?.map((p) => (
        <Form key={p.claimId} button="Prepare payment" onSend={async () => { await send("POST", "/settlements", { claimId: p.claimId }); onChange(); }}>
          <p>{p.clinic}, member {p.memberNumber}: <strong>{naira(p.amount)}</strong></p>
        </Form>))}
    </div>
  );
}

function Item({ settlement: s, isOfficer, isReversed, onChange }: { settlement: Settlement; isOfficer: boolean; isReversed: boolean; onChange: () => void }) {
  const step = (name: string, body: object = {}) => async () => { await send("POST", `/settlements/${s.id}/${name}`, body); onChange(); };
  const open = s.state === "Prepared" || s.state === "Failed";
  return (
    <section className="card">
      <div className="card-head"><h3>{s.kind === "Reversal" ? "Take back" : "Pay"} {naira(s.amount)}, {s.clinic}</h3><Pill tone={settlementTone[s.state]}>{s.kind === "Reversal" ? "Reversal" : "Payment"}</Pill></div>
      <p>Member {s.memberNumber}. {s.kind === "Reversal" && s.state === "Paid" ? "Taken back" : settlementText[s.state]}{s.reference && `, reference ${s.reference}`}</p>
      {s.reason && <p>Reason: {s.reason}</p>}
      {isOfficer && open && (s.preparedByMe
        ? <p>You prepared this, so another officer must authorize it.</p>
        : <Form button={s.state === "Failed" ? "Try again" : "Authorize"} onSend={async () => {
          if (await confirmFirst(`Authorize ${naira(s.amount)}? This is simulated money.`, "Yes, authorize")) await step("authorize")();
        }}><span /></Form>)}
      {isOfficer && open && <Form button="Cancel" onSend={step("cancel")}><span /></Form>}
      {isOfficer && s.state === "Sending" && <Form button="Ask what happened" onSend={async () => {
        const { state } = await send<{ state: string }>("POST", `/settlements/${s.id}/check`);
        if (state === "Sending") return "Still no answer. Please try again in a minute.";
        onChange();
      }}><p>The answer was lost. We never send it again without asking first.</p></Form>}
      {isOfficer && s.kind === "Payment" && s.state === "Paid" && !isReversed && (
        <details><summary>Take this payment back</summary>
          <Form button="Prepare reversal" onSend={({ reason }) => step("reverse", { reason })()}><Area label="Why?" name="reason" /></Form></details>
      )}
    </section>
  );
}

function Compare({ onChange }: { onChange: () => void }) {
  const [result, setResult] = useState<Reconciliation | null>(null);
  return (
    <div className="panel">
      <h2>Compare with the payment service</h2>
      <Form button="Compare now" onSend={async () => { setResult(await send<Reconciliation>("POST", "/reconciliations")); onChange(); }}>
        <p>Checks our payments against the service&apos;s own books.</p></Form>
      {result && (
        <div role="status" className={`answer ${result.differences.length === 0 ? "yes" : "no"}`}>
          <h3>{result.differences.length === 0 ? "Everything matches" : `${result.differences.length} to look at`}</h3>
          <p>{result.matched} matching</p>
          <ul>{result.differences.map((d) => <li key={d.settlementId}>{differenceText[d.kind]} (ours {d.ours ? naira(d.ours) : "none"}, theirs {d.theirs ? naira(d.theirs) : "none"})</li>)}</ul>
        </div>
      )}
    </div>
  );
}
