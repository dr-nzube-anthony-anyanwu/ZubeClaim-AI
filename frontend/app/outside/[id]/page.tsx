import type { Metadata } from "next";
import { connection } from "next/server";
import { AppFrame } from "../../../components/app-frame";
import { OutsideDetail } from "./outside-detail";

export const metadata: Metadata = { title: "Answer of an outside insurer" };

export default async function OutsideRecordPage({ params }: { params: Promise<{ id: string }> }) {
  await connection();
  return <AppFrame title="Answer of an outside insurer"><OutsideDetail id={(await params).id} /></AppFrame>;
}
