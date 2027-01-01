import type { Metadata } from "next";
import { connection } from "next/server";
import { AppFrame } from "../../components/app-frame";
import { MoneyOverviewPage } from "./money-overview";

export const metadata: Metadata = { title: "Money" };

export default async function MoneyPage() {
  await connection();
  return <AppFrame title="Money"><MoneyOverviewPage /></AppFrame>;
}
