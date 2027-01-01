import type { Metadata } from "next";
import { connection } from "next/server";
import { AppFrame } from "../../../components/app-frame";
import { MoneyClaims } from "./money-claims";

export const metadata: Metadata = { title: "Money by claim" };

export default async function MoneyClaimsPage() {
  await connection();
  return <AppFrame title="Money by claim"><MoneyClaims /></AppFrame>;
}
