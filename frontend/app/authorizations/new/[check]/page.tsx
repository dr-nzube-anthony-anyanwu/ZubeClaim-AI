import type { Metadata } from "next";
import { connection } from "next/server";
import { AppFrame } from "../../../../components/app-frame";
import { RequestForm } from "./request-form";

export const metadata: Metadata = { title: "Ask for authorization" };

export default async function NewAuthorizationPage({ params }: { params: Promise<{ check: string }> }) {
  await connection();
  return <AppFrame title="Ask for authorization"><RequestForm check={(await params).check} /></AppFrame>;
}
