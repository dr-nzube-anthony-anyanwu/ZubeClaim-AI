"use client";

import Link from "next/link";
import { Area, Field, Form } from "../../../components/form";
import { Table } from "../../../components/table";
import { send, type Hints as Found, type Reading } from "../../../lib/api-client";
import { naira } from "../../../lib/coverage-text";
import { allSame, hintDetail, hintText, readingText, readValue, valueText } from "../../../lib/hint-text";

/** What the computer noticed. It never decides: a person looks, answers and is free to approve. */
export function Hints({ claimId, found, canAnswer, onChange }: { claimId: string; found: Found; canAnswer: boolean; onChange: () => void }) {
  const path = `/claims/${claimId}`;
  const busy = found.state === "Waiting" || found.state === "Running";
  return (
    <>
      <div className="panel">
        <h2>Worth a closer look</h2>
        <p>Hints from the computer. They can be wrong, and you decide.</p>
        {busy && <p role="status">Still checking{found.documentsWaiting > 0 ? `; ${found.documentsWaiting} document(s) not read yet` : ""}. You can work without waiting.</p>}
        {found.state === "Failed" && (canAnswer
          ? <Form button="Check again" onSend={async () => { await send("POST", `${path}/hints/retry`); onChange(); }}><p>The check did not work. Please look at everything yourself, or try again.</p></Form>
          : <p>The check did not work.</p>)}
        {found.state === null && <p>This claim is older than this check.</p>}
        {found.state === "Done" && found.hints.length === 0 && <p>Nothing noticed.</p>}
        {found.hints.map((h) => (
          <section className={h.strength === "Strong" ? "card strong" : "card"} key={`${h.id}-${h.isUseful}`}>
            <h3>{hintText[h.kind].title}{h.strength === "Strong" && h.isUseful === null && <span className="tag">Needs your answer</span>}</h3>
            <p>{hintText[h.kind].why}{hintDetail(h) && ` ${hintDetail(h)}.`}{" "}
              {h.relatedClaimId && <Link href={`/claims/${h.relatedClaimId}`}>Open the other claim</Link>}</p>
            {h.isUseful !== null && <p><strong>{h.isUseful ? "Useful" : "Not useful"}:</strong> {h.note}</p>}
            {h.isUseful === null && canAnswer && (
              <details open={h.strength === "Strong"}><summary>Answer<span className="sr-only"> {hintText[h.kind].title}</span></summary>
                <Form button="Save answer" onSend={async ({ isUseful, note }) => { await send("POST", `${path}/hints/${h.id}/answer`, { isUseful: isUseful === "yes", note }); onChange(); }}>
                  <label className="field"><span>Was this hint useful?</span>
                    <select name="isUseful"><option value="yes">Yes, it points at something</option><option value="no">No, there is a normal reason</option></select></label>
                  <Area label="What did you find?" name="note" minLength={5} />
                </Form></details>)}
          </section>))}
      </div>
      {found.readings.map((r) => <ReadDocument key={r.documentId} reading={r} path={path} canAnswer={canAnswer} onChange={onChange} />)}
    </>
  );
}

function ReadDocument({ reading, path, canAnswer, onChange }: { reading: Reading; path: string; canAnswer: boolean; onChange: () => void }) {
  return (
    <div className="panel">
      <h2>Document and claim: {reading.fileName}</h2>
      <p>{readingText[reading.status]}{reading.pages > 0 && `, ${reading.pages} page(s)`}{reading.usedOcr && ". Read from a picture, so mistakes are more likely"}.{reading.status === "Read" && allSame(reading) && " Everything found matches the claim."}</p>
      {reading.values.length > 0 && (
        <Table label={`Values in ${reading.fileName}`}>
          <thead><tr><th scope="col">Value</th><th scope="col">Document</th><th scope="col">Claim</th><th scope="col">Where</th></tr></thead>
          <tbody>{reading.values.map((v) => (
            <tr key={v.id}>
              <td>{valueText[v.name]}</td>
              <td>{readValue(v)}{v.agreement === "Differs" && <span className="tag">Differs</span>}
                {v.correction && <p>Corrected by a reviewer: <strong>{v.correction}</strong></p>}
                {canAnswer && <details><summary>Correct<span className="sr-only"> {valueText[v.name]}</span></summary>
                  <Form button="Save correction" onSend={async ({ value }) => { await send("POST", `${path}/readings/${v.id}/correction`, { value }); onChange(); }}>
                    <Field label="What the document really says" name="value" maxLength={200} /></Form></details>}</td>
              <td>{v.claimed === null ? "Not in the claim" : v.name === "Total" ? naira(v.claimed) : v.claimed}</td>
              <td>{v.page && <>Page {v.page}: &quot;{v.quote}&quot;</>}</td>
            </tr>))}</tbody>
        </Table>)}
    </div>
  );
}
