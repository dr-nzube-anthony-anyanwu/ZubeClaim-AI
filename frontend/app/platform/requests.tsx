"use client";

import { confirmFirst } from "../../components/confirm";
import { Form } from "../../components/form";
import { State, useList } from "../../components/list";
import { Pill } from "../../components/pill";
import { Table } from "../../components/table";
import { answerText, refusalText, verificationText } from "../../lib/access-text";
import { send, type AccessRequest } from "../../lib/api-client";
import { typeText } from "../../lib/portal-text";

export function Verification() {
  return (
    <label className="field"><span>How did you check this organization?</span>
      <select name="verification" required defaultValue=""><option value="" disabled>Please choose</option>
        {Object.entries(verificationText).map(([value, text]) => <option key={value} value={value}>{text}</option>)}</select></label>
  );
}

/** What visitors typed is always shown as plain text, never as a link. */
export function Requests({ onChange }: { onChange: () => void }) {
  const { items, problem, load } = useList<AccessRequest>("/platform/access-requests");
  const waiting = items?.filter((r) => r.state === "Waiting") ?? [];
  const answered = items?.filter((r) => r.state !== "Waiting") ?? [];
  const refresh = () => { load(); onChange(); };
  return (
    <>
      <div className="panel">
        <h2>Waiting requests{waiting.length > 0 && ` (${waiting.length})`}</h2>
        <p>Anybody can send a request, and everything in it may be false. Check the organization with contact details that you found yourself, not with the ones below.</p>
        <State items={items && waiting} problem={problem} empty="No request is waiting." />
        {waiting.map((r) => <Waiting key={r.id} request={r} onDone={refresh} />)}
      </div>
      {answered.length > 0 && (
        <div className="panel">
          <h2>Answered requests</h2>
          <p>Personal details are deleted 30 days after the answer.</p>
          <Table label="Answered requests">
            <thead><tr><th scope="col">Organization</th><th scope="col">Answer</th><th scope="col">Type</th><th scope="col">Asked</th><th scope="col">Answered</th></tr></thead>
            <tbody>{answered.map((r) => (
              <tr key={r.id}><td>{r.organizationName}</td><td><Pill tone={r.state === "Approved" ? "good" : r.state === "Refused" ? "danger" : "neutral"}>{answerText(r)}</Pill></td>
                <td>{typeText[r.type]}</td><td>{new Date(r.createdAt).toLocaleDateString()}</td><td>{r.decidedAt && new Date(r.decidedAt).toLocaleDateString()}</td></tr>))}</tbody>
          </Table>
        </div>
      )}
    </>
  );
}

function Waiting({ request: r, onDone }: { request: AccessRequest; onDone: () => void }) {
  const path = `/platform/access-requests/${r.id}`;
  return (
    <section className={r.similarName ? "card strong" : "card"} aria-label={r.organizationName}>
      <div className="card-head"><h3>{r.organizationName}</h3><Pill tone="info">{typeText[r.type]}</Pill></div>
      {r.similarName && <p><strong>Take care:</strong> the name is like the existing organization &quot;{r.similarName}&quot;. It may be the same one, or pretend to be.</p>}
      <dl className="facts"><div><dt>City</dt><dd>{r.city}</dd></div><div><dt>Contact</dt><dd>{r.contactName}, {r.jobTitle}</dd></div>
        <div><dt>Email</dt><dd>{r.email}</dd></div><div><dt>Asked</dt><dd>{new Date(r.createdAt).toLocaleString()}</dd></div></dl>
      <Form button="Approve" onSend={async ({ verification }) => {
        if (!await confirmFirst(`Approve ${r.organizationName}? It becomes an organization, and ${r.email} is invited as its administrator.`, "Yes, approve")) return;
        await send("POST", `${path}/approve`, { verification });
        onDone();
      }}><Verification /></Form>
      <details><summary>Refuse<span className="sr-only"> {r.organizationName}</span></summary>
        <Form button="Refuse request" onSend={async ({ reason }) => {
          if (!await confirmFirst(`Refuse ${r.organizationName}? This cannot be undone. Nobody is told automatically.`, "Yes, refuse")) return;
          await send("POST", `${path}/refuse`, { reason });
          onDone();
        }}>
          <label className="field"><span>Why?</span><select name="reason">{Object.entries(refusalText).map(([value, text]) => <option key={value} value={value}>{text}</option>)}</select></label>
        </Form></details>
    </section>
  );
}
