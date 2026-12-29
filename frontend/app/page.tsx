import Link from "next/link";
import { connection } from "next/server";
import { getApiStatus } from "../lib/api-status";

const people = [
  ["Clinics", "Check a patient's cover, send a claim with its documents, answer questions and follow the payment."],
  ["Insurers", "Review claims against the plan, ask for more information, decide with a reason and pay with two officers."],
  ["Members", "See your own cover, follow your claims and ask for a second look when you disagree."],
];
const steps = [
  ["Check", "The clinic confirms cover before treatment. When something is missing, the answer is \"unknown\", never a guess."],
  ["Send", "Services and documents go to the insurer. Every file is scanned for viruses first."],
  ["Review", "A person decides and gives a reason. Large amounts need a second person."],
  ["Appeal", "The clinic or the member can ask for a second look by someone new."],
  ["Pay", "One officer prepares, another authorizes. In this version all money is simulated."],
];

export default async function Home() {
  // Render on each request: the security nonce and the API status must both be fresh.
  await connection();
  const apiStatus = await getApiStatus();

  return (
    <div className="shell">
      <a className="skip" href="#content">Skip to the content</a>
      <header className="masthead">
        <Link href="/" className="brand"><span className="mark" aria-hidden="true">Z</span> ZubeClaim <span className="accent">AI</span></Link>
        <Link href="/sign-in" className="button">Sign in</Link>
      </header>
      <main id="content" tabIndex={-1}>
        <section className="hero">
          <p className="eyebrow">HEALTHCARE CLAIMS TECHNOLOGY</p>
          <h1>Smarter claims.<br />Faster decisions.<br /><span>Better healthcare.</span></h1>
          <p className="intro">Clinics, insurers and members follow the same claim, each seeing only what belongs to them. People make every decision.</p>
          <p className="notice">Demonstration with fictional people and simulated money. Accounts are by invitation. The computer reads documents and gives reviewers hints and summaries, but it never decides.</p>
          <p className="system" role="status">System: <strong>{apiStatus === "ready" ? "API and database are ready" : "API or database is unavailable"}</strong></p>
        </section>
        <section className="block" aria-labelledby="why"><h2 id="why">Why claims get stuck</h2>
          <p className="intro">Cover is unclear, papers go missing, and nobody knows who has the claim. Here, each claim is always in one clear step, with one responsible person and a full history.</p></section>
        <section className="block" aria-labelledby="who"><h2 id="who">Who it is for</h2>
          <div className="features">{people.map(([title, text]) => <article className="feature" key={title}><h3>{title}</h3><p>{text}</p></article>)}</div></section>
        <section className="block" aria-labelledby="how"><h2 id="how">How a claim travels</h2>
          <ol className="journey">{steps.map(([title, text]) => <li key={title}><h3>{title}</h3><p>{text}</p></li>)}</ol></section>
      </main>
      <footer>ZubeVision Technologies Ltd · ZubeClaim AI</footer>
    </div>
  );
}
