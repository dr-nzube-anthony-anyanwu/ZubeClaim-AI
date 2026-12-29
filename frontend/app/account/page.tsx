import type { Metadata } from "next";
import { connection } from "next/server";
import { AppFrame } from "../../components/app-frame";
import { Account } from "./account";

export const metadata: Metadata = { title: "Account" };

export default async function AccountPage() {
  await connection();
  return <AppFrame title="Account"><Account /></AppFrame>;
}
