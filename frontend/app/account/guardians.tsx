"use client";

import { confirmFirst } from "../../components/confirm";
import { Form } from "../../components/form";
import { State, useList } from "../../components/list";
import { Pill } from "../../components/pill";
import { send, type GuardianLink, type InsuredMember } from "../../lib/api-client";
import { linkText, proofText, relationText } from "../../lib/family-text";

/** Only the insurer's administrator says who may see a child's cover. */
export function Guardians() {
  const links = useList<GuardianLink>("/guardian-links");
  const members = useList<InsuredMember>("/insured-members");
  const label = (id: string) => { const m = members.items?.find((x) => x.id === id); return m ? `${m.memberNumber}, ${m.displayName}` : "this member"; };
  const adults = members.items?.filter((m) => m.hasAccount) ?? [];
  return (
    <div className="panel">
      <h2>Parents and guardians</h2>
      <p>A verified parent or guardian sees one child&apos;s cover and claims, and can appeal for the child. It stops by itself on the 18th birthday. Adults, such as a partner, are never shown to anybody else.</p>
      <State {...links} empty="No links yet." />
      {links.items?.map((l) => (
        <section className="card" key={`${l.id}-${l.isActive}`}>
          <div className="card-head"><h3>{l.childNumber}, {l.childName}</h3><Pill tone={l.isActive ? "good" : "neutral"}>{l.isActive ? "Can see this child" : "No access"}</Pill></div>
          <p>{relationText[l.relation]}: {l.guardianNumber}, {l.guardianName}. Checked: {proofText[l.proof].toLowerCase()}, on {new Date(l.createdAt).toLocaleDateString()}.</p>
          <p className="small-note">{linkText(l)}</p>
          {!l.endedAt && l.isActive && <Form button="End this link" onSend={async () => {
            if (!await confirmFirst(`End ${l.guardianName}'s access to ${l.childName}? It works at once.`, "Yes, end it")) return;
            await send("POST", `/guardian-links/${l.id}/end`);
            links.load();
          }}><span /></Form>}
        </section>))}
      {adults.length > 0 && (
        <details><summary>Link a parent or guardian to a child</summary>
          <Form button="Link them" onSend={async (values) => {
            if (!await confirmFirst(`Let ${label(values.guardianId)} see everything about the cover and claims of ${label(values.childId)}?`, "Yes, I checked the proof")) return;
            await send("POST", "/guardian-links", values);
            links.load();
            return "Linked. They see the child under My cover.";
          }}>
            <label className="field"><span>Child, under 18</span>
              <select name="childId" required defaultValue=""><option value="" disabled>Please choose</option>{members.items?.map((m) => <option key={m.id} value={m.id}>{m.memberNumber}, {m.displayName}</option>)}</select></label>
            <label className="field"><span>Parent or guardian, a member with an account</span>
              <select name="guardianId" required defaultValue=""><option value="" disabled>Please choose</option>{adults.map((m) => <option key={m.id} value={m.id}>{m.memberNumber}, {m.displayName}</option>)}</select></label>
            <label className="field"><span>Who is this to the child?</span>
              <select name="relation" required defaultValue=""><option value="" disabled>Please choose</option>{Object.entries(relationText).map(([key, text]) => <option key={key} value={key}>{text}</option>)}</select></label>
            <label className="field"><span>What did you look at?</span>
              <select name="proof" required defaultValue=""><option value="" disabled>Please choose</option>{Object.entries(proofText).map(([key, text]) => <option key={key} value={key}>{text}</option>)}</select></label>
          </Form>
        </details>
      )}
    </div>
  );
}
