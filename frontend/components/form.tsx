"use client";

import { useId, useState, type FormEvent, type ReactNode } from "react";

export function Field({ label, name, hint, ...input }:
  { label: string; name: string; hint?: string } & React.InputHTMLAttributes<HTMLInputElement>) {
  const id = useId();
  return (
    <label className="field">
      <span>{label}</span>
      <input name={name} required aria-describedby={hint ? id : undefined} {...input} />
      {hint && <small id={id}>{hint}</small>}
    </label>
  );
}

export function Area({ label, name, hint, ...input }:
  { label: string; name: string; hint?: string } & React.TextareaHTMLAttributes<HTMLTextAreaElement>) {
  const id = useId();
  return (
    <label className="field">
      <span>{label}</span>
      <textarea name={name} rows={3} maxLength={1000} required aria-describedby={hint ? id : undefined} {...input} />
      {hint && <small id={id}>{hint}</small>}
    </label>
  );
}

/** Shows progress and problems the same way everywhere. */
export function Form({ button, quiet = false, onSend, children }:
  { button: string; quiet?: boolean; onSend: (values: Record<string, string>) => Promise<string | void>; children: ReactNode }) {
  const [busy, setBusy] = useState(false);
  const [message, setMessage] = useState<{ text: string; good: boolean } | null>(null);

  async function submit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    const form = event.currentTarget;
    const values = Object.fromEntries([...new FormData(form)].map(([key, value]) => [key, String(value)]));
    setBusy(true);
    setMessage(null);
    try {
      const done = await onSend(values);
      if (done) {
        form.reset();
        setMessage({ text: done, good: true });
      }
    } catch (error) {
      setMessage({ text: error instanceof Error ? error.message : "Something went wrong.", good: false });
    } finally {
      setBusy(false);
    }
  }

  return (
    <form className="form" onSubmit={submit}>
      {children}
      <button type="submit" className={quiet ? "quiet" : undefined} disabled={busy}>{busy ? "Please wait" : button}</button>
      <p role="status" className={message?.good ? "good" : "problem"}>{message?.text}</p>
    </form>
  );
}
