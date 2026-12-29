"use client";

import Link from "next/link";
import { Form } from "../../../components/form";
import { State, useList } from "../../../components/list";
import { send, type Claim, type UsableAuthorization } from "../../../lib/api-client";

/** The insurer's agreement before treatment, if the claim has or needs one. */
export function ClaimAuthorization({ claim, canChange, canOpen, onChange }: { claim: Claim; canChange: boolean; canOpen: boolean; onChange: () => void }) {
  const { id, code, validUntil, missing } = claim.authorization;
  if (!id && missing.length === 0) return null;
  const link = (authorizationId: string | null) => send("POST", `/claims/${claim.id}/authorization`, { version: claim.version, authorizationId }).then(onChange);
  return (
    <div className="panel">
      <h2>Authorization</h2>
      {id && <p>{canOpen ? <Link href={`/authorizations/${id}`}>{code}</Link> : code}, for treatment until {validUntil}.</p>}
      {missing.length > 0 && <div className="answer unsure"><h3>Something is missing</h3>
        <p>{missing.join(", ")}: the plan asks for an authorization, and none that fits is linked. Without it the plan pays nothing for this.</p></div>}
      {canChange && (id
        ? <Form button="Remove from this claim" onSend={() => link(null)}><p>Save changes to the services first.</p></Form>
        : <Choose claim={claim} onChoose={link} />)}
    </div>
  );
}

function Choose({ claim, onChoose }: { claim: Claim; onChoose: (id: string) => Promise<void> }) {
  const usable = useList<UsableAuthorization>(`/claims/${claim.id}/authorizations`);
  return (
    <>
      <State {...usable} empty="No approved authorization fits this patient and date. Ask for one from a coverage check." />
      {usable.items && usable.items.length > 0 && (
        <Form button="Use for this claim" onSend={({ authorizationId }) => onChoose(authorizationId)}>
          <label className="field"><span>Approved authorization</span><select name="authorizationId">{usable.items.map((a) => <option key={a.id} value={a.id}>{a.code}, planned for {a.treatmentDate}</option>)}</select></label>
          <p>Save changes to the services first. One authorization belongs to one claim.</p>
        </Form>)}
    </>
  );
}
