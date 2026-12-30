"use client";

import { confirmFirst } from "../../../components/confirm";
import { Area, Field, Form } from "../../../components/form";
import { send, type Claim, type ClaimRevision } from "../../../lib/api-client";
import { roomsLeft } from "../../../lib/benefit-text";
import { eyeNote, findingText, reasonText } from "../../../lib/claim-text";
import { naira } from "../../../lib/coverage-text";

function shares(revision: ClaimRevision): boolean {
  const names = revision.lines.flatMap((l) => l.benefit?.name ?? []);
  return new Set(names).size < names.length;
}

export function DecisionForm({ claim, revision, onDone }: { claim: Claim; revision: ClaimRevision; onDone: () => void }) {
  return (
    <div className="panel">
      <h2>Decide</h2>
      <Form button="Record decision" onSend={async (values) => {
        if (!await confirmFirst("Record this decision? It cannot be edited afterwards.", "Yes, record it")) return;
        await send("POST", `/claims/${claim.id}/decisions`, {
          version: claim.version, reason: values.reason, note: values.note || null,
          lines: revision.lines.map((l) => ({ lineId: l.id, allowed: values[`allowed-${l.id}`] })),
        });
        onDone();
      }}>
        {roomsLeft(revision.lines).map((text) => <p className="small-note" key={text}>{text}</p>)}
        {revision.lines.map((l) => (
          <Field key={l.id} label={`Allow for ${l.serviceCode}${eyeNote(l.eye) && `, ${eyeNote(l.eye)}`}, claimed ${naira(l.amount)}`} name={`allowed-${l.id}`} inputMode="decimal"
            pattern="\d{1,13}(\.\d{1,2})?" defaultValue={l.suggested ?? "0"} hint={`${l.finding ? findingText[l.finding] : ""}. The plan allows at most ${naira(l.most ?? "0")}.`} />))}
        {shares(revision) && <p className="small-note">Some services share a benefit. Together they cannot go over what is left of it. The computer gives the money to the services from top to bottom, extras last. You may divide it differently.</p>}
        <label className="field"><span>Main reason</span>
          <select name="reason">{Object.entries(reasonText).map(([value, text]) => <option key={value} value={value}>{text}</option>)}</select></label>
        <Area label="Explanation for the clinic and the member" name="note" required={false} hint="Needed when you allow less than was claimed." />
      </Form>
    </div>
  );
}
