"use client";

import { useCallback, useEffect, useState } from "react";
import { Field, Form } from "../../components/form";
import { confirmFirst } from "../../components/confirm";
import { Table } from "../../components/table";
import { State, useList } from "../../components/list";
import { get, rolesFor, send, type Duty, type InsuredMember, type Me, type Staff } from "../../lib/api-client";
import { chosenDuties, dutiesOf, dutyHint, dutyText, everyDuty } from "../../lib/duty-text";
import { roleText } from "../../lib/portal-text";

export function StaffPanel({ organization, myEmail }: { organization: NonNullable<Me["organization"]>; myEmail: string }) {
  const base = `/organizations/${organization.id}`;
  const { items, problem, load } = useList<Staff>(`${base}/staff`);
  const [message, setMessage] = useState<string | null>(null);

  async function change(person: Staff, update: Partial<Staff>) {
    setMessage(null);
    try {
      await send("PATCH", `${base}/staff/${person.id}`, { role: person.role, status: person.status, ...update });
      load();
    } catch (error) {
      setMessage(error instanceof Error ? error.message : "Something went wrong.");
    }
  }

  async function reset(person: Staff) {
    if (!await confirmFirst(`Reset sign-in for ${person.displayName}? They will need a new password and must set up two-step sign-in again.`, "Yes, reset")) return;
    try {
      await send("POST", `${base}/staff/${person.id}/reset-sign-in`);
      setMessage(`A reset link was sent to ${person.email}. While testing, it is in your private outbox folder.`);
    } catch (error) {
      setMessage(error instanceof Error ? error.message : "Something went wrong.");
    }
  }

  return (
    <div className="panel">
      <h2>Staff</h2>
      <State items={items} problem={problem} />
      {items && items.length > 0 && (
        <Table label="Staff">
          <thead><tr><th scope="col">Name</th><th scope="col">Email</th><th scope="col">Role</th><th scope="col">Access</th></tr></thead>
          <tbody>{items.map((person) => (
            <tr key={person.id}>
              <td>{person.displayName}</td><td>{person.email}</td><td>{roleText[person.role]}{organization.type === "Provider" && <p className="small-note">{dutiesOf(person.duties)}</p>}</td>
              <td><button type="button" className="quiet"
                onClick={() => change(person, { status: person.status === "Active" ? "Suspended" : "Active" })}>
                {person.status === "Active" ? "Suspend" : "Restore"}<span className="sr-only"> {person.displayName}</span></button>{" "}
                {person.status === "Active" && <button type="button" className="quiet" onClick={() => reset(person)}>
                  Reset sign-in<span className="sr-only"> for {person.displayName}</span></button>}</td>
            </tr>))}</tbody>
        </Table>
      )}
      <p role="status">{message}</p>
      {organization.type === "Provider" && items && items.some((s) => s.email !== myEmail) && <DutiesOfStaff staff={items.filter((s) => s.email !== myEmail)} base={base} onChange={load} />}
      <h3>Invite someone</h3>
      <Form button="Send invitation" onSend={async ({ email, role, ...ticked }) => {
        await send("POST", `${base}/invitations`, { email, role, ...(organization.type === "Provider" && { duties: chosenDuties(ticked) }) });
        return "Invitation created. While testing, it is a file in your private outbox folder.";
      }}>
        <Field label="Email" name="email" type="email" hint="Use a fictional address ending in .example" />
        <label className="field"><span>Role</span>
          <select name="role" required defaultValue=""><option value="" disabled>Please choose</option>{rolesFor[organization.type].map((role) => <option key={role} value={role}>{roleText[role]}</option>)}</select>
        </label>
        {organization.type === "Provider" && <DutyBoxes ticked={["FrontDesk"]} />}
      </Form>
    </div>
  );
}

/** One box for each duty, with what the person will see. */
function DutyBoxes({ ticked }: { ticked: Duty[] }) {
  return (
    <fieldset><legend>Duties</legend>
      {everyDuty.map((d) => <label className="tick-box" key={d}><input type="checkbox" name={d} defaultChecked={ticked.includes(d)} /> <span>{dutyText[d]}<small className="small-note"> {dutyHint[d]}</small></span></label>)}
    </fieldset>
  );
}

function DutiesOfStaff({ staff, base, onChange }: { staff: Staff[]; base: string; onChange: () => void }) {
  return (
    <details><summary>Change duties</summary>
      <p>A change works at once. The insurance desk and billing need two-step sign-in, which the person sets up at the next page.</p>
      {staff.map((person) => (
        <section className="card" key={`${person.id}-${person.duties.join()}`}><h3>{person.displayName}</h3>
          <Form button="Save duties" onSend={async (values) => {
            await send("PATCH", `${base}/staff/${person.id}`, { role: person.role, status: person.status, duties: chosenDuties(values) });
            onChange();
            return "Saved.";
          }}><DutyBoxes ticked={person.duties} /></Form></section>))}
    </details>
  );
}

/** Small clinics need administrators who also do the work. It is recorded in the activity log. */
export function OwnDuties({ duties, onChange }: { duties: Duty[]; onChange: () => void }) {
  return (
    <div className="panel"><h2>Your own duties</h2>
      <Form key={duties.join()} button="Save my duties" onSend={async (values) => { await send("POST", "/me/duties", { duties: chosenDuties(values) }); onChange(); return "Saved."; }}>
        <p>As the administrator you may give duties to yourself. Your clinic&apos;s activity shows it.</p><DutyBoxes ticked={duties} /></Form></div>
  );
}

export function MemberAccounts() {
  const { items, problem, load } = useList<InsuredMember>("/insured-members");
  return (
    <div className="panel">
      <h2>Members who can sign in</h2>
      <p>A member with an account sees only their own cover and claims, and those of a child linked below.</p>
      <State items={items} problem={problem} empty="No members yet. Add them under Plans and members." />
      {items?.map((m) => (
        <section className="card" key={`${m.id}-${m.hasAccount}`}>
          <h3>{m.memberNumber}, {m.displayName}</h3>
          {m.hasAccount ? (
            <Form button="End access" onSend={async () => {
              if (!await confirmFirst(`End ${m.displayName}'s access to this record?`, "Yes, end access")) return;
              await send("DELETE", `/insured-members/${m.id}/account`);
              load();
            }}><p>Has an account.</p></Form>
          ) : (
            <details><summary>Invite<span className="sr-only"> {m.displayName}</span></summary>
              <Form button="Send link" onSend={async ({ email }) => {
                await send("POST", `/insured-members/${m.id}/account`, { email });
                return "Link created. While testing, it is a file in your private outbox folder.";
              }}><Field label="The member's email" name="email" type="email" hint="Check it carefully: this person will see the member's claims. Use a fictional address ending in .example" /></Form>
            </details>
          )}
        </section>))}
    </div>
  );
}

export function AuthorizationDays() {
  const [days, setDays] = useState<number | null>(null);
  const load = useCallback(() => { get<{ days: number }>("/insurer-settings/authorization-days").then((s) => setDays(s.days), () => setDays(null)); }, []);
  useEffect(load, [load]);
  if (days === null) return null;
  return (
    <div className="panel">
      <h2>Authorizations</h2>
      <Form button="Save" onSend={async (values) => { await send("POST", "/insurer-settings/authorization-days", { days: Number(values.days) }); load(); return "Saved. It applies to new approvals."; }}>
        <Field key={days} label="Days in which an approved treatment can happen" name="days" type="number" min={7} max={90} defaultValue={days} hint="7 to 90. After the last day the benefit stays set aside for 14 more days, so the clinic can send its claim." />
      </Form>
    </div>
  );
}

export function AnswerTime() {
  const [time, setTime] = useState<{ hours: number; lateDays: number } | null>(null);
  const load = useCallback(() => { get<{ hours: number; lateDays: number }>("/insurer-settings/answer-time").then(setTime, () => setTime(null)); }, []);
  useEffect(load, [load]);
  if (time === null) return null;
  return (
    <div className="panel">
      <h2>Your time to answer</h2>
      <Form button="Save" onSend={async (values) => { await send("POST", "/insurer-settings/answer-time", { hours: Number(values.hours), lateDays: Number(values.lateDays) }); load(); return "Saved. It applies to new requests."; }}>
        <p>Clinics see this time on every request. It also runs at night and on weekends, and rests while you wait for the clinic&apos;s reply. If it ends, nothing is approved by itself.</p>
        <Field key={`h${time.hours}`} label="Hours to answer a request" name="hours" type="number" min={1} max={24} defaultValue={time.hours} hint="1 to 24." />
        <Field key={`d${time.lateDays}`} label="Days after treatment in which a clinic can still ask" name="lateDays" type="number" min={2} max={30} defaultValue={time.lateDays} hint="2 to 30. The clinic must say why it is late." />
      </Form>
    </div>
  );
}

export function SecondApproval() {
  const [amount, setAmount] = useState<string | null>(null);
  const load = useCallback(() => { get<{ amount: string }>("/insurer-settings/second-approval").then((s) => setAmount(s.amount), () => setAmount(null)); }, []);
  useEffect(load, [load]);
  if (amount === null) return null;
  return (
    <div className="panel">
      <h2>Large claims</h2>
      <Form button="Save" onSend={async (values) => { await send("POST", "/insurer-settings/second-approval", values); load(); return "Saved. It applies to new decisions."; }}>
        <Field key={amount} label="Two reviewers are needed when we would pay more than (naira)" name="amount" inputMode="decimal" pattern="\d{1,13}(\.\d{1,2})?" defaultValue={amount} />
      </Form>
    </div>
  );
}
