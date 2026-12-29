"use client";

import Link from "next/link";
import { useRouter } from "next/navigation";
import { useEffect, useState, useSyncExternalStore } from "react";
import { Field, Form } from "../../components/form";
import { ApiError, get, send, type Me } from "../../lib/api-client";
import { homeFor } from "../../lib/navigation";

const noChange = () => () => {};

export function InvitationForm() {
  const router = useRouter();
  const [signInFirst, setSignInFirst] = useState(false);
  const [me, setMe] = useState<Me | null>(null);
  const hasSecret = useSyncExternalStore(noChange, () => window.location.hash.length > 1, () => true);
  useEffect(() => {
    get<Me>("/me").then(setMe, () => setMe(null)); // signed out is normal here
  }, []);

  if (signInFirst) {
    return (
      <p>This email already has an account. <Link href="/sign-in">Sign in</Link> as that person,
        then open the invitation link again.</p>
    );
  }

  if (!hasSecret) {
    return <p>This page opens from the link in your invitation. Please open the complete link, including everything after the # sign. No link? See <Link href="/create-account">Create account</Link>.</p>;
  }

  return (
    <Form button="Accept invitation" onSend={async (values) => {
      try {
        // The secret follows "#" in the address, which browsers never send to a server.
        const { next } = await send<{ next: string }>("POST", "/auth/accept-invitation", {
          token: window.location.hash.slice(1), displayName: values.displayName ?? null, password: values.password ?? null,
        });
        if (next === "sign-in") {
          setSignInFirst(true);
          return;
        }
        router.replace(homeFor(await get<Me>("/me")));
      } catch (error) {
        if (error instanceof ApiError && error.status === 404) {
          throw new Error("This invitation has expired, was already used, or is incomplete.");
        }
        throw error;
      }
    }}>
      {me ? <p>You are signed in as <strong>{me.email}</strong>.</p> : <>
      <Field label="Your name" name="displayName" autoComplete="name" minLength={2} maxLength={100}
        hint="Use a fictional name while testing." />
      <Field label="Choose a password" name="password" type="password" autoComplete="new-password" minLength={14}
        hint="At least 14 characters. Several unrelated words work well." />
      </>}
    </Form>
  );
}
