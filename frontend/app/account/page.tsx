import { connection } from "next/server";
import { PageFrame } from "../../components/page-frame";
import { Account } from "./account";

export default async function AccountPage() {
  await connection();
  return <PageFrame title="My organization"><Account /></PageFrame>;
}
