import type { Metadata } from "next";
import { connection } from "next/server";
import { AppFrame } from "../../components/app-frame";
import { WorkList } from "./work-list";

export const metadata: Metadata = { title: "All work" };

export default async function WorkPage() {
  await connection();
  return <AppFrame title="All work"><WorkList /></AppFrame>;
}
