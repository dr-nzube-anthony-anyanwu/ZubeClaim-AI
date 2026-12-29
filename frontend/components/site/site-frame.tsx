import type { ReactNode } from "react";
import { SiteFooter } from "./site-footer";
import { SiteHeader } from "./site-header";

export function SiteFrame({ children }: { children: ReactNode }) {
  return (
    <div className="site">
      <a className="skip" href="#content">Skip to the content</a>
      <SiteHeader />
      <main id="content" tabIndex={-1}>{children}</main>
      <SiteFooter />
    </div>
  );
}

/** The top of a public page below the home page. */
export function PageIntro({ eyebrow, title, children }: { eyebrow: string; title: string; children: ReactNode }) {
  return <header className="page-intro"><div className="wide"><p className="eyebrow">{eyebrow}</p><h1>{title}</h1><p className="lead-text">{children}</p></div></header>;
}
