"use client";

import { confirmFirst } from "../../../components/confirm";
import { Area, Field, Form } from "../../../components/form";
import { send, type Authorization } from "../../../lib/api-client";
import { treatedText } from "../../../lib/authorization-text";

/** What the clinic noted about treatment before the answer. A mistake stays readable. */
export function TreatedNotes({ request, canChange, path, onChange }: { request: Authorization; canChange: boolean; path: string; onChange: () => void }) {
  return request.treated.map((n) => n.isRevoked
    ? <p className="small-note" key={n.id}>A note about treatment on {n.treatedOn} was marked as a mistake.</p>
    : (
      <div className="answer unsure" key={n.id}><h3>Treated without an answer</h3>
        <p>{treatedText[n.reason]}, treated on {n.treatedOn}. This is not an approval. A claim gets nothing for it unless the insurer approves.</p>
        {canChange && <Form quiet button="This note is a mistake" onSend={async () => {
          if (!await confirmFirst("Mark this note as a mistake? Both stay in the history.", "Yes, it is a mistake")) return;
          await send("POST", `${path}/treated/${n.id}/revoke`);
          onChange();
        }}><span /></Form>}
      </div>));
}

export function TreatedForm({ isOver, path, onChange }: { isOver: boolean; path: string; onChange: () => void }) {
  return (
    <div className="panel"><h2>Already treated?</h2>
      <Form button="Note the treatment" onSend={async ({ reason, treatedOn }) => {
        await send("POST", `${path}/treated`, { reason, treatedOn });
        onChange();
      }}>
        <p>Write it down when the patient could not wait. The insurer sees it. It is not an approval, and the insurer still has to answer.</p>
        <label className="field"><span>Why before the answer?</span>
          <select name="reason" required defaultValue=""><option value="" disabled>Choose</option><option value="Urgent">{treatedText.Urgent}</option>{isOver && <option value="NoAnswer">{treatedText.NoAnswer}</option>}</select></label>
        <Field label="Day of treatment" name="treatedOn" type="date" />
      </Form></div>
  );
}

/** For reviewers. The clinic never learns that a second reviewer is being asked. */
export function WithdrawPanel({ request, isReviewer, step }: { request: Authorization; isReviewer: boolean; step: (name: string, extra?: object) => Promise<void> }) {
  const { withdrawal, canWithdraw } = request;
  if (withdrawal) return (
    <div className="panel"><h2>Take the approval back?</h2>
      <p>Asked by {withdrawal.byMe ? "you" : "a colleague"}. Reason: {withdrawal.reason}</p>
      {withdrawal.byMe ? <p>Two reviewers approved this, so a second one must agree. Until then the approval stays good.</p> : isReviewer && <>
        {canWithdraw && <Form button="I agree, take it back" onSend={async () => { if (await confirmFirst("Take this approval back? The clinic and the patient will read the reason. This cannot be undone.", "Yes, take it back")) await step("withdraw/answer", { agreed: true }); }}><span /></Form>}
        <Form button="Keep the approval" onSend={() => step("withdraw/answer", { agreed: false })}><span /></Form></>}
    </div>);
  return canWithdraw && (
    <div className="panel"><h2>Approved by mistake?</h2>
      <Form button="Take the approval back" onSend={async ({ reason }) => { if (await confirmFirst("Take this approval back? The clinic and the patient will read the reason. This cannot be undone.", "Yes, take it back")) await step("withdraw", { reason }); }}>
        <p>Only before the day of care, and only while no claim uses it. The benefit is then free again. What two reviewers approved, two must take back.</p>
        <Area label="Why? The clinic and the patient read this" name="reason" />
      </Form></div>
  );
}
