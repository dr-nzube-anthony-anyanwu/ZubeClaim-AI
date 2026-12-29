import type { Metadata } from "next";
import Link from "next/link";
import { connection } from "next/server";
import { AuthFrame } from "../../components/page-frame";
import { getApiStatus } from "../../lib/api-status";
import { SignInForm } from "./sign-in-form";

export const metadata: Metadata = { title: "Sign in" };

export default async function SignInPage() {
  await connection();
  const ready = await getApiStatus() === "ready";
  return (
    <AuthFrame title="Sign in">
      <p className={ready ? "service" : "service down"} role="status">{ready ? "Service available" : "Service not available. Please try again later."}</p>
      <SignInForm />
      <details className="help"><summary>I cannot sign in</summary>
        <ul>
          <li>Lost your phone? Choose “Use a recovery code” after your password.</li>
          <li>Staff: ask your organization&apos;s administrator to reset your sign-in.</li>
          <li>Members: contact your insurer. For your safety, access cannot be restored on this page.</li>
          <li>After 5 wrong tries, an account is locked for 15 minutes.</li>
        </ul></details>
      <p>New here? <Link href="/create-account">Create account</Link></p>
    </AuthFrame>
  );
}
