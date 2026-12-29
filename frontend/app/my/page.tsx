import type { Metadata } from "next";
import { connection } from "next/server";
import { AppFrame } from "../../components/app-frame";
import { MyCover } from "./my-cover";

export const metadata: Metadata = { title: "My cover" };

export default async function MyPage() {
  await connection();
  return <AppFrame title="My cover"><MyCover /></AppFrame>;
}
