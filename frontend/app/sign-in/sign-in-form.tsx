"use client";

import { useRouter } from "next/navigation";
import { useState } from "react";
import { Field, Form } from "../../components/form";
import { ApiError, get, send, type Me } from "../../lib/api-client";
import { homeFor } from "../../lib/navigation";

export function SignInForm() {
  const router = useRouter();
  const [needsCode, setNeedsCode] = useState(false);
  const [useRecovery, setUseRecovery] = useState(false);

  return (
    <Form button="Sign in" onSend={async (values) => {
      try {
        const { next } = await send<{ next: string }>("POST", "/auth/sign-in", {
          email: values.email,
          password: values.password,
          code: useRecovery ? null : values.code || null,
          recoveryCode: useRecovery ? values.code || null : null,
        });
        if (next === "code") setNeedsCode(true);
        else router.push(homeFor(await get<Me>("/me")));
      } catch (error) {
        if (error instanceof ApiError && error.status === 401) {
          throw new Error("Those details are not right, or the account is locked for 15 minutes.");
        }
        throw error;
      }
    }}>
      <Field label="Email" name="email" type="email" autoComplete="username" />
      <Field label="Password" name="password" type="password" autoComplete="current-password" />
      {needsCode && (
        <>
          <Field key={String(useRecovery)} label={useRecovery ? "Recovery code" : "Code from your authenticator app"}
            name="code" autoComplete="one-time-code" inputMode={useRecovery ? "text" : "numeric"} autoFocus />
          <button type="button" className="link" onClick={() => setUseRecovery(!useRecovery)}>
            {useRecovery ? "Use my authenticator app" : "Use a recovery code"}
          </button>
        </>
      )}
    </Form>
  );
}
