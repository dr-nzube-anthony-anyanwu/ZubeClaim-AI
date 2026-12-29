"use client";

import Link from "next/link";
import { useRouter } from "next/navigation";
import { useCallback, useEffect, useState } from "react";
import { Field, Form } from "../../components/form";
import { ApiError, get, send, type Me } from "../../lib/api-client";
import { InsuredMembers, Organizations, SecondApproval, StaffPanel } from "./panels";
import { TwoSteps } from "./two-steps";

export function Account() {
  const router = useRouter();
  const [me, setMe] = useState<Me | "signed-out" | "failed" | null>(null);

  const load = useCallback(() => {
    get<Me>("/me").then(setMe, (error: unknown) =>
      setMe(error instanceof ApiError && error.status === 401 ? "signed-out" : "failed"));
  }, []);
  useEffect(load, [load]);

  if (me === null) return <p role="status">Loading</p>;
  if (me === "signed-out") return <p>You are signed out. <Link href="/sign-in">Sign in</Link></p>;
  if (me === "failed") return <p role="alert">The service is not available right now. Please try again.</p>;

  const current = me.memberships.find((m) => m.organizationId === me.organization?.id);
  const signOut = async (path: string) => {
    await send("POST", path);
    router.push("/sign-in");
  };

  return (
    <>
      <div className="panel">
        <h2>{me.displayName}</h2>
        <p>{me.email}</p>
        <p>{current ? `${current.organizationName}, ${words(current.role)}` : "You do not belong to an organization."}</p>
        {me.memberships.length > 1 && (
          <label className="field"><span>Working in</span>
            <select value={me.organization?.id ?? ""} onChange={async (event) => {
              await send("POST", "/me/active-organization", { organizationId: event.target.value });
              load();
            }}>
              {me.memberships.map((m) => <option key={m.organizationId} value={m.organizationId}>{m.organizationName}</option>)}
            </select>
          </label>
        )}
        <p>Two-step sign-in: <strong>{me.twoStepsEnabled ? "on" : "off"}</strong></p>
        <button type="button" onClick={() => signOut("/auth/sign-out")}>Sign out</button>{" "}
        <button type="button" className="quiet" onClick={() => signOut("/auth/sign-out-everywhere")}>Sign out on all devices</button>
      </div>
      {me.organization && me.organization.type !== "Platform" && !me.mustSetUpTwoSteps && (
        <p><Link href="/coverage">{me.organization.type === "Insurer" ? "Manage plans, clinics and members" : "Check a patient's coverage"}</Link>{" · "}<Link href="/claims">Claims</Link>
          {["SettlementOfficer", "InsurerAdmin", "Auditor"].includes(me.organization.role) && <>{" · "}<Link href="/payments">Payments</Link></>}</p>
      )}
      {!me.twoStepsEnabled && <TwoSteps required={me.mustSetUpTwoSteps} onDone={load} />}
      {me.organization && !me.mustSetUpTwoSteps && (
        <div key={me.organization.id}>
          {["PlatformOperator", "ProviderAdmin", "InsurerAdmin"].includes(me.organization.role) && <StaffPanel organization={me.organization} />}
          {me.organization.type === "Platform" && <Organizations />}
          {me.organization.type === "Insurer" && <InsuredMembers />}
          {me.organization.role === "InsurerAdmin" && <SecondApproval />}
        </div>
      )}
      <div className="panel">
        <h2>Change your password</h2>
        <Form button="Change password" onSend={async ({ currentPassword, newPassword }) => {
          await send("POST", "/auth/change-password", { currentPassword, newPassword });
          return "Password changed. Your other devices were signed out.";
        }}>
          <Field label="Current password" name="currentPassword" type="password" autoComplete="current-password" />
          <Field label="New password" name="newPassword" type="password" autoComplete="new-password" minLength={14} hint="At least 14 characters." />
        </Form>
      </div>
    </>
  );
}

export function words(role: string) {
  return role.replace(/(?<=[a-z])([A-Z])/g, " $1").toLowerCase();
}
