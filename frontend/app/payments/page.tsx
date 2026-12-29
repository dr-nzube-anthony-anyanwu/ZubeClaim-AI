import { connection } from "next/server";
import { PageFrame } from "../../components/page-frame";
import { Payments } from "./payments";

export default async function PaymentsPage() {
  await connection();
  return <PageFrame title="Payments (simulated)"><Payments /></PageFrame>;
}
