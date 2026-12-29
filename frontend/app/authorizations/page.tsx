import type { Metadata } from "next";
import { connection } from "next/server";
import { AppFrame } from "../../components/app-frame";
import { AuthorizationList } from "./authorization-list";

export const metadata: Metadata = { title: "Authorizations" };

export default async function AuthorizationsPage() {
  await connection();
  return <AppFrame title="Authorizations"><AuthorizationList /></AppFrame>;
}
