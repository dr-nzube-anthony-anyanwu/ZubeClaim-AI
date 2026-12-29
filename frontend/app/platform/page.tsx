import { connection } from "next/server";
import { AppFrame } from "../../components/app-frame";
import { PlatformDesk } from "./platform-desk";

export default async function PlatformPage() {
  await connection();
  return <AppFrame title="Platform"><PlatformDesk /></AppFrame>;
}
