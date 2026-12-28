"use client";

import { useCallback, useEffect, useState } from "react";
import { Field, Form } from "../../components/form";
import { get, rolesFor, send, type InsuredMember, type Me, type Organization, type Staff } from "../../lib/api-client";
import { words } from "./account";

function useList<T>(path: string) {
  const [items, setItems] = useState<T[] | null>(null);
  const [problem, setProblem] = useState<string | null>(null);
  const load = useCallback(() => {
    get<T[]>(path).then(setItems, (error: unknown) => setProblem(error instanceof Error ? error.message : "Something went wrong."));
  }, [path]);
  useEffect(load, [load]);
  return { items, problem, load };
}

function State({ items, problem }: { items: unknown[] | null; problem: string | null }) {
  if (problem) return <p role="alert" className="problem">{problem}</p>;
  if (!items) return <p role="status">Loading</p>;
  return items.length === 0 ? <p>Nothing here yet.</p> : null;
}

export function StaffPanel({ organization }: { organization: NonNullable<Me["organization"]> }) {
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

  return (
    <div className="panel">
      <h2>Staff</h2>
      <State items={items} problem={problem} />
      {items && items.length > 0 && (
        <div className="table"><table>
          <thead><tr><th scope="col">Name</th><th scope="col">Email</th><th scope="col">Role</th><th scope="col">Access</th></tr></thead>
          <tbody>{items.map((person) => (
            <tr key={person.id}>
              <td>{person.displayName}</td><td>{person.email}</td><td>{words(person.role)}</td>
              <td><button type="button" className="quiet"
                onClick={() => change(person, { status: person.status === "Active" ? "Suspended" : "Active" })}>
                {person.status === "Active" ? "Suspend" : "Restore"}<span className="hidden"> {person.displayName}</span></button></td>
            </tr>))}</tbody>
        </table></div>
      )}
      <p role="status" className="problem">{message}</p>
      <h3>Invite someone</h3>
      <Form button="Send invitation" onSend={async ({ email, role }) => {
        await send("POST", `${base}/invitations`, { email, role });
        return "Invitation created. While testing, it is a file in your private outbox folder.";
      }}>
        <Field label="Email" name="email" type="email" hint="Use a fictional address ending in .example" />
        <label className="field"><span>Role</span>
          <select name="role">{rolesFor[organization.type].map((role) => <option key={role} value={role}>{words(role)}</option>)}</select>
        </label>
      </Form>
    </div>
  );
}

export function Organizations() {
  const { items, problem, load } = useList<Organization>("/organizations");
  return (
    <div className="panel">
      <h2>Organizations</h2>
      <State items={items} problem={problem} />
      {items && <ul>{items.map((o) => <li key={o.id}>{o.displayName} ({o.type.toLowerCase()})</li>)}</ul>}
      <h3>Add an organization</h3>
      <Form button="Add" onSend={async ({ displayName, type, administratorEmail }) => {
        await send("POST", "/organizations", { displayName, type, administratorEmail });
        load();
        return "Added. Its first administrator has an invitation in your private outbox folder.";
      }}>
        <Field label="Name" name="displayName" minLength={2} maxLength={200} />
        <label className="field"><span>Type</span>
          <select name="type"><option value="Provider">Provider</option><option value="Insurer">Insurer</option></select></label>
        <Field label="First administrator's email" name="administratorEmail" type="email" />
      </Form>
    </div>
  );
}

export function InsuredMembers() {
  const { items, problem } = useList<InsuredMember>("/insured-members");
  return (
    <div className="panel">
      <h2>Insured members</h2>
      <State items={items} problem={problem} />
      {items && <ul>{items.map((m) => <li key={m.id}>{m.memberNumber}, {m.displayName}</li>)}</ul>}
    </div>
  );
}
