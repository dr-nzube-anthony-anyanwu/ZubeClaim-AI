import Link from "next/link";
import { connection } from "next/server";
import { getApiStatus } from "../lib/api-status";

const areas = [
  ["01", "Claims operations", "A planned structured workflow for healthcare providers and insurer teams."],
  ["02", "Secure collaboration", "A planned foundation for scoped access and accountable decisions."],
  ["03", "Intelligent review", "Planned evidence-assisted review, with decisions remaining with people."],
];

export default async function Home() {
  // Render on each request: the security nonce and the API status must both be fresh.
  await connection();
  const apiStatus = await getApiStatus();

  return (
    <main className="shell">
      <header className="masthead">
        <Link href="/" className="brand" aria-label="ZubeClaim AI home"><span className="mark" aria-hidden="true">Z</span> ZubeClaim <span className="accent">AI</span></Link>
        <Link href="/sign-in" className="status">Sign in</Link>
      </header>
      <section className="hero">
        <p className="eyebrow">HEALTHCARE CLAIMS TECHNOLOGY</p>
        <h1>Smarter claims.<br />Faster decisions.<br /><span>Better healthcare.</span></h1>
        <p className="intro">A secure, human-led platform being built to connect coverage, claims review and healthcare operations.</p>
        <p className="notice">Local development preview. You can sign in with an invitation. Claims processing and AI are not yet available.</p>
        <p className="system" role="status">Local system: <strong>{apiStatus === "ready" ? "API and database are ready" : "API or database is unavailable"}</strong></p>
      </section>
      <section className="features" aria-label="Planned platform capabilities">
        {areas.map(([number, title, description]) => (
          <article className="feature" key={number}>
            <span className="number" aria-hidden="true">{number}</span>
            <h2>{title}</h2><p>{description}</p>
          </article>
        ))}
      </section>
      <footer>ZubeVision Technologies Ltd · ZubeClaim AI</footer>
    </main>
  );
}
