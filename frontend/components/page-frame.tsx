import Link from "next/link";
import type { ReactNode } from "react";
import { Brand } from "./brand";

/** Pages before signing in: the story on the left, one task on the right. */
export function AuthFrame({ title, wide = false, children }: { title: string; wide?: boolean; children: ReactNode }) {
  return (
    <div className="auth">
      <a className="skip" href="#content">Skip to the content</a>
      <aside className="auth-story" aria-label="About ZubeClaim AI">
        <Brand />
        <div><p className="auth-line"><span>Clearer coverage.</span> <span>Smarter claims.</span> <span>Better vision.</span></p>
          <p>One secure workflow for eye clinics, HMOs and insured members.</p></div>
        <p className="small-note">Fictional data only. Payments are simulated.</p>
      </aside>
      <main id="content" className={wide ? "auth-main wide-form" : "auth-main"} tabIndex={-1}>
        <h1>{title}</h1>
        {children}
        <p className="auth-links"><Link href="/">Home page</Link><Link href="/security">Security</Link><Link href="/privacy">Privacy</Link></p>
      </main>
    </div>
  );
}
