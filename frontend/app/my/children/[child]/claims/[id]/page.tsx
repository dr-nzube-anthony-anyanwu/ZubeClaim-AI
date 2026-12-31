import type { Metadata } from "next";
import { connection } from "next/server";
import { AppFrame } from "../../../../../../components/app-frame";
import { MyClaimDetail } from "../../../../claims/[id]/my-claim";

export const metadata: Metadata = { title: "Your child's claim" };

export default async function ChildClaimPage({ params }: { params: Promise<{ child: string; id: string }> }) {
  await connection();
  const { child, id } = await params;
  return <AppFrame title="Your child's claim"><MyClaimDetail id={id} child={child} /></AppFrame>;
}
