"use client";

import Link from "next/link";
import { Form } from "../../../components/form";
import { State, useList } from "../../../components/list";
import { send, type Claim, type UsableAuthorization } from "../../../lib/api-client";

/** What the insurer agreed to before treatment, if the claim has or needs it. A claim can use several; each belongs to one claim. */
export function ClaimAuthorization({ claim, canChange, canOpen, onChange }: { claim: Claim; canChange: boolean; canOpen: boolean; onChange: () => void }) {
  const { linked, missing, choose } = claim.authorization;
  if (linked.length === 0 && missing.length === 0) return null;
  const link = (authorizationId: string, remove = false) => send("POST", `/claims/${claim.id}/authorization`, { version: claim.version, authorizationId, remove }).then(onChange);
  return (
    <div className="panel">
      <h2>Authorization</h2>
      {linked.map((a) => (
        <div key={a.id}>
          <p>{canOpen ? <Link href={`/authorizations/${a.id}`}>{a.code}</Link> : a.code}, for treatment until {a.validUntil}.</p>
          {canChange && <Form button={linked.length > 1 ? `Remove ${a.code}` : "Remove from this claim"} onSend={() => link(a.id, true)}><span /></Form>}
        </div>))}
      {missing.length > 0 && <div className="answer unsure"><h3>Something is missing</h3>
        <p>{missing.join(", ")}: the plan asks for an authorization, and none that fits is linked. Without it the plan pays nothing for this.</p></div>}
      {choose.length > 0 && <div className="answer unsure"><h3>Please choose</h3>
        <p>{choose.join(", ")}: two authorizations fit. {canChange ? "Choose one under the service and save. " : ""}Without a choice the plan pays nothing for this.</p></div>}
      {canChange && <Choose key={linked.length} claim={claim} isNeeded={missing.length > 0} onChoose={link} />}
    </div>
  );
}

function Choose({ claim, isNeeded, onChoose }: { claim: Claim; isNeeded: boolean; onChoose: (id: string) => Promise<void> }) {
  const usable = useList<UsableAuthorization>(`/claims/${claim.id}/authorizations`);
  if (!isNeeded && usable.items?.length === 0) return null;
  return (
    <>
      <State {...usable} empty="No approved authorization fits this patient and date. Ask for one from a coverage check or a visit." />
      {usable.items && usable.items.length > 0 && (
        <Form button="Use for this claim" onSend={({ authorizationId }) => onChoose(authorizationId)}>
          <label className="field"><span>Approved authorization</span><select name="authorizationId">{usable.items.map((a) => <option key={a.id} value={a.id}>{a.code}, planned for {a.treatmentDate}</option>)}</select></label>
          <p>Save changes to the services first. One authorization belongs to one claim.</p>
        </Form>)}
    </>
  );
}
