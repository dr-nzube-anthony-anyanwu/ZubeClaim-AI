import { useId } from "react";
import type { EyeSide } from "../lib/api-client";
import { eyeText } from "../lib/claim-text";

/** Which eye a service is for. A label for people: it never raises or lowers what the plan pays. */
export function EyeField({ name, value, optional = false }: { name: string; value?: EyeSide; optional?: boolean }) {
  const id = useId();
  return (
    <label className="field">
      <span>Which eye?</span>
      <select name={name} defaultValue={value ?? ""} required={!optional} aria-describedby={id}>
        {!optional && <option value="" disabled>Please choose</option>}
        {Object.entries(eyeText).filter(([side]) => optional || side !== "NotStated").map(([side, text]) => <option key={side} value={side}>{text}</option>)}
      </select>
      <small id={id}>{optional ? "Needed only when the plan asks for it. Never write a prescription here." : "The plan asks for this. It does not change what is paid."}</small>
    </label>
  );
}
