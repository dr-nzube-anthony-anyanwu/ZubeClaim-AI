import { connection } from "next/server";
import { PageFrame } from "../../../components/page-frame";
import { ClaimDetail } from "./claim-detail";

export default async function ClaimPage({ params }: { params: Promise<{ id: string }> }) {
  await connection();
  return <PageFrame title="Claim"><ClaimDetail id={(await params).id} /></PageFrame>;
}
