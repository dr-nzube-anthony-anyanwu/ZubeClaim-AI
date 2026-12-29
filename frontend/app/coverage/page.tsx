import type { Metadata } from "next";
import { connection } from "next/server";
import { AppFrame } from "../../components/app-frame";
import { Coverage } from "./coverage";

export const metadata: Metadata = { title: "Coverage" };

export default async function CoveragePage() {
  await connection();
  return <AppFrame title="Coverage"><Coverage /></AppFrame>;
}
