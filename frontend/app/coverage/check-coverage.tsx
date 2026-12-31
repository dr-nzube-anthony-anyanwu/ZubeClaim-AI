"use client";

import Link from "next/link";
import { useRouter } from "next/navigation";
import { useState } from "react";
import { Field, Form } from "../../components/form";
import { State, useList } from "../../components/list";
import { ApiError, send, type Eligibility, type Overview, type Partner } from "../../lib/api-client";
import { BenefitOverview } from "./benefit-overview";
import { explain } from "../../lib/coverage-text";

export function CheckCoverage({ usedTwoSteps, isInsuranceDesk }: { usedTwoSteps: boolean; isInsuranceDesk: boolean }) {
  const { items: insurers, problem } = useList<Partner>("/eligibility/insurers");
  const [answer, setAnswer] = useState<Eligibility | null>(null);
  const [overview, setOverview] = useState<Overview | null>(null);
  const text = answer && explain(answer);

  return (
    <div className="panel">
      <h2>Check a patient&apos;s coverage</h2>
      <State items={insurers} problem={problem} empty="No insurer has a contract with you today." />
      {insurers && insurers.length > 0 && (
        <Form button="Check" onSend={async (values) => {
          setAnswer(null);
          setOverview(null);
          const { serviceCode, ...person } = values;
          if (!serviceCode && !usedTwoSteps) throw new Error("To see all benefits, first turn on two-step sign-in under Account, then sign in again. You can still check one service.");
          try {
            if (serviceCode) setAnswer(await send<Eligibility>("POST", "/eligibility/checks", values));
            else setOverview(await send<Overview>("POST", "/eligibility/benefits", person));
          } catch (error) {
            if (error instanceof ApiError && error.status === 429) {
              throw new Error(serviceCode ? "Too many checks could not be confirmed. Please wait 15 minutes."
                : "Too many checks. Please wait 15 minutes if people could not be confirmed, or up to an hour after very many overviews.");
            }
            throw error;
          }
        }}>
          <label className="field"><span>Insurer</span>
            <select name="insurerId">{insurers.map((i) => <option key={i.id} value={i.id}>{i.name}</option>)}</select></label>
          <Field label="Member number" name="memberNumber" maxLength={30} autoComplete="off" />
          <Field label="Date of birth" name="dateOfBirth" type="date" autoComplete="off" />
          <Field label="Date of service" name="serviceDate" type="date" />
          <Field label="Service code (optional)" name="serviceCode" maxLength={30} required={false} hint="Leave this empty to see all eye care benefits of the patient. The patient can see that you asked." />
        </Form>
      )}
      <div role="status">
        {answer && text && (
          <div className={`answer ${answer.isPartlyUsed ? "unsure" : { Covered: "yes", NotCovered: "no", Unknown: "unsure" }[answer.outcome]}`}>
            <h3>{text.title}</h3>
            <p>{text.detail}</p>
            {answer.planName && <p>Plan: {answer.planName}</p>}
            {answer.needsAuthorization && <AskFirst isInsuranceDesk={isInsuranceDesk} checkId={answer.checkId} />}
            {answer.reason !== "NotConfirmed" && <Start isInsuranceDesk={isInsuranceDesk} checkId={answer.checkId} />}
            <p>Valid until {new Date(answer.validUntil).toLocaleString()}. This is not a payment guarantee.</p>
          </div>
        )}
        {overview && (
          <div className={overview.outcome === "Covered" ? "overview" : `answer ${overview.outcome === "NotCovered" ? "no" : "unsure"}`}>
            <BenefitOverview overview={overview} />
            {overview.services.some((s) => s.needsAuthorization && s.outcome === "Covered") && <AskFirst isInsuranceDesk={isInsuranceDesk} checkId={overview.checkId} />}
            {overview.reason !== "NotConfirmed" && <Start isInsuranceDesk={isInsuranceDesk} checkId={overview.checkId} />}
            <p>Valid until {new Date(overview.validUntil).toLocaleString()}. This is not a payment guarantee.</p>
          </div>
        )}
      </div>
    </div>
  );
}

function AskFirst({ checkId, isInsuranceDesk }: { checkId: string; isInsuranceDesk: boolean }) {
  return (
    <div className="ask-first"><p><strong>Needs authorization.</strong> The insurer wants to agree before this treatment. Without that, a claim for it pays nothing. Urgent care never waits: you can also ask afterwards.</p>
      {isInsuranceDesk ? <Link href={`/authorizations/new/${checkId}`} className="button">Ask for authorization</Link> : <p>Start a visit. The insurance desk asks the insurer from there.</p>}</div>
  );
}

/** A visit saves typing later. A claim alone still works. */
function Start({ checkId, isInsuranceDesk }: { checkId: string; isInsuranceDesk: boolean }) {
  const router = useRouter();
  const [problem, setProblem] = useState<string | null>(null);
  const start = async (path: string, key?: string) => {
    try {
      const { id } = await send<{ id: string }>("POST", path, { eligibilityCheckId: checkId }, key ? { "Idempotency-Key": key } : {});
      router.push(`${path}/${id}`);
    } catch (error) {
      setProblem(error instanceof Error ? error.message : "Something went wrong.");
    }
  };
  return (
    <>
      <div className="start-buttons">
        <button type="button" onClick={() => start("/visits")}>Start a visit</button>
        {/* One key per answer, so a double click creates one claim. */}
        {isInsuranceDesk && <button type="button" className="quiet" onClick={() => start("/claims", checkId)}>Start a claim</button>}
      </div>
      <p className="small-note">A visit keeps services, authorizations and the claim of one day together. You type them once.</p>
      <p role="alert" className="problem">{problem}</p>
    </>
  );
}
