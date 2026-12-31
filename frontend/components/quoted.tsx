import type { QuotedOption } from "../lib/api-client";
import { eyeNote } from "../lib/claim-text";
import { naira } from "../lib/coverage-text";
import { lineNote, optionName } from "../lib/quotation-text";
import { Pill } from "./pill";
import { Table } from "./table";

/** One choice: what the patient pays stands first and largest. Every choice looks the same, whatever it costs. */
export function QuotedChoice({ option, chosen, children }: { option: QuotedOption; chosen: boolean; children?: React.ReactNode }) {
  return (
    <section className="card">
      <div className="card-head"><h3>{optionName(option.number)}</h3>{chosen && <Pill tone="info">The patient&apos;s choice</Pill>}</div>
      <dl className="sum"><div><dt>Patient pays</dt><dd><strong>{naira(option.patientPays)}</strong></dd></div><div><dt>Insurer pays, about</dt><dd>{naira(option.insurerPays)}</dd></div><div><dt>Total</dt><dd>{naira(option.total)}</dd></div></dl>
      {option.patientPaysIfAgreed !== null && <p>If the insurer agrees before treatment, the patient pays <strong>{naira(option.patientPaysIfAgreed)}</strong>.</p>}
      <Table label={optionName(option.number)}>
        <thead><tr><th scope="col">Service</th><th scope="col">Patient</th><th scope="col">Insurer</th><th scope="col">Price</th></tr></thead>
        <tbody>{option.lines.map((l, i) => (
          <tr key={i}><td>{l.quantity > 1 && `${l.quantity} × `}{l.description}{eyeNote(l.eye) && `, ${eyeNote(l.eye)}`}{lineNote(l) && <p className="small-note">{lineNote(l)}</p>}</td>
            <td className="amount">{naira(l.patientPays)}</td><td className="amount">{naira(l.insurerPays)}</td><td className="amount">{naira(l.amount)}</td></tr>))}</tbody>
      </Table>
      {children}
    </section>
  );
}
