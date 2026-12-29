import type { Metadata } from "next";
import { connection } from "next/server";
import { PageIntro, SiteFrame } from "../../components/site/site-frame";

export const metadata: Metadata = { title: "Terms" };

export default async function TermsPage() {
  await connection();
  return (
    <SiteFrame>
      <PageIntro eyebrow="Terms" title="Terms of this demonstration">Plain rules for trying ZubeClaim AI. They are not a contract for a public service.</PageIntro>
      <div className="wide prose">
        <h2>What this is</h2>
        <p>A demonstration of eye care insurance and claims software by ZubeVision Technologies Ltd. It is not an insurer, an HMO, a clinic or a payment service.</p>
        <h2>Please</h2>
        <ul><li>Use fictional people and fictional documents only.</li><li>Do not rely on any answer here for treatment, insurance or payment.</li><li>Do not try to reach other people’s records, except in an agreed security test.</li></ul>
        <h2>No promises</h2>
        <p>A coverage answer is not a payment guarantee. Payments are simulated. The demonstration may change or stop at any time.</p>
      </div>
    </SiteFrame>
  );
}
