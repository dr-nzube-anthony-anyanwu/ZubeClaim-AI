"use client";

import Link from "next/link";
import { useRouter } from "next/navigation";
import { useState } from "react";
import { Only } from "../../../../components/app-frame";
import { EyeField } from "../../../../components/eye-field";
import { Area, Field, Form } from "../../../../components/form";
import { State, useList } from "../../../../components/list";
import { send, type AuthorizableService } from "../../../../lib/api-client";
import { naira } from "../../../../lib/coverage-text";

export function RequestForm({ check }: { check: string }) {
  return <Only roles={["ProviderAdmin", "ProviderClerk"]} duties={["InsuranceDesk"]}>{() => <Ask check={check} />}</Only>;
}

function Ask({ check }: { check: string }) {
  const router = useRouter();
  const services = useList<AuthorizableService>(`/authorizations/services/${encodeURIComponent(check)}`);
  const [rows, setRows] = useState([0]);
  const [chosen, setChosen] = useState<Record<number, string>>({});
  // One key for this form, so a double click sends one request.
  const [key] = useState(() => crypto.randomUUID());
  const all = services.items ?? [];
  const pick = (row: number) => all.find((s) => s.code === chosen[row]) ?? all[0];

  return (
    <>
      <nav className="crumbs" aria-label="Back"><Link href="/authorizations">All requests</Link></nav>
      <div className="panel">
        <h2>What do you want to do?</h2>
        <div className="answer unsure"><h3>Urgent care never waits for this</h3><p>Treat first. You can ask up to 14 days after treatment and explain why.</p></div>
        <State {...services} empty="Nothing in this patient's plan needs an authorization, or the coverage check is older than 24 hours. Check the coverage again." />
        {all.length > 0 && (
          <Form button="Send to the insurer" onSend={async (values) => {
            const { id } = await send<{ id: string }>("POST", "/authorizations", {
              eligibilityCheckId: check, reason: values.reason, lateReason: values.lateReason || null,
              services: rows.map((r) => ({ serviceCode: values[`code-${r}`], quantity: Number(values[`quantity-${r}`]), unitPrice: values[`price-${r}`], eye: values[`eye-${r}`] ?? "NotStated" })),
            }, { "Idempotency-Key": key });
            router.push(`/authorizations/${id}`);
          }}>
            {rows.map((row, index) => (
              <fieldset key={row}>
                <legend>Service {index + 1}</legend>
                <label className="field"><span>Service</span><select name={`code-${row}`} value={pick(row).code} onChange={(e) => setChosen({ ...chosen, [row]: e.target.value })}>
                  {all.map((s) => <option key={s.code} value={s.code}>{s.description}</option>)}</select></label>
                <Field label="How many pieces" name={`quantity-${row}`} type="number" min={1} max={100} defaultValue={1} />
                <Field key={pick(row).code} label="Your price for one, in naira" name={`price-${row}`} inputMode="decimal" pattern="\d{1,13}(\.\d{1,2})?" defaultValue={pick(row).priceLimit}
                  hint={`The plan accepts up to ${naira(pick(row).priceLimit)}.`} />
                {pick(row).asksEye && <EyeField key={`eye-${pick(row).code}`} name={`eye-${row}`} />}
                {rows.length > 1 && <button type="button" className="quiet" onClick={() => setRows(rows.filter((r) => r !== row))}>Remove<span className="sr-only"> service {index + 1}</span></button>}
              </fieldset>
            ))}
            {rows.length < Math.min(all.reduce((most, s) => most + (s.asksEye ? 2 : 1), 0), 10) && <button type="button" className="quiet" onClick={() => setRows([...rows, Math.max(...rows) + 1])}>Add another service</button>}
            <Area label="Why does the patient need this?" name="reason" hint="Short and only what the insurer needs. The patient does not see this text here." />
            <Area label="Only if treatment already happened: why could you not ask before?" name="lateReason" required={false} />
          </Form>
        )}
      </div>
    </>
  );
}
