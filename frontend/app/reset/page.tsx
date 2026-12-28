import { connection } from "next/server";
import { PageFrame } from "../../components/page-frame";
import { ResetForm } from "./reset-form";

export default async function ResetPage() {
  await connection();
  return <PageFrame title="Choose a new password"><ResetForm /></PageFrame>;
}
