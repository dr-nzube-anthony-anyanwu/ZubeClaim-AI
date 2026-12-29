import Link from "next/link";
import { footer } from "../../lib/site-links";
import { Brand } from "../brand";

export function SiteFooter() {
  return (
    <footer className="site-footer">
      <div className="wide">
        <div className="footer-top">
          <div className="footer-brand"><Brand /><p>Clearer coverage. Smarter claims. Better vision.</p></div>
          {footer.map((group) => (
            <nav key={group.title} aria-label={group.title}><h2>{group.title}</h2>
              <ul>{group.links.map((l) => <li key={l.href}><Link href={l.href}>{l.label}</Link></li>)}</ul></nav>))}
        </div>
        <p className="footer-note">This is a demonstration that runs on one computer. People, clinics, insurers and claims are fictional, and payments are simulated.</p>
        <p className="footer-note">© 2026 ZubeVision Technologies Ltd. ZubeClaim AI™</p>
      </div>
    </footer>
  );
}
