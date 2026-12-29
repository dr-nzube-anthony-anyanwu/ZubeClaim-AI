import type { Tone } from "../lib/status-tone";

export function Pill({ tone = "neutral", children }: { tone?: Tone | "planned"; children: React.ReactNode }) {
  return <span className={`pill ${tone}`}>{children}</span>;
}
