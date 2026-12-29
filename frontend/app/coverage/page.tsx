import { connection } from "next/server";
import { AppFrame } from "../../components/app-frame";
import { Coverage } from "./coverage";

export default async function CoveragePage() {
  await connection();
  return <AppFrame title="Coverage"><Coverage /></AppFrame>;
}
