"use client";

import { useState } from "react";
import { Field, Form } from "../../components/form";
import { send } from "../../lib/api-client";

export function TwoSteps({ required, onDone }: { required: boolean; onDone: () => void }) {
  const [secret, setSecret] = useState<string | null>(null);
  const [codes, setCodes] = useState<string[] | null>(null);

  if (codes) {
    return (
      <div className="panel">
        <h2>Save your recovery codes</h2>
        <p>Each works once if you lose your phone. They are shown only now. Keep them in a password manager.</p>
        <ul className="codes">{codes.map((code) => <li key={code}><code>{code}</code></li>)}</ul>
        <button type="button" onClick={onDone}>I have saved them</button>
      </div>
    );
  }

  return (
    <div className="panel">
      <h2>{required ? "Set up two-step sign-in to continue" : "Set up two-step sign-in"}</h2>
      {secret === null ? (
        <Form key="password" button="Start" onSend={async ({ password }) => {
          setSecret((await send<{ secret: string }>("POST", "/auth/two-steps/begin", { password })).secret);
        }}>
          <p>{required && "Your role can change important information, so a password alone is not enough. "}
            You need an authenticator app on your phone.</p>
          <Field label="Your password" name="password" type="password" autoComplete="current-password" />
        </Form>
      ) : (
        <Form key="code" button="Turn on" onSend={async ({ code }) => {
          setCodes((await send<{ recoveryCodes: string[] }>("POST", "/auth/two-steps/finish", { code })).recoveryCodes);
        }}>
          <p>In the app, choose to enter a setup key, name it ZubeClaim AI, and type this key:</p>
          <p><code className="secret">{secret.match(/.{1,4}/g)?.join(" ")}</code></p>
          <Field label="6-digit code from the app" name="code" inputMode="numeric" autoComplete="one-time-code" maxLength={7} />
        </Form>
      )}
    </div>
  );
}
