"use client";

import { useCallback, useEffect, useState } from "react";
import { Only } from "../../components/app-frame";
import { confirmFirst } from "../../components/confirm";
import { Tabs } from "../../components/tabs";
import { Table } from "../../components/table";
import { Field, Form } from "../../components/form";
import { get, send, type Platform } from "../../lib/api-client";
import { newestOnly } from "../../lib/newest-only";
import { typeText } from "../../lib/portal-text";
import { Requests, Verification } from "./requests";

export function PlatformDesk() {
  return <Only roles={["PlatformOperator"]}>{() => <Desk />}</Only>;
}

function Desk() {
  const [platform, setPlatform] = useState<Platform | "failed" | null>(null);
  const [message, setMessage] = useState<string | null>(null);
  const [ask] = useState(newestOnly);
  const load = useCallback(() => { ask(get<Platform>("/platform"), setPlatform, () => setPlatform("failed")); }, [ask]);
  useEffect(load, [load]);

  if (platform === null) return <p role="status">Loading</p>;
  if (platform === "failed") return <p role="alert">The service is not available right now. Please try again.</p>;

  async function act(question: string, path: string, body: object, done: string) {
    if (!await confirmFirst(question, "Yes, continue")) return;
    setMessage(null);
    try {
      await send("POST", path, body);
      setMessage(done);
      load();
    } catch (error) {
      setMessage(error instanceof Error ? error.message : "Something went wrong.");
    }
  }

  const { health } = platform;
  const numbers: [string, number][] = [["Sign-ins, last 24 hours", health.signInsToday], ["Refused sign-ins, last 24 hours", health.refusedSignInsToday],
    ["Sign-in resets, last 7 days", health.resetsThisWeek], ["Payments without an answer", health.paymentsWithoutAnswer], ["Documents waiting for a scan", health.documentsWaiting]];
  return (
    <>
      <p className="notice">You see organizations and totals. Members, claims and documents are not visible here.</p>
      <Tabs label="Platform" tabs={[
        { label: "Requests", content: <Requests onChange={load} /> },
        { label: "Organizations", content: <div className="panel">
        <h2>Organizations</h2>
        <Table label="Organizations">
          <thead><tr><th scope="col">Name</th><th scope="col">Type</th><th scope="col">Staff</th><th scope="col">Claims</th><th scope="col">Access</th></tr></thead>
          <tbody>{platform.organizations.map((o) => (
            <tr key={o.id}><td>{o.name}{o.status === "Suspended" && <strong> (suspended)</strong>}</td><td>{typeText[o.type]}</td><td>{o.staff}</td><td>{o.claims}</td>
              <td>{o.type !== "Platform" && <>
                <button type="button" className="quiet" onClick={() => o.status === "Active"
                  ? act(`Suspend ${o.name}? All its staff lose access at once.`, `/platform/organizations/${o.id}/status`, { status: "Suspended" }, `${o.name} is suspended.`)
                  : act(`Restore ${o.name}?`, `/platform/organizations/${o.id}/status`, { status: "Active" }, `${o.name} has access again.`)}>
                  {o.status === "Active" ? "Suspend" : "Restore"}<span className="sr-only"> {o.name}</span></button>{" "}
                {o.status === "Active" && o.staff > 0 && <button type="button" className="quiet" onClick={() =>
                  act(`Reset the sign-in of ${o.name}'s only administrator? First make sure the request is genuine.`, `/platform/organizations/${o.id}/reset-administrator`, {},
                    "A reset link was sent to the administrator. While testing, it is in your private outbox folder.")}>
                  Reset administrator<span className="sr-only"> of {o.name}</span></button>}
                {o.status === "Active" && o.staff === 0 && <details><summary>Nobody has joined<span className="sr-only"> {o.name}</span></summary>
                  <Form button="Send a new invitation" onSend={async ({ email }) => {
                    if (!await confirmFirst(`Invite ${email} as the administrator of ${o.name}? Earlier links stop working.`, "Yes, invite")) return;
                    await send("POST", `/platform/organizations/${o.id}/invitation`, { email });
                    return "Invitation created. While testing, it is a file in your private outbox folder.";
                  }}><Field label="Administrator's email" name="email" type="email" /></Form></details>}</>}</td></tr>))}</tbody>
        </Table>
        <p role="status">{message}</p>
        <h3>Add an organization</h3>
        <Form button="Add" onSend={async ({ displayName, type, administratorEmail, verification }) => {
          await send("POST", "/organizations", { displayName, type, administratorEmail, verification });
          load();
          return "Added. Its first administrator has an invitation in your private outbox folder.";
        }}>
          <Field label="Name" name="displayName" minLength={2} maxLength={200} />
          <label className="field"><span>Type</span>
            <select name="type"><option value="Provider">Clinic or hospital</option><option value="Insurer">Insurer</option></select></label>
          <Field label="First administrator's email" name="administratorEmail" type="email" />
          <Verification />
        </Form>
      </div> },
      ]} />
      <section aria-labelledby="health"><h2 id="health" className="section-title">System health</h2>
        <ul className="tiles">{numbers.map(([label, count]) => <li className="tile" key={label}><div><span className="tile-label">{label}</span><strong>{count}</strong></div></li>)}</ul>
        <p>Language models: {health.modelCallsToday} of {health.modelCallsPerDay} calls in 24 hours, ${health.modelUsdTotal.toFixed(5)} of ${health.modelUsdLimit.toFixed(2)} spent in total.</p></section>
    </>
  );
}
