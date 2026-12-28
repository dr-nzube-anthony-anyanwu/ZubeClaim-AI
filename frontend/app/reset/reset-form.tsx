"use client";

import { useRouter } from "next/navigation";
import { Field, Form } from "../../components/form";
import { ApiError, send } from "../../lib/api-client";

export function ResetForm() {
  const router = useRouter();
  return (
    <Form button="Save and sign in" onSend={async ({ newPassword }) => {
      try {
        await send("POST", "/auth/finish-reset", { token: window.location.hash.slice(1), newPassword });
        router.replace("/sign-in");
      } catch (error) {
        if (error instanceof ApiError && error.status === 404) {
          throw new Error("This link has expired or was already used. Ask your administrator for a new one.");
        }
        throw error;
      }
    }}>
      <Field label="New password" name="newPassword" type="password" autoComplete="new-password" minLength={14}
        hint="At least 14 characters. Several unrelated words work well." />
    </Form>
  );
}
