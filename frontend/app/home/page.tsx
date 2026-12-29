import { connection } from "next/server";
import { AppFrame } from "../../components/app-frame";
import { Dashboard } from "./dashboard";

export default async function HomePage() {
  await connection();
  return <AppFrame title="Home"><Dashboard /></AppFrame>;
}
