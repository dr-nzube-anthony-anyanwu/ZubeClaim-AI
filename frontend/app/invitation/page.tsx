import { connection } from "next/server";
import { PageFrame } from "../../components/page-frame";
import { InvitationForm } from "./invitation-form";

export default async function InvitationPage() {
  await connection();
  return <PageFrame title="Accept your invitation"><InvitationForm /></PageFrame>;
}
