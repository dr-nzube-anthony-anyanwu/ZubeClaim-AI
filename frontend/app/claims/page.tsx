import { connection } from "next/server";
import { PageFrame } from "../../components/page-frame";
import { ClaimList } from "./claim-list";

export default async function ClaimsPage() {
  await connection();
  return <PageFrame title="Claims"><ClaimList /></PageFrame>;
}
