import { connection } from "next/server";
import { PageFrame } from "../../components/page-frame";
import { SignInForm } from "./sign-in-form";

export default async function SignInPage() {
  await connection();
  return <PageFrame title="Sign in"><SignInForm /></PageFrame>;
}
