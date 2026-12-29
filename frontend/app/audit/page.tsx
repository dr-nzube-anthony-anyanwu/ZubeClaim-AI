import type { Metadata } from "next";
import { connection } from "next/server";
import { AppFrame } from "../../components/app-frame";
import { Activity } from "./activity";

export const metadata: Metadata = { title: "Activity" };

export default async function AuditPage() {
  await connection();
  return <AppFrame title="Activity"><Activity /></AppFrame>;
}
