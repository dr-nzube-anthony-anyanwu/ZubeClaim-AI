import { connection } from "next/server";
import { PageFrame } from "../../components/page-frame";
import { Coverage } from "./coverage";

export default async function CoveragePage() {
  await connection();
  return <PageFrame title="Coverage"><Coverage /></PageFrame>;
}
