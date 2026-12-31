import type { Metadata } from "next";
import { connection } from "next/server";
import { AppFrame } from "../../../components/app-frame";
import { ClaimView } from "./claim-view";

export const metadata: Metadata = { title: "Claim" };

export default async function ClaimPage({ params }: { params: Promise<{ id: string }> }) {
  await connection();
  return <AppFrame title="Claim"><ClaimView id={(await params).id} /></AppFrame>;
}
