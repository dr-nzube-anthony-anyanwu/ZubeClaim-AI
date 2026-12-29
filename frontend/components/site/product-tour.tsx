import { Icon, type IconName } from "../icons";
import { Pill } from "../pill";
import { Tabs } from "../tabs";

/** Small drawings of the real screens, made of ordinary text. Every amount and name in them is an example. */
function Sample({ title, icon, children }: { title: string; icon: IconName; children: React.ReactNode }) {
  return <div className="sample"><div className="sample-top"><Icon name={icon} /><strong>{title}</strong><span>Example</span></div>{children}</div>;
}
function Panel({ title, points, children }: { title: string; points: string[]; children: React.ReactNode }) {
  return (
    <div className="tour">
      <div><h3>{title}</h3><ul className="ticks">{points.map((p) => <li key={p}><Icon name="check" />{p}</li>)}</ul></div>
      {children}
    </div>
  );
}

export function ProductTour() {
  return (
    <Tabs label="Product tour" className="tour-tabs" tabs={[
      { label: "Eye care benefits", content: (
        <Panel title="A clear answer before care begins" points={["Checks the patient, the plan, the clinic's contract and the date", "Shows what the patient pays", "Says “cannot confirm” when something is missing, and never guesses"]}>
          <Sample title="Coverage check" icon="coverage">
            <dl className="rows"><div><dt>Eye consultation</dt><dd><Pill tone="good">Covered</Pill></dd></div><div><dt>Patient pays</dt><dd>NGN 1,500.00</dd></div>
              <div><dt>Cosmetic lenses</dt><dd><Pill tone="danger">Not covered</Pill></dd></div><div><dt>Service not in the plan</dt><dd><Pill tone="warning">Cannot confirm</Pill></dd></div></dl>
          </Sample>
        </Panel>) },
      { label: "Prior authorization", content: (
        <Panel title="Approval without the phone call" points={["The clinic sends the request with its services and prices", "A person at the insurer approves, reduces, refuses or asks", "An approval carries a code, an amount and an expiry date, and sets the benefit aside"]}>
          <Sample title="Authorization request" icon="approval">
            <dl className="rows"><div><dt>Progressive lens</dt><dd>2 pieces</dd></div><div><dt>Answer</dt><dd><Pill tone="good">Approved</Pill></dd></div><div><dt>Code</dt><dd>DEMO-AUTH-EXAMPLE</dd></div></dl>
            <p className="sample-note">Not a payment. The claim is still decided by a person.</p>
          </Sample>
        </Panel>) },
      { label: "Claims and documents", content: (
        <Panel title="One claim, one place, full history" points={["Every file is checked for viruses and stored encrypted", "Questions and answers stay with the claim", "A submitted version can never be changed quietly"]}>
          <Sample title="Claim" icon="claims">
            <ol className="mini-steps"><li className="done">Submitted</li><li className="done">The insurer has a question</li><li className="done">Answered</li><li className="now">Being reviewed</li></ol>
          </Sample>
        </Panel>) },
      { label: "AI-assisted review", content: (
        <Panel title="Hints for people, never decisions" points={["Reads printed bills in a sealed space without internet", "Points at things worth a closer look, with the reason", "Hints can be wrong, so a person always decides"]}>
          <Sample title="Worth a closer look" icon="spark">
            <p className="sample-note"><strong>Document and claim differ.</strong> The document says NGN 9,000.00 and the claim says NGN 15,000.00.</p>
            <p className="sample-note">You are free to approve or refuse.</p>
          </Sample>
        </Panel>) },
      { label: "Settlements and tracking", content: (
        <Panel title="Two people for every payment" points={["One officer prepares, another authorizes", "Every payment is written into a ledger that must balance", "In this version all money is simulated"]}>
          <Sample title="Payment (simulated)" icon="payments">
            <dl className="rows"><div><dt>Insurer pays</dt><dd>NGN 13,500.00</dd></div><div><dt>Prepared by</dt><dd>First officer</dd></div><div><dt>Authorized by</dt><dd>Second officer</dd></div><div><dt>Status</dt><dd><Pill tone="good">Paid</Pill></dd></div></dl>
          </Sample>
        </Panel>) },
    ]} />
  );
}
