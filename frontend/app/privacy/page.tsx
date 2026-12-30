import type { Metadata } from "next";
import { connection } from "next/server";
import { PageIntro, SiteFrame } from "../../components/site/site-frame";

export const metadata: Metadata = { title: "Privacy" };

export default async function PrivacyPage() {
  await connection();
  return (
    <SiteFrame>
      <PageIntro eyebrow="Privacy" title="Privacy in this demonstration">A plain description of what this demonstration does. It is not a legal privacy policy for a public service.</PageIntro>
      <div className="wide prose">
        <h2>Please do not enter real details</h2>
        <p>All people, clinics, insurers and claims here are fictional. Never enter the details of a real patient.</p>
        <h2>What is stored</h2>
        <ul><li>The name, email and password you choose for a fictional account. The password is stored only in a protected form that cannot be read back.</li><li>Fictional insurance, claim and payment records, and requests before treatment. The clinic&apos;s short reason in such a request is shown only to that clinic and to the insurer&apos;s reviewers, administrators and auditors.</li><li>A record of who did what and when, without medical details.</li><li>Requests for access: organization, city, name, job title and work email. Only the platform operator can read them. The personal details are deleted 30 days after the answer, or after 30 days without one.</li></ul>
        <h2>What a clinic can see before care</h2>
        <p>With your member number and birth date, and only with a contract with your insurer, a clinic can see your eye care benefits and what is left of them. It does not see when or where you used them. Every question is recorded, and you can see which clinics asked.</p>
        <h2>What is not done</h2>
        <ul><li>No advertising, tracking or analytics.</li><li>No content from other websites is loaded.</li><li>No data is sold or shared.</li></ul>
        <h2>Cookies</h2>
        <p>Two necessary cookies keep you signed in and protect your changes. There are no others.</p>
        <h2>Before real use</h2>
        <p>Real patients could use this only after legal, privacy and security reviews, including Nigerian data protection law.</p>
      </div>
    </SiteFrame>
  );
}
