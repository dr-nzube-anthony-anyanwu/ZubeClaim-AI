import type { Metadata } from "next";
import { connection } from "next/server";
import { AppFrame } from "../../components/app-frame";
import { Payments } from "./payments";

export const metadata: Metadata = { title: "Payments" };

export default async function PaymentsPage() {
  await connection();
  return <AppFrame title="Payments (simulated)"><Payments /></AppFrame>;
}
