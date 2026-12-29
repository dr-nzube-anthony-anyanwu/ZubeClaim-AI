import { connection } from "next/server";
import { AppFrame } from "../../components/app-frame";
import { ClaimList } from "./claim-list";

export default async function ClaimsPage() {
  await connection();
  return <AppFrame title="Claims"><ClaimList /></AppFrame>;
}
