"use client";

import { useState } from "react";
import { Field, Form } from "../../components/form";
import { Pill } from "../../components/pill";
import { confirmFirst } from "../../components/confirm";
import { Tabs } from "../../components/tabs";
import { Table } from "../../components/table";
import { State, useList } from "../../components/list";
import { get, send, type Contract, type Enrollment, type InsuredMember, type Partner, type Plan, type PlanVersion } from "../../lib/api-client";
import { benefitRule, categoryText, partText, shareText } from "../../lib/benefit-text";
import { naira } from "../../lib/coverage-text";

export function InsurerCoverage({ canChange }: { canChange: boolean }) {
  const plans = useList<Plan>("/plans");
  const others = plans.items?.flatMap((p) => p.versions.filter((v) => v.services.length > 0).map((v) => ({ id: v.id, name: `${p.name} version ${v.number}` }))) ?? [];
  return (
    <Tabs label="Plans and members" tabs={[
      { label: "Plans", content: <div className="panel">
        <h2>Plans</h2>
        <State {...plans} />
        {plans.items?.map((plan) => <PlanCard key={plan.id} plan={plan} others={others} canChange={canChange} onChange={plans.load} />)}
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

function PlanCard({ plan, others, canChange, onChange }: { plan: Plan; others: OtherVersion[]; canChange: boolean; onChange: () => void }) {
  return (
    <section className="card">
      <h3>{plan.name}</h3>
      {plan.versions.map((version) => <Version key={version.id} version={version} others={others.filter((o) => o.id !== version.id)} canChange={canChange} onChange={onChange} />)}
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

interface OtherVersion { id: string; name: string }

function RemoveButton({ name, path, onChange }: { name: string; path: string; onChange: () => void }) {
  return <Form button={`Remove ${name}`} onSend={async () => { await send("DELETE", path); onChange(); }}><span /></Form>;
}

function Version({ version, others, canChange, onChange }: { version: PlanVersion; others: OtherVersion[]; canChange: boolean; onChange: () => void }) {
  const draft = version.status === "Draft" && canChange;
  const path = `/plan-versions/${version.id}`;
  const larger = version.benefits.filter((b) => b.isLarger);
  const [forgets, setForgets] = useState<string[]>([]);
  return (
    <div className="version">
      <p><strong>Version {version.number}</strong>, {version.startsOn} to {version.endsOn}, yearly limit {naira(version.annualLimit)}{" "}
        <Pill tone={version.status === "Published" ? "good" : "neutral"}>{version.status}</Pill></p>
      {version.benefits.length > 0 && (
        <Table label={`Benefits of version ${version.number}`}>
          <thead><tr><th scope="col">Benefit</th><th scope="col">Limit</th><th scope="col">Not included</th>{draft && <th scope="col">Change</th>}</tr></thead>
          <tbody>{version.benefits.map((b) => (
            <tr key={b.id}><td>{b.name}<p className="small-note">{b.code}{b.isLarger && ". Larger limit"}</p></td>
              <td>{benefitRule(b)}{b.largerId && <p className="small-note">Also counts in {version.benefits.find((x) => x.id === b.largerId)?.name}</p>}
                {b.countsFrom && <p className="small-note">Counts care from {b.countsFrom}</p>}{b.continues.length > 0 && <p className="small-note">Continues {b.continues.join(", ")}</p>}</td><td>{b.exclusions ?? "Nothing noted"}</td>
              {draft && <td><RemoveButton name={b.name} path={`${path}/benefits/${b.id}`} onChange={onChange} /></td>}</tr>))}</tbody>
        </Table>
      )}
      {version.services.length > 0 && (
        <Table label={`Services of version ${version.number}`}>
          <thead><tr><th scope="col">Service</th><th scope="col">Price</th><th scope="col">Member pays</th><th scope="col">Benefit</th><th scope="col">Wait</th>{draft && <th scope="col">Change</th>}</tr></thead>
          <tbody>{version.services.map((s) => (
            <tr key={s.id}>
              <td>{s.code}, {s.description}<p className="small-note">{categoryText[s.category]}{s.needsAuthorization && ". Needs authorization before treatment"}{s.part !== "None" && `. ${partText[s.part]}`}{s.asksEye && ". Asks which eye"}</p></td><td className="amount">{naira(s.price)}</td>
              <td>{s.isCovered ? shareText(s.memberPercent, s.memberFixed) : "Not covered"}</td>
              <td>{version.benefits.find((b) => b.id === s.benefitId)?.name ?? "None"}</td><td>{s.waitingDays} days</td>
              {draft && <td><RemoveButton name={s.code} path={`${path}/services/${s.id}`} onChange={onChange} /></td>}
            </tr>))}</tbody>
        </Table>
      )}
      {draft && (
        <>
          {version.services.length === 0 && version.benefits.length === 0 && others.length > 0 && (
            <details><summary>Copy from another version</summary>
              <Form button="Copy" onSend={async ({ fromVersionId }) => { await send("POST", `${path}/copy`, { fromVersionId }); onChange(); }}>
                <p>Copies all benefits and services into this empty draft. You can change them before you publish.</p>
                <label className="field"><span>Version</span><select name="fromVersionId">{others.map((o) => <option key={o.id} value={o.id}>{o.name}</option>)}</select></label>
              </Form>
            </details>
          )}
          <details><summary>Add a benefit</summary>
            <Form button="Add benefit" onSend={async (v) => {
              await send("POST", `${path}/benefits`, {
                code: v.code, name: v.name, amountLimit: v.amountLimit || null, times: v.times ? Number(v.times) : null,
                everyMonths: v.everyMonths ? Number(v.everyMonths) : null, exclusions: v.exclusions || null,
                counting: v.counting, moneyMonths: v.moneyMonths ? Number(v.moneyMonths) : null, largerId: v.largerId || null,
                isLarger: v.isLarger !== "no", continuesEarlierUse: v.isLarger === "continues", continues: v.continues.split(/[\s,]+/).filter(Boolean),
              });
              onChange();
              return "Benefit added.";
            }}>
              <p>A benefit is a group of services that share limits. Add it first, then choose it for its services.</p>
              <Field label="Benefit code" name="code" maxLength={30} hint="Such as FRAMES. Keep the same code when you renew the plan: earlier uses are counted by it." />
              <Field label="Name" name="name" minLength={2} maxLength={80} />
              <Field label="Most the insurer pays in this plan period, in naira (optional)" name="amountLimit" required={false} inputMode="decimal" pattern="\d{1,13}(\.\d{1,2})?" hint="For example 50000.00" />
              <Field label="How many (optional)" name="times" type="number" required={false} min={1} max={100} />
              <Field label="In how many months (optional)" name="everyMonths" type="number" required={false} min={1} max={60} hint="Fill in both, or neither." />
              <label className="field"><span>What is counted?</span><select name="counting"><option value="Pieces">Pieces</option><option value="Pairs">Pairs of glasses: one frame and two lenses each</option></select></label>
              <Field label="Money starts again after how many months (optional)" name="moneyMonths" type="number" required={false} min={1} max={60} hint="Empty: with each new plan period. For example 24, if 100000 naira must last two years." />
              {larger.length > 0 && <label className="field"><span>Also counts in a larger limit</span><select name="largerId"><option value="">No</option>{larger.map((b) => <option key={b.id} value={b.id}>{b.name}</option>)}</select></label>}
              <label className="field"><span>Is this a larger limit over other benefits?</span><select name="isLarger"><option value="no">No</option><option value="new">Yes, new: care before this plan period does not count</option><option value="continues">Yes, and it continues: earlier care counts too</option></select>
                <small>A larger limit counts money only. Add it first, then the benefits below it.</small></label>
              <Field label="Codes of earlier benefits it continues (optional)" name="continues" required={false} maxLength={600} hint="Only if you gave it a new code, such as SPECTACLES. Their use then still counts." />
              <Field label="What is not included (optional)" name="exclusions" required={false} maxLength={200} hint="Clinics and members see this." />
            </Form>
          </details>
          <details><summary>Add a service</summary>
            <Form button="Add service" onSend={async (v) => {
              await send("POST", `${path}/services`, {
                code: v.code, description: v.description, isCovered: v.isCovered === "yes", price: v.price,
                memberPercent: v.memberFixed ? 0 : Number(v.memberPercent), waitingDays: Number(v.waitingDays),
                memberFixed: v.memberFixed || null, category: v.category, benefitId: v.benefitId || null, needsAuthorization: v.needsAuthorization === "yes",
                part: v.part, asksEye: v.asksEye === "yes",
              });
              onChange();
              return "Service added.";
            }}>
              <Field label="Code" name="code" maxLength={30} hint="Letters, digits and dashes, such as CONSULT" />
              <Field label="Description" name="description" minLength={2} maxLength={200} />
              <label className="field"><span>Kind of service</span><select name="category">{Object.entries(categoryText).map(([value, text]) => <option key={value} value={value}>{text}</option>)}</select></label>
              <label className="field"><span>Covered?</span><select name="isCovered"><option value="yes">Yes</option><option value="no">No</option></select></label>
              <Field label="Price in naira" name="price" inputMode="decimal" pattern="\d{1,13}(\.\d{1,2})?" hint="The most the plan accepts for one piece, for example 15000.00" />
              <Field label="Member pays, in percent" name="memberPercent" type="number" min={0} max={100} step="0.01" defaultValue="10" />
              <Field label="Or a fixed amount in naira (optional)" name="memberFixed" required={false} inputMode="decimal" pattern="\d{1,13}(\.\d{1,2})?" hint="Paid once per service line. If you fill this in, the percentage is not used." />
              <label className="field"><span>Benefit</span><select name="benefitId"><option value="">None, only the yearly limit</option>{version.benefits.filter((b) => !b.isLarger).map((b) => <option key={b.id} value={b.id}>{b.name}</option>)}</select></label>
              <label className="field"><span>Must a clinic ask before treatment?</span><select name="needsAuthorization"><option value="no">No</option><option value="yes">Yes, it needs an authorization</option></select></label>
              <label className="field"><span>Part of a pair of glasses</span><select name="part">{Object.entries(partText).map(([value, text]) => <option key={value} value={value}>{text}</option>)}</select></label>
              <label className="field"><span>Must a clinic say which eye?</span><select name="asksEye"><option value="no">No</option><option value="yes">Yes</option></select></label>
              <Field label="Waiting period in days" name="waitingDays" type="number" min={0} max={730} defaultValue="0" />
            </Form>
          </details>
          <Form button="Publish" onSend={async ({ acceptRestarts }) => {
            const restarts = await get<string[]>(`${path}/restarts`);
            setForgets(restarts);
            if (restarts.length > 0 && acceptRestarts !== "yes") throw new Error("Not published. This version would forget earlier use. Read the list first.");
            if (!await confirmFirst("Publish this version? It can never be changed afterwards.", "Yes, publish")) return;
            await send("POST", `${path}/publish`, { acceptRestarts: acceptRestarts === "yes" });
            onChange();
          }}>
            <p>Publishing makes this version final.</p>
            {forgets.length > 0 && (
              <div className="answer unsure"><h4>Limits that would start again</h4>
                <ul>{forgets.map((f) => <li key={f}>{f}</li>)}</ul>
                <p>Members could then use a benefit twice. Usually you want to remove the benefit and add it again with the codes it continues.</p>
                <label className="field"><span>What do you want?</span><select name="acceptRestarts"><option value="no">Do not publish, I will correct it</option><option value="yes">Start these limits again on purpose</option></select></label></div>)}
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
