import type { Metadata } from "next";
import { connection } from "next/server";
import { AppFrame } from "../../../../components/app-frame";
import { VisitQuotation } from "./visit-quotation";

export const metadata: Metadata = { title: "Cost estimate" };

export default async function QuotationPage({ params }: { params: Promise<{ id: string }> }) {
  await connection();
  return <AppFrame title="Cost estimate"><VisitQuotation id={(await params).id} /></AppFrame>;
}
