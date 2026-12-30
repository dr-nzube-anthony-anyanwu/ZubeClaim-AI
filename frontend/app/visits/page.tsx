import type { Metadata } from "next";
import { connection } from "next/server";
import { AppFrame } from "../../components/app-frame";
import { VisitList } from "./visit-list";

export const metadata: Metadata = { title: "Visits" };

export default async function VisitsPage() {
  await connection();
  return <AppFrame title="Visits"><VisitList /></AppFrame>;
}
