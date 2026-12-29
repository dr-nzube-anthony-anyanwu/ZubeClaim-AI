import type { Metadata } from "next";
import Link from "next/link";
import { connection } from "next/server";
import { AuthFrame } from "../../components/page-frame";
import { Icon, type IconName } from "../../components/icons";

export const metadata: Metadata = { title: "Create account" };

const choices: [IconName, string, string, string][] = [
  ["eye", "Eye clinic or hospital", "The platform operator checks your organization and sends your administrator an invitation.", "Your administrator then invites your clinicians and claims staff. Each person gets one role."],
  ["coverage", "HMO or insurer", "The platform operator checks your organization and your authority to act for it, then sends an invitation.", "Your administrator then invites reviewers, settlement officers and auditors. Nobody can choose a role for themselves."],
  ["people", "Insured member", "Your insurer sends you a personal invitation, tied to your insurance record and your email.", "A member number and birth date alone never open an account. This protects your health information."],
];

export default async function CreateAccountPage() {
  await connection();
  return (
    <AuthFrame title="Create account" wide>
      <p className="lead-text">Accounts are by invitation, so that nobody can pretend to be a clinic, an insurer or a patient. Choose what describes you.</p>
      <div className="choices">{choices.map(([icon, title, first, then]) => (
        <details key={title} name="who"><summary><Icon name={icon} /><span>{title}</span><Icon name="chevron" /></summary>
          <ol><li>{first}</li><li>{then}</li><li>Open the link in the invitation, choose a password and set up two-step sign-in if your role needs it.</li></ol></details>))}</div>
      <div className="have-invitation"><Icon name="mail" /><div><h2>I have an invitation</h2>
        <p>Open the complete link you received. It works once and for 3 days, and only for the email it was sent to.</p></div></div>
      <p className="small-note">You cannot request an account on this page yet. A request form for clinics and insurers is planned. In this demonstration no emails are sent: invitations are files on the computer that runs it.</p>
      <p>Already have an account? <Link href="/sign-in">Sign in</Link></p>
    </AuthFrame>
  );
}
