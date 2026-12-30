"use client";

import { useState } from "react";
import { EyeField } from "../../../components/eye-field";
import { Area, Field, Form } from "../../../components/form";
import { send, type Claim, type ClaimRevision, type EyeSide } from "../../../lib/api-client";

const blank = { serviceCode: "", description: "", quantity: 1, unitPrice: "", eye: "NotStated" as EyeSide, authorizationId: null as string | null };

export function ContentEditor({ claim, revision, onSaved }: { claim: Claim; revision?: ClaimRevision; onSaved: () => void }) {
  const [rows, setRows] = useState(() => (revision?.lines.length ? revision.lines : [blank]).map((line, key) => ({ ...line, key })));

  const { linked, choose } = claim.authorization;

  return (
    <div className="panel">
      <h2>Services</h2>
      <Form button="Save" onSend={async (values) => {
        await send("POST", `/claims/${claim.id}/content`, {
          version: claim.version,
          note: values.note || null,
          lines: rows.map(({ key }) => ({
            serviceCode: values[`code-${key}`], description: values[`description-${key}`],
            quantity: Number(values[`quantity-${key}`]), unitPrice: values[`price-${key}`], eye: values[`eye-${key}`], authorizationId: values[`authorization-${key}`] || null,
          })),
        });
        onSaved();
      }}>
        {rows.map((row, index) => (
          <fieldset key={row.key}>
            <legend>Service {index + 1}</legend>
            <Field label="Code" name={`code-${row.key}`} defaultValue={row.serviceCode} maxLength={30} />
            <Field label="Description" name={`description-${row.key}`} defaultValue={row.description} minLength={2} maxLength={200} />
            <Field label="Quantity" name={`quantity-${row.key}`} type="number" min={1} max={1000} defaultValue={row.quantity} />
            <Field label="Price for one, in naira" name={`price-${row.key}`} inputMode="decimal" pattern="\d{1,13}(\.\d{1,2})?" defaultValue={row.unitPrice} />
            <EyeField name={`eye-${row.key}`} value={row.eye} optional />
            {linked.length > 1 && (row.authorizationId || choose.includes(row.serviceCode)) && (
              <label className="field"><span>Which authorization?</span><select name={`authorization-${row.key}`} defaultValue={row.authorizationId ?? ""}>
                <option value="">None, or the only one that fits</option>{linked.map((a) => <option key={a.id} value={a.id}>{a.code}</option>)}</select></label>)}
            {rows.length > 1 && <button type="button" className="quiet" onClick={() => setRows(rows.filter((r) => r.key !== row.key))}>Remove<span className="sr-only"> service {index + 1}</span></button>}
          </fieldset>
        ))}
        <button type="button" className="quiet" onClick={() => setRows([...rows, { ...blank, key: Math.max(...rows.map((r) => r.key)) + 1 }])}>Add another service</button>
        <Area label="Note for the insurer (optional)" name="note" defaultValue={revision?.note ?? ""} required={false} />
      </Form>
    </div>
  );
}
