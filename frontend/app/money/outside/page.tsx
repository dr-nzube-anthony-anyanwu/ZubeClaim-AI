import type { Metadata } from "next";
import { connection } from "next/server";
import { AppFrame } from "../../../components/app-frame";
import { OutsideMoneyLists } from "./outside-money";

export const metadata: Metadata = { title: "Bills to outside insurers" };

export default async function OutsideMoneyPage() {
  await connection();
  return <AppFrame title="Bills to outside insurers"><OutsideMoneyLists /></AppFrame>;
}
