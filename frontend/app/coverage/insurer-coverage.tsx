"use client";

import { Field, Form } from "../../components/form";
import { Pill } from "../../components/pill";
import { confirmFirst } from "../../components/confirm";
import { Tabs } from "../../components/tabs";
import { Table } from "../../components/table";
import { State, useList } from "../../components/list";
import { send, type Contract, type Enrollment, type InsuredMember, type Partner, type Plan, type PlanVersion } from "../../lib/api-client";
import { naira } from "../../lib/coverage-text";

export function InsurerCoverage({ canChange }: { canChange: boolean }) {
  const plans = useList<Plan>("/plans");
  return (
    <Tabs label="Plans and members" tabs={[
      { label: "Plans", content: <div className="panel">
        <h2>Plans</h2>
        <State {...plans} />
        {plans.items?.map((plan) => <PlanCard key={plan.id} plan={plan} canChange={canChange} onChange={plans.load} />)}
        {canChange && (
          <details><summary>Add a plan</summary>
            <Form button="Add plan" onSend={async ({ name }) => { await send("POST", "/plans", { name }); plans.load(); return "Plan added."; }}>
              <Field label="Plan name" name="name" minLength={2} maxLength={120} />
            </Form>
          </details>
        )}
      </div> },
      { label: "Clinics", content: <Contracts canChange={canChange} /> },
      { label: "Members", content: <Members canChange={canChange} plans={plans.items ?? []} /> },
    ]} />
  );
}

function PlanCard({ plan, canChange, onChange }: { plan: Plan; canChange: boolean; onChange: () => void }) {
  return (
    <section className="card">
      <h3>{plan.name}</h3>
      {plan.versions.map((version) => <Version key={version.id} version={version} canChange={canChange} onChange={onChange} />)}
      {canChange && (
        <details><summary>Add a version<span className="sr-only"> to {plan.name}</span></summary>
          <Form button="Add version" onSend={async (values) => { await send("POST", `/plans/${plan.id}/versions`, values); onChange(); return "Draft added."; }}>
            <Field label="First day" name="startsOn" type="date" />
            <Field label="Last day" name="endsOn" type="date" />
            <Field label="Yearly limit in naira" name="annualLimit" inputMode="decimal" pattern="\d{1,13}(\.\d{1,2})?" hint="For example 500000.00" />
          </Form>
        </details>
      )}
    </section>
  );
}

function Version({ version, canChange, onChange }: { version: PlanVersion; canChange: boolean; onChange: () => void }) {
  const draft = version.status === "Draft" && canChange;
  const path = `/plan-versions/${version.id}`;
  return (
    <div className="version">
      <p><strong>Version {version.number}</strong>, {version.startsOn} to {version.endsOn}, yearly limit {naira(version.annualLimit)}{" "}
        <Pill tone={version.status === "Published" ? "good" : "neutral"}>{version.status}</Pill></p>
      {version.services.length > 0 && (
        <Table label="Services in this plan">
          <thead><tr><th scope="col">Service</th><th scope="col">Price</th><th scope="col">Member pays</th><th scope="col">Wait</th>{draft && <th scope="col">Change</th>}</tr></thead>
          <tbody>{version.services.map((s) => (
            <tr key={s.id}>
              <td>{s.code}, {s.description}</td><td>{naira(s.price)}</td>
              <td>{s.isCovered ? `${s.memberPercent}%` : "Not covered"}</td><td>{s.waitingDays} days</td>
              {draft && <td><button type="button" className="quiet" onClick={async () => { await send("DELETE", `${path}/services/${s.id}`); onChange(); }}>
                Remove<span className="sr-only"> {s.code}</span></button></td>}
            </tr>))}</tbody>
        </Table>
      )}
      {draft && (
        <>
          <details><summary>Add a service</summary>
            <Form button="Add service" onSend={async (v) => {
              await send("POST", `${path}/services`, {
                code: v.code, description: v.description, isCovered: v.isCovered === "yes", price: v.price,
                memberPercent: Number(v.memberPercent), waitingDays: Number(v.waitingDays),
              });
              onChange();
              return "Service added.";
            }}>
              <Field label="Code" name="code" maxLength={30} hint="Letters, digits and dashes, such as CONSULT" />
              <Field label="Description" name="description" minLength={2} maxLength={200} />
              <label className="field"><span>Covered?</span><select name="isCovered"><option value="yes">Yes</option><option value="no">No</option></select></label>
              <Field label="Price in naira" name="price" inputMode="decimal" pattern="\d{1,13}(\.\d{1,2})?" hint="For example 15000.00" />
              <Field label="Member pays, in percent" name="memberPercent" type="number" min={0} max={100} step="0.01" defaultValue="10" />
              <Field label="Waiting period in days" name="waitingDays" type="number" min={0} max={730} defaultValue="0" />
            </Form>
          </details>
          <Form button="Publish" onSend={async () => {
            if (!await confirmFirst("Publish this version? It can never be changed afterwards.", "Yes, publish")) return;
            await send("POST", `${path}/publish`);
            onChange();
          }}>
            <p>Publishing makes this version final.</p>
          </Form>
        </>
      )}
    </div>
  );
}

function Contracts({ canChange }: { canChange: boolean }) {
  const contracts = useList<Contract>("/contracts");
  return (
    <div className="panel">
      <h2>Clinics and hospitals</h2>
      <State {...contracts} />
      <ul className="files">{contracts.items?.map((c) => (
        <li key={c.id}><span className="file-name">{c.partnerName}</span>{c.startsOn} to {c.endsOn ?? "further notice"}
          {canChange && <EndOn name={c.partnerName} path={`/contracts/${c.id}`} onChange={contracts.load} />}</li>))}</ul>
      {canChange && <AddContract onChange={contracts.load} />}
    </div>
  );
}

function EndOn({ name, path, onChange }: { name: string; path: string; onChange: () => void }) {
  return (
    <details><summary>End<span className="sr-only"> {name}</span></summary>
      <Form button="Set last day" onSend={async ({ endsOn }) => { await send("PATCH", path, { endsOn }); onChange(); return "Saved."; }}>
        <Field label="Last day" name="endsOn" type="date" />
      </Form>
    </details>
  );
}

function AddContract({ onChange }: { onChange: () => void }) {
  const providers = useList<Partner>("/providers");
  return (
    <details><summary>Add a contract</summary>
      <Form button="Add contract" onSend={async ({ providerId, startsOn, endsOn }) => {
        await send("POST", "/contracts", { providerId, startsOn, endsOn: endsOn || null });
        onChange();
        return "Contract added.";
      }}>
        <label className="field"><span>Provider</span>
          <select name="providerId">{providers.items?.map((p) => <option key={p.id} value={p.id}>{p.name}</option>)}</select></label>
        <Field label="First day" name="startsOn" type="date" />
        <Field label="Last day (optional)" name="endsOn" type="date" required={false} />
      </Form>
    </details>
  );
}

function Members({ canChange, plans }: { canChange: boolean; plans: Plan[] }) {
  const members = useList<InsuredMember>("/insured-members");
  const enrollments = useList<Enrollment>("/enrollments");
  const published = plans.flatMap((p) => p.versions.filter((v) => v.status === "Published").map((v) => ({ ...v, planName: p.name })));
  return (
    <div className="panel">
      <h2>Members</h2>
      <State {...members} />
      <ul className="files">{members.items?.map((m) => (
        <li key={m.id}><span className="file-name">{m.memberNumber}, {m.displayName}</span>{enrollments.items?.filter((e) => e.memberId === m.id)
          .map((e) => `${e.planName} version ${e.versionNumber}, ${e.startsOn} to ${e.endsOn}`).join("; ") || "not enrolled"}
          {canChange && enrollments.items?.filter((e) => e.memberId === m.id).map((e) => (
            <EndOn key={e.id} name={`${m.memberNumber} on ${e.planName}`} path={`/enrollments/${e.id}`} onChange={enrollments.load} />))}</li>))}</ul>
      {canChange && (
        <>
          <details><summary>Add a member</summary>
            <Form button="Add member" onSend={async (values) => { await send("POST", "/insured-members", values); members.load(); return "Member added."; }}>
              <Field label="Member number" name="memberNumber" maxLength={30} hint="Fictional, such as SYN-MEM-0100" />
              <Field label="Name" name="displayName" minLength={2} maxLength={100} hint="Use a fictional name." />
              <Field label="Date of birth" name="dateOfBirth" type="date" />
            </Form>
          </details>
          {published.length > 0 && (members.items?.length ?? 0) > 0 && (
            <details><summary>Enroll a member</summary>
              <Form button="Enroll" onSend={async (values) => { await send("POST", "/enrollments", values); enrollments.load(); return "Enrolled."; }}>
                <label className="field"><span>Member</span>
                  <select name="memberId">{members.items?.map((m) => <option key={m.id} value={m.id}>{m.memberNumber}, {m.displayName}</option>)}</select></label>
                <label className="field"><span>Plan</span>
                  <select name="planVersionId">{published.map((v) => <option key={v.id} value={v.id}>{v.planName} version {v.number}, {v.startsOn} to {v.endsOn}</option>)}</select></label>
                <Field label="First day" name="startsOn" type="date" />
                <Field label="Last day" name="endsOn" type="date" />
              </Form>
            </details>
          )}
        </>
      )}
    </div>
  );
}
