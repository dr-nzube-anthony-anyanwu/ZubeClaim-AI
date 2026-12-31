"use client";

import { useRouter } from "next/navigation";
import { Only } from "../../components/app-frame";
import { Field, Form } from "../../components/form";
import { Pill } from "../../components/pill";
import { send, type Me } from "../../lib/api-client";
import { dutiesOf } from "../../lib/duty-text";
import { mustFinishSetup } from "../../lib/navigation";
import { roleText } from "../../lib/portal-text";
import { Guardians } from "./guardians";
import { AnswerTime, AuthorizationDays, MemberAccounts, OwnDuties, SecondApproval, StaffPanel } from "./panels";
import { TwoSteps } from "./two-steps";

export function Account() {
  return <Only anyone>{(me, reload) => <Details me={me} load={reload} />}</Only>;
}

function Details({ me, load }: { me: Me; load: () => void }) {
  const router = useRouter();
  const required = mustFinishSetup(me);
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
        <p>{current ? `${current.organizationName}, ${roleText[current.role]}${me.organization?.type === "Provider" ? `. Duties: ${dutiesOf(me.organization.duties)}` : ""}` : me.isMember ? "Insured member" : "You do not belong to an organization."}</p>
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
        <p>Two-step sign-in: <Pill tone={me.twoStepsEnabled ? "good" : "warning"}>{me.twoStepsEnabled ? "On" : "Off"}</Pill></p>
        <button type="button" onClick={() => signOut("/auth/sign-out")}>Sign out</button>{" "}
        <button type="button" className="quiet" onClick={() => signOut("/auth/sign-out-everywhere")}>Sign out on all devices</button>
      </div>
      {!me.twoStepsEnabled && <TwoSteps required={required} onDone={load} />}
      {me.organization && !me.mustSetUpTwoSteps && (
        <div key={me.organization.id}>
          {["PlatformOperator", "ProviderAdmin", "InsurerAdmin"].includes(me.organization.role) && <StaffPanel organization={me.organization} myEmail={me.email} />}
          {me.organization.role === "ProviderAdmin" && <OwnDuties duties={me.organization.duties} onChange={load} />}
          {me.organization.role === "InsurerAdmin" && <><MemberAccounts /><Guardians /><SecondApproval /><AuthorizationDays /><AnswerTime /></>}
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
