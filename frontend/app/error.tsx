"use client";

export default function ErrorPage({ reset }: { reset: () => void }) {
  return (
    <main className="shell">
      <section className="hero">
        <h1>Something went wrong.</h1>
        <p className="intro">Please try again.</p>
        <button type="button" onClick={reset}>Try again</button>
      </section>
    </main>
  );
}
