"use client";

import Link from "next/link";
import { useEffect, useRef, useState } from "react";
import { Field, Form } from "../../../components/form";
import { Icon } from "../../../components/icons";
import { ApiError, send } from "../../../lib/api-client";
import { requestProblem } from "../../../lib/access-text";

export function RequestForm({ type }: { type: "Provider" | "Insurer" }) {
  const [sent, setSent] = useState(false);
  const title = useRef<HTMLHeadingElement>(null);
  useEffect(() => { if (sent) title.current?.focus(); }, [sent]); // the form is gone, so the reader continues at the news

  if (sent) {
    return (
      <div className="sent">
        <Icon name="check" />
        <h2 ref={title} tabIndex={-1}>We received your request</h2>
        <p>If you already have an open request with this email, we keep that one.</p>
        <h3>What happens next</h3>
        <ol>
          <li>The platform operator checks your organization, using contact details that are published, not the ones you typed.</li>
          <li>If everything fits, the operator contacts you with a personal invitation. It works once, for 3 days.</li>
          <li>You choose a password, set up two-step sign-in and invite your colleagues.</li>
        </ol>
        <p className="small-note">No email is sent from this demonstration, and there is no page that shows the state of a request. Without an answer, your details are deleted after 30 days.</p>
        <p><Link href="/">Home page</Link></p>
      </div>
    );
  }

  return (
    <>
      <p className="lead-text">For eye clinics, hospitals, HMOs and insurers. A person checks every request, so this does not open an account yet.</p>
      <p>Insured members do not use this form. <Link href="/create-account">See how members join</Link></p>
      <Form button="Send request" onSend={async (values) => {
        try {
          await send("POST", "/access-requests", { ...values, mayActForOrganization: values.mayActForOrganization === "yes" });
        } catch (error) {
          throw error instanceof ApiError && requestProblem[error.status] ? new Error(requestProblem[error.status]) : error;
        }
        setSent(true);
      }}>
        <label className="field"><span>What are you?</span>
          <select name="type" defaultValue={type}><option value="Provider">Eye clinic or hospital</option><option value="Insurer">HMO or insurer</option></select></label>
        <Field label="Name of the organization" name="organizationName" minLength={2} maxLength={200} autoComplete="organization" />
        <Field label="City" name="city" minLength={2} maxLength={100} autoComplete="address-level2" />
        <Field label="Your name" name="contactName" minLength={2} maxLength={100} autoComplete="name" />
        <Field label="Your job title" name="jobTitle" minLength={2} maxLength={100} autoComplete="organization-title" />
        <Field label="Your work email" name="email" type="email" maxLength={256} autoComplete="email" hint="Use a fictional address ending in .example in this demonstration." />
        <label className="tick-box"><input type="checkbox" name="mayActForOrganization" value="yes" required /><span>I may act for this organization.</span></label>
        <p className="small-note">Please leave out patient details. How we treat your details: <Link href="/privacy">Privacy</Link></p>
      </Form>
    </>
  );
}
