"use client";

import Link from "next/link";
import { usePathname } from "next/navigation";
import { createContext, useCallback, useContext, useEffect, useState, type ReactNode } from "react";
import { ApiError, get, type Me, type Role } from "../lib/api-client";
import { mustFinishSetup, pagesFor } from "../lib/navigation";

type Answer = Me | "signed-out" | "failed" | null;
const Person = createContext<{ me: Answer; reload: () => void }>({ me: null, reload: () => {} });

/** The frame of every signed-in page: who is here, and the menu for their role. */
export function AppFrame({ title, children }: { title: string; children: ReactNode }) {
  const path = usePathname();
  const [me, setMe] = useState<Answer>(null);
  const reload = useCallback(() => {
    get<Me>("/me").then(setMe, (error: unknown) => setMe(error instanceof ApiError && error.status === 401 ? "signed-out" : "failed"));
  }, []);
  useEffect(reload, [reload]);
  const pages = me && typeof me === "object" ? pagesFor(me) : [];

  return (
    <div className="shell">
      <a className="skip" href="#content">Skip to the content</a>
      <header className="masthead">
        <Link href="/" className="brand"><span className="mark" aria-hidden="true">Z</span> ZubeClaim <span className="accent">AI</span></Link>
        <span className="status">Fictional data only</span>
      </header>
      {pages.length > 0 && (
        <nav className="menu" aria-label="Main"><ul>{pages.map((page) => (
          <li key={page.href}><Link href={page.href} aria-current={path === page.href || path.startsWith(`${page.href}/`) ? "page" : undefined}>{page.label}</Link></li>))}</ul></nav>
      )}
      <main id="content" className="panel-page" tabIndex={-1}>
        <h1 className="page-title">{title}</h1>
        <Person.Provider value={{ me, reload }}>{children}</Person.Provider>
      </main>
    </div>
  );
}

/** Shows its content only to these people. The API makes the real decision; this only avoids showing an empty page. */
export function Only({ roles = [], member = false, anyone = false, children }:
  { roles?: Role[]; member?: boolean; anyone?: boolean; children: (me: Me, reload: () => void) => ReactNode }) {
  const { me, reload } = useContext(Person);
  if (me === null) return <p role="status">Loading</p>;
  if (me === "signed-out") return <p>You are signed out. <Link href="/sign-in">Sign in</Link></p>;
  if (me === "failed") return <p role="alert">The service is not available right now. Please try again.</p>;
  if (anyone) return children(me, reload);
  if (mustFinishSetup(me)) return <p>First finish setting up <Link href="/account">your account</Link>.</p>;
  if (member ? me.isMember && me.usedTwoSteps : me.organization && !me.mustSetUpTwoSteps && roles.includes(me.organization.role)) return children(me, reload);
  return <p>This page is not for your role. Choose another page from the menu.</p>;
}
