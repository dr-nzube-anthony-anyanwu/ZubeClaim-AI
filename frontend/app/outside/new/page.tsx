import type { Metadata } from "next";
import { connection } from "next/server";
import { AppFrame } from "../../../components/app-frame";
import { NewRecord } from "./new-record";

export const metadata: Metadata = { title: "Write down an answer" };

export default async function NewOutsidePage() {
  await connection();
  return <AppFrame title="Write down an answer"><NewRecord /></AppFrame>;
}
