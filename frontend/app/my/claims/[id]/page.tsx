import type { Metadata } from "next";
import { connection } from "next/server";
import { AppFrame } from "../../../../components/app-frame";
import { MyClaimDetail } from "./my-claim";

export const metadata: Metadata = { title: "My claim" };

export default async function MyClaimPage({ params }: { params: Promise<{ id: string }> }) {
  await connection();
  return <AppFrame title="My claim"><MyClaimDetail id={(await params).id} /></AppFrame>;
}
