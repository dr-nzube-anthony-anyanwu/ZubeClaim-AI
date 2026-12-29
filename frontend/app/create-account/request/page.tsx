import type { Metadata } from "next";
import { connection } from "next/server";
import { AuthFrame } from "../../../components/page-frame";
import { RequestForm } from "./request-form";

export const metadata: Metadata = { title: "Request access" };

export default async function RequestAccessPage({ searchParams }: { searchParams: Promise<{ for?: string | string[] }> }) {
  await connection();
  return <AuthFrame title="Request access" wide><RequestForm type={(await searchParams).for === "insurer" ? "Insurer" : "Provider"} /></AuthFrame>;
}
