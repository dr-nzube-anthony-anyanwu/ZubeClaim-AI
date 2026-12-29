import { connection } from "next/server";
import { AppFrame } from "../../components/app-frame";
import { Questions } from "./questions";

export default async function QuestionsPage() {
  await connection();
  return <AppFrame title="Questions about totals"><Questions /></AppFrame>;
}
