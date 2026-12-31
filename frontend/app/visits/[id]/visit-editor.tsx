"use client";

import { useState } from "react";
import { EyeField } from "../../../components/eye-field";
import { Field, Form } from "../../../components/form";
import { send, type Visit, type VisitLine, type VisitService } from "../../../lib/api-client";
import { categoryText } from "../../../lib/benefit-text";

type Row = Partial<VisitLine> & { key: number };

/** Lines of a form, read by the names that ServiceRows gives them. */
export const readRows = (rows: Row[], values: Record<string, string>) =>
  rows.map(({ key }) => ({ serviceCode: values[`service-${key}`], quantity: Number(values[`quantity-${key}`]), unitPrice: values[`price-${key}`], eye: values[`eye-${key}`] ?? "NotStated" }));

export const useRows = (lines: VisitLine[]) => useState<Row[]>(() => (lines.length > 0 ? lines : [{}]).map((line, key) => ({ ...line, key })));

/** The clinic types its own price once. */
export function VisitEditor({ visit, services, onSaved }: { visit: Visit; services: VisitService[]; onSaved: () => void }) {
  const [rows, setRows] = useRows(visit.lines);

  return (
    <div className="panel">
      <h2>Services</h2>
      <Form button="Save" onSend={async (values) => {
        await send("POST", `/visits/${visit.id}/content`, {
          version: visit.version, referredBy: values.referredBy || null, referredOn: values.referredOn || null,
          lines: readRows(rows, values),
        });
        onSaved();
      }}>
        <ServiceRows rows={rows} setRows={setRows} services={services} />
        <details open={visit.referredBy !== null}><summary>Referral (optional)</summary>
          <Field label="Who sent the patient" name="referredBy" maxLength={100} required={false} defaultValue={visit.referredBy ?? ""} hint="A doctor or clinic. No medical reason. The insurer sees it in the claim's note." />
          <Field label="Date of the referral" name="referredOn" type="date" required={false} max={visit.serviceDate} defaultValue={visit.referredOn ?? ""} />
        </details>
      </Form>
    </div>
  );
}

/** Services are chosen from the plan, so codes and names are never typed. */
export function ServiceRows({ rows, setRows, services }: { rows: Row[]; setRows: (rows: Row[]) => void; services: VisitService[] }) {
  const [chosen, setChosen] = useState<Record<number, string>>({});
  const service = (row: Row) => services.find((s) => s.code === (chosen[row.key] ?? row.serviceCode));
  const groups = [...new Set(services.map((s) => s.category))];
  return (
    <>
      {rows.map((row, index) => (
        <fieldset key={row.key}>
          <legend>Service {index + 1}</legend>
          <label className="field"><span>Service</span>
            <select name={`service-${row.key}`} required value={service(row)?.code ?? ""} onChange={(e) => setChosen({ ...chosen, [row.key]: e.target.value })}>
              <option value="" disabled>Please choose</option>
              {groups.map((g) => <optgroup key={g} label={categoryText[g]}>{services.filter((s) => s.category === g).map((s) => <option key={s.code} value={s.code}>{s.description}{!s.isCovered && " (not covered)"}</option>)}</optgroup>)}
            </select>
            {service(row)?.needsAuthorization && <small>The insurer wants to agree first.</small>}</label>
          <Field label="Quantity" name={`quantity-${row.key}`} type="number" min={1} max={1000} defaultValue={row.quantity ?? 1} />
          <Field label="Your price for one, in naira" name={`price-${row.key}`} inputMode="decimal" pattern="\d{1,13}(\.\d{1,2})?" defaultValue={row.unitPrice} />
          {service(row)?.asksEye && <EyeField key={service(row)!.code} name={`eye-${row.key}`} value={row.eye === "NotStated" ? undefined : row.eye} />}
          {rows.length > 1 && <button type="button" className="quiet" onClick={() => setRows(rows.filter((r) => r.key !== row.key))}>Remove<span className="sr-only"> service {index + 1}</span></button>}
        </fieldset>
      ))}
      {rows.length < 50 && <button type="button" className="quiet" onClick={() => setRows([...rows, { key: Math.max(...rows.map((r) => r.key)) + 1 }])}>Add another service</button>}
    </>
  );
}
