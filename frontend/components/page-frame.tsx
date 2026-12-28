import Link from "next/link";
import type { ReactNode } from "react";

export function PageFrame({ title, children }: { title: string; children: ReactNode }) {
  return (
    <main className="shell">
      <header className="masthead">
        <Link href="/" className="brand"><span className="mark" aria-hidden="true">Z</span> ZubeClaim <span className="accent">AI</span></Link>
        <span className="status">Fictional data only</span>
      </header>
      <section className="panel-page"><h1 className="page-title">{title}</h1>{children}</section>
    </main>
  );
}
