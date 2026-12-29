"use client";

import Link from "next/link";
import { Brand } from "../components/brand";

export default function ErrorPage({ reset }: { reset: () => void }) {
  return (
    <main className="page-intro"><div className="wide">
      <Brand />
      <h1>Something went wrong.</h1>
      <p className="lead-text">Nothing you saved is lost. Please try again.</p>
      <div className="actions"><button type="button" onClick={reset}>Try again</button><Link href="/" className="button bordered">Home page</Link></div>
    </div></main>
  );
}
