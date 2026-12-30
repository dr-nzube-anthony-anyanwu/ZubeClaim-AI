import type { Metadata } from "next";
import { connection } from "next/server";
import { AppFrame } from "../../../components/app-frame";
import { VisitDetail } from "./visit-detail";

export const metadata: Metadata = { title: "Visit" };

export default async function VisitPage({ params }: { params: Promise<{ id: string }> }) {
  await connection();
  return <AppFrame title="Visit"><VisitDetail id={(await params).id} /></AppFrame>;
}
