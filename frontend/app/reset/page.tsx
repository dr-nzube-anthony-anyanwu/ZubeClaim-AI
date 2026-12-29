import type { Metadata } from "next";
import { connection } from "next/server";
import { AuthFrame } from "../../components/page-frame";
import { ResetForm } from "./reset-form";

export const metadata: Metadata = { title: "Choose a new password" };

export default async function ResetPage() {
  await connection();
  return <AuthFrame title="Choose a new password"><ResetForm /></AuthFrame>;
}
