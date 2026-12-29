import type { Metadata } from "next";
import { connection } from "next/server";
import { AppFrame } from "../../components/app-frame";
import { PlatformDesk } from "./platform-desk";

export const metadata: Metadata = { title: "Platform" };

export default async function PlatformPage() {
  await connection();
  return <AppFrame title="Platform"><PlatformDesk /></AppFrame>;
}
