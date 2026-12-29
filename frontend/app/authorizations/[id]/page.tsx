import type { Metadata } from "next";
import { connection } from "next/server";
import { AppFrame } from "../../../components/app-frame";
import { AuthorizationDetail } from "./authorization-detail";

export const metadata: Metadata = { title: "Authorization" };

export default async function AuthorizationPage({ params }: { params: Promise<{ id: string }> }) {
  await connection();
  return <AppFrame title="Authorization"><AuthorizationDetail id={(await params).id} /></AppFrame>;
}
