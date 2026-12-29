import type { Metadata } from "next";
import { connection } from "next/server";
import { PageIntro, SiteFrame } from "../../components/site/site-frame";

export const metadata: Metadata = { title: "Security" };

export default async function SecurityPage() {
  await connection();
  return (
    <SiteFrame>
      <PageIntro eyebrow="Security" title="How we protect information">These protections exist in the software today and are tested automatically. They are not a certificate.</PageIntro>
      <div className="wide prose">
        <h2>Signing in</h2>
        <ul><li>Accounts exist only by invitation. A link works once, for 3 days. A request for access gives no rights until a person has checked the organization.</li><li>Two-step sign-in is required for members and for every staff role except ordinary clinic staff.</li><li>Signing out, suspending an organization or changing a role takes effect at the next request.</li></ul>
        <h2>Who sees what</h2>
        <ul><li>Every page is closed unless it is opened on purpose.</li><li>The application and the database each check organization and role.</li><li>The platform operator sees organizations and totals, never claims, members or documents.</li></ul>
        <h2>Documents</h2>
        <ul><li>Files are recognized by their content, not by their name.</li><li>A file stays locked until a virus scan is clean.</li><li>Documents are stored encrypted and open only as a download.</li></ul>
        <h2>Decisions and money</h2>
        <ul><li>Large amounts need two reviewers, and every payment needs two officers.</li><li>Decisions and ledger entries can be added, never edited.</li><li>No real money moves. Payments are simulated.</li></ul>
        <h2>AI</h2>
        <ul><li>The document reader has no internet and no access to our database.</li><li>Language models are off by default. If switched on, they never receive names, member numbers or document texts.</li><li>No AI can approve, refuse or pay.</li></ul>
        <h2>What we do not claim</h2>
        <p>We hold no security certificate and have had no independent audit. This is a demonstration for one computer. A list of known risks is kept with the source code.</p>
      </div>
    </SiteFrame>
  );
}
