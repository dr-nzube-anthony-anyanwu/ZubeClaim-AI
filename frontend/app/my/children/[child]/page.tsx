import type { Metadata } from "next";
import { connection } from "next/server";
import { AppFrame } from "../../../../components/app-frame";
import { ChildCover } from "../../my-cover";

export const metadata: Metadata = { title: "Your child's cover" };

export default async function ChildPage({ params }: { params: Promise<{ child: string }> }) {
  await connection();
  return <AppFrame title="Your child's cover"><ChildCover child={(await params).child} /></AppFrame>;
}
