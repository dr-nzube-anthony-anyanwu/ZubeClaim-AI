import type { Metadata } from "next";
import { connection } from "next/server";
import { AppFrame } from "../../components/app-frame";
import { OutsideList } from "./outside-list";

export const metadata: Metadata = { title: "Outside insurers" };

export default async function OutsidePage() {
  await connection();
  return <AppFrame title="Outside insurers"><OutsideList /></AppFrame>;
}
