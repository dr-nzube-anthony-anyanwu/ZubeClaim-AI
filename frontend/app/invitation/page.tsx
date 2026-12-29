import type { Metadata } from "next";
import { connection } from "next/server";
import { AuthFrame } from "../../components/page-frame";
import { InvitationForm } from "./invitation-form";

export const metadata: Metadata = { title: "Accept your invitation" };

export default async function InvitationPage() {
  await connection();
  return <AuthFrame title="Accept your invitation"><InvitationForm /></AuthFrame>;
}
