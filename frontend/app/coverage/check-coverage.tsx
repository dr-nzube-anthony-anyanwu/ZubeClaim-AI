"use client";

import { useRouter } from "next/navigation";
import { useState } from "react";
import { Field, Form } from "../../components/form";
import { State, useList } from "../../components/list";
import { ApiError, send, type Eligibility, type Partner } from "../../lib/api-client";
import { explain } from "../../lib/coverage-text";

export function CheckCoverage() {
  const { items: insurers, problem } = useList<Partner>("/eligibility/insurers");
  const router = useRouter();
  const [answer, setAnswer] = useState<Eligibility | null>(null);
  const text = answer && explain(answer);

  return (
    <div className="panel">
      <h2>Check a patient&apos;s coverage</h2>
      <State items={insurers} problem={problem} empty="No insurer has a contract with you today." />
      {insurers && insurers.length > 0 && (
        <Form button="Check" onSend={async (values) => {
          setAnswer(null);
          try {
            setAnswer(await send<Eligibility>("POST", "/eligibility/checks", values));
          } catch (error) {
            if (error instanceof ApiError && error.status === 429) {
              throw new Error("Too many checks could not be confirmed. Please wait 15 minutes.");
            }
            throw error;
          }
        }}>
          <label className="field"><span>Insurer</span>
            <select name="insurerId">{insurers.map((i) => <option key={i.id} value={i.id}>{i.name}</option>)}</select></label>
          <Field label="Member number" name="memberNumber" maxLength={30} autoComplete="off" />
          <Field label="Date of birth" name="dateOfBirth" type="date" autoComplete="off" />
          <Field label="Date of service" name="serviceDate" type="date" />
          <Field label="Service code" name="serviceCode" maxLength={30} />
        </Form>
      )}
      <div role="status">
        {answer && text && (
          <div className={`answer ${answer.isPartlyUsed ? "unsure" : { Covered: "yes", NotCovered: "no", Unknown: "unsure" }[answer.outcome]}`}>
            <h3>{text.title}</h3>
            <p>{text.detail}</p>
            {answer.planName && <p>Plan: {answer.planName}</p>}
            {answer.reason !== "NotConfirmed" && (
              <button type="button" onClick={async () => {
                // One key per answer, so a double click creates one claim.
                const { id } = await send<{ id: string }>("POST", "/claims", { eligibilityCheckId: answer.checkId }, { "Idempotency-Key": answer.checkId });
                router.push(`/claims/${id}`);
              }}>Start a claim</button>
            )}
            <p>Valid until {new Date(answer.validUntil).toLocaleString()}. This is not a payment guarantee.</p>
          </div>
        )}
      </div>
    </div>
  );
}
