"use client";

import Link from "next/link";
import { useEffect, useState } from "react";
import { get, type Me } from "../../lib/api-client";
import { CheckCoverage } from "./check-coverage";
import { InsurerCoverage } from "./insurer-coverage";

export function Coverage() {
  const [me, setMe] = useState<Me | "failed" | null>(null);
  useEffect(() => { get<Me>("/me").then(setMe, () => setMe("failed")); }, []);

  if (me === null) return <p role="status">Loading</p>;
  if (me === "failed") return <p>Please <Link href="/sign-in">sign in</Link>.</p>;
  if (!me.organization || me.mustSetUpTwoSteps) return <p>First finish setting up <Link href="/account">your account</Link>.</p>;
  return (
    <>
      <p><Link href="/account">Back to my organization</Link></p>
      {me.organization.type === "Provider" && <CheckCoverage />}
      {me.organization.type === "Insurer" && <InsurerCoverage canChange={me.organization.role === "InsurerAdmin"} />}
      {me.organization.type === "Platform" && <p>Coverage belongs to insurers and providers.</p>}
    </>
  );
}
