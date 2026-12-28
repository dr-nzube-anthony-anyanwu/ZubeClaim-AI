import Link from "next/link";
import { connection } from "next/server";

export default async function NotFound() {
  await connection(); // the security nonce needs a page made for this request
  return (
    <main className="shell">
      <section className="hero">
        <h1>Page not found.</h1>
        <p className="intro"><Link href="/">Return to the home page</Link></p>
      </section>
    </main>
  );
}
