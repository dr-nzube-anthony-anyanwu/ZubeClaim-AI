import type { Metadata } from "next";
import { connection } from "next/server";
import { AppFrame } from "../../../components/app-frame";
import { ClaimDetail } from "./claim-detail";

export const metadata: Metadata = { title: "Claim" };

export default async function ClaimPage({ params }: { params: Promise<{ id: string }> }) {
  await connection();
  return <AppFrame title="Claim"><ClaimDetail id={(await params).id} /></AppFrame>;
}
