import Link from "next/link";
import { connection } from "next/server";
import { Icon, type IconName } from "../components/icons";
import { Pill } from "../components/pill";
import { ProductTour } from "../components/site/product-tour";
import { SiteFrame } from "../components/site/site-frame";

const before = ["A paper form travels between the clinic and the insurance desk", "Staff phone the HMO for a code, and calls go unanswered", "Nobody is sure whether the plan covers frames or lenses", "The patient walks back and forth, and waits"];
const now = ["The clinic checks cover on screen, before treatment", "The answer names the reason and what the patient pays", "The claim, its documents and every question stay together", "Clinic, insurer and member each see where the claim is"];
const benefits: [IconName, string, string][] = [
  ["eye", "Consultation and refraction", "Eye examinations and the test for glasses"], ["lens", "Spectacle lenses", "The lens types and coatings the plan names"],
  ["glasses", "Frames", "Up to the price the plan sets"], ["medicine", "Eye medication", "Medicines the plan lists"],
  ["scan", "Investigations", "Such as OCT, visual fields and fundus photographs"], ["claims", "Procedures", "Eye procedures the insurer defines in the plan"],
];
const journey: [IconName, string, string][] = [
  ["people", "Verify the member", "Member number and birth date must both match."], ["coverage", "Check benefits", "Covered, not covered or cannot confirm, with the reason."],
  ["phone", "Authorize, if required", "Only some plans and services will need this."], ["eye", "Treat", "Care stays between the patient and the clinic."],
  ["claims", "Send the claim", "Services and documents go to the insurer."], ["activity", "Review or appeal", "A person decides. Someone new decides an appeal."],
  ["payments", "Settle", "Two officers. Simulated in this version."],
];
const roles: [string, string, string, string][] = [
  ["Eye clinics", "Know the answer before treatment, send complete claims and see what needs your attention.", "/solutions/clinics", "See the clinic workspace"],
  ["HMOs and insurers", "Publish clear plans, review with the evidence beside you and keep every decision explained.", "/solutions/insurers", "See the insurer workspace"],
  ["Insured members", "See your own cover, follow your claims and ask for a second look.", "/solutions/members", "See the member pages"],
];
const trust: [IconName, string, string][] = [
  ["lock", "Two-step sign-in", "Required for every role except ordinary clinic staff, who can turn it on."], ["people", "Kept apart twice", "The application and the database each check who may see a record."],
  ["scan", "Documents locked first", "Files stay locked until a virus scan is clean, and are stored encrypted."], ["activity", "Nothing disappears", "Decisions, payments and activity are added, never edited."],
];
const questions: [string, string][] = [
  ["Who can get access?", "Clinics, hospitals, HMOs and insurers can request access. A person checks each organization before its administrator is invited. The administrator invites the staff, and an insurer invites its members."],
  ["What is prior authorization?", "Some plans ask the insurer to agree before a treatment. It is not the same as being covered, and it is not a decision on the claim. In ZubeClaim AI it is planned and not available yet."],
  ["Do all plans cover frames and lenses?", "No. Each insurer decides what its plan covers. That is why the clinic checks the patient's own plan for the exact service and date."],
  ["Does AI approve claims?", "No. The computer reads documents and gives reviewers hints and summaries. People make every decision about coverage rules, claims and payments."],
  ["Is it connected to a real HMO?", "No. There is no live connection to any HMO, insurer, bank or government service."],
  ["How is the demonstration data treated?", "All people and claims are fictional. Please never enter real patient details."],
];

export default async function Home() {
  await connection(); // the security nonce must be fresh for each request
  return (
    <SiteFrame>
      <section className="hero"><div className="wide hero-grid">
        <div className="hero-text">
          <p className="eyebrow">Eye care insurance and claims, made for Nigeria first</p>
          <h1>Clearer coverage. Smarter claims. <span>Better vision.</span></h1>
          <p className="lead-text">Connect eye clinics, HMOs and insured members in one secure eye care insurance workflow.</p>
          <div className="actions"><Link href="/create-account" className="button large">Create account</Link><Link href="/#product" className="button bordered large">Explore platform</Link></div>
          <p className="small-note">Demonstration with fictional people and simulated payments.</p>
        </div>
        <div className="hero-picture">
          {/* A plain image on purpose: Next.js's image part adds inline styles, which our security policy refuses. */}
          {/* eslint-disable-next-line @next/next/no-img-element */}
          <img src="/images/eye-exam-1336.webp" srcSet="/images/eye-exam-760.webp 760w, /images/eye-exam-1336.webp 1336w" sizes="(max-width: 900px) 100vw, 50vw"
            width={1336} height={941} fetchPriority="high" alt="An eye care professional examining a patient with a slit lamp." />
          <ul className="floating" aria-label="Examples of what a coverage check answers">
            <li><Icon name="eye" /><span>Eye examination</span><Pill tone="good">Covered</Pill></li>
            <li><Icon name="glasses" /><span>Frames</span><Pill tone="info">Up to a set price</Pill></li>
            <li><Icon name="lens" /><span>Cosmetic lenses</span><Pill tone="danger">Not covered</Pill></li>
            <li><Icon name="phone" /><span>Authorization</span><Pill tone="planned">Planned</Pill></li>
          </ul>
        </div>
      </div></section>
      <p className="band">Built for eye clinics, HMOs and insured members</p>

      <section className="block" aria-labelledby="problem"><div className="wide">
        <div className="narrow"><p className="eyebrow">The problem</p><h2 id="problem">Eye care should not begin with a phone call to an insurer.</h2>
          <p className="lead-text">A patient arrives at an eye clinic with insurance. A paper form goes to the insurance desk. The desk phones the HMO for a code, sometimes with no answer and sometimes with no airtime. The patient returns with the form, and it is still unclear whether the plan pays for the lenses.</p>
          <p>Our founder saw this at work. Not every clinic works this way, but it is why ZubeClaim AI exists.</p></div>
        <div className="compare">
          <div className="compare-card"><h3>Paper and phone</h3><ul>{before.map((t) => <li key={t}><Icon name="cross" />{t}</li>)}</ul></div>
          <div className="compare-card better"><h3>One shared workflow</h3><ul>{now.map((t) => <li key={t}><Icon name="check" />{t}</li>)}</ul>
            <p className="small-note"><Pill tone="planned">Planned</Pill> Asking for the approval code on screen, too.</p></div>
        </div>
      </div></section>

      <section className="block tinted" id="product" aria-labelledby="product-title"><div className="wide">
        <div className="narrow centred"><p className="eyebrow">Product tour</p><h2 id="product-title">Everything about a claim, in one place</h2></div>
        <ProductTour />
      </div></section>

      <section className="block" id="coverage" aria-labelledby="coverage-title"><div className="wide split-text">
        <div><p className="eyebrow">Eye care benefits</p><h2 id="coverage-title">Know what is covered before care begins.</h2>
          <p className="lead-text">The insurer writes its plan once. Each service has a price, the patient&apos;s share and any waiting period. A published plan can never change behind your back.</p>
          <ul className="ticks"><li><Icon name="check" />All benefits of a confirmed patient on one page, with what is left</li><li><Icon name="check" />The right plan version for the date of service</li><li><Icon name="check" />Limits per benefit, such as one frame in 24 months</li><li><Icon name="check" />Yearly limit kept, even when two people decide at once</li><li><Icon name="check" />The clinic&apos;s contract with the insurer checked every time</li></ul>
          <p className="small-note">Patients see which clinics asked about their cover.</p></div>
        <ul className="benefits">{benefits.map(([icon, title, text]) => <li key={title}><Icon name={icon} /><h3>{title}</h3><p>{text}</p></li>)}</ul>
      </div></section>

      <section className="block tinted" id="how-it-works" aria-labelledby="how"><div className="wide">
        <div className="narrow centred"><p className="eyebrow">How it works</p><h2 id="how">From patient arrival to a traceable claim</h2></div>
        <ol className="journey">{journey.map(([icon, title, text]) => <li key={title}><span className="journey-icon"><Icon name={icon} /></span><h3>{title}{icon === "phone" && <> <Pill tone="planned">Planned</Pill></>}</h3><p>{text}</p></li>)}</ol>
      </div></section>

      <section className="block" aria-labelledby="who"><div className="wide">
        <div className="narrow centred"><p className="eyebrow">Solutions</p><h2 id="who">Each person sees what they need, and nothing more</h2></div>
        <div className="role-cards">{roles.map(([title, text, href, link]) => <article key={title}><h3>{title}</h3><p>{text}</p><Link href={href}>{link} <Icon name="arrow" /></Link></article>)}</div>
      </div></section>

      <section className="block dark" id="ai" aria-labelledby="ai-title"><div className="wide split-text">
        <div><p className="eyebrow">AI assistance</p><h2 id="ai-title">The computer points. People decide.</h2>
          <p className="lead-text">AI has no part in eligibility, approvals or payments. It shows a reviewer where to look, and why.</p></div>
        <ul className="ai-list">
          <li><Icon name="scan" /><div><h3>Reads printed bills</h3><p>In a sealed space without internet or access to our records.</p></div></li>
          <li><Icon name="spark" /><div><h3>Suggests a closer look</h3><p>With the reason. Hints can be wrong and are never proof.</p></div></li>
          <li><Icon name="claims" /><div><h3>Summarizes with sources</h3><p>Every sentence names the facts behind it. Language models are off by default.</p></div></li>
          <li><Icon name="questions" /><div><h3>Answers questions about totals</h3><p>From a fixed list. When unsure, it asks back.</p></div></li>
        </ul>
      </div></section>

      <section className="block" aria-labelledby="trust"><div className="wide">
        <div className="narrow centred"><p className="eyebrow">Security</p><h2 id="trust">Health and money information deserves care</h2></div>
        <ul className="trust">{trust.map(([icon, title, text]) => <li key={title}><Icon name={icon} /><h3>{title}</h3><p>{text}</p></li>)}</ul>
        <p className="centred"><Link href="/security" className="text-link">How we protect information <Icon name="arrow" /></Link></p>
      </div></section>

      <section className="block tinted" id="about" aria-labelledby="about-title"><div className="wide narrow-wide">
        <p className="eyebrow">About</p><h2 id="about-title">It began in an eye clinic</h2>
        <p className="lead-text">ZubeClaim AI is made by ZubeVision Technologies Ltd, founded by Dr. Anthony Anyanwu. The idea came from watching insured patients wait for a simple answer: is this covered?</p>
        <p>It is designed for Nigeria first, with naira amounts and the way local clinics, insurance desks and HMOs work together. Today it is a working demonstration, not a service for real patients.</p>
      </div></section>

      <section className="block" id="questions" aria-labelledby="faq"><div className="wide narrow-wide">
        <h2 id="faq">Common questions</h2>
        <div className="faq">{questions.map(([q, a]) => <details key={q}><summary>{q}<Icon name="chevron" /></summary><p>{a}</p></details>)}</div>
      </div></section>

      <section className="closing" aria-labelledby="closing"><div className="wide">
        <h2 id="closing">Make eye care insurance easier to navigate.</h2>
        <div className="actions"><Link href="/create-account" className="button light large">Get access</Link><Link href="/#how-it-works" className="button ghost large">See how it works</Link></div>
      </div></section>
    </SiteFrame>
  );
}
