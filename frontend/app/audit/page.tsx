import { connection } from "next/server";
import { AppFrame } from "../../components/app-frame";
import { Activity } from "./activity";

export default async function AuditPage() {
  await connection();
  return <AppFrame title="Activity"><Activity /></AppFrame>;
}
