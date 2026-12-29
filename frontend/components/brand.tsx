import Link from "next/link";

/** The eye mark, redrawn from the approved artwork. The lids take the colour of the text, so it works on dark and light. */
export function Mark({ className }: { className?: string }) {
  return (
    <svg className={className ? `eye-mark ${className}` : "eye-mark"} viewBox="16 54 224 168" aria-hidden="true" focusable="false">
      <path fill="currentColor" d="M20 131C54 87 90 61 128 61s72 25 104 68c2 4-3 8-7 5C194 99 163 80 128 80S60 99 28 134c-4 3-10 1-8-3Z" />
      <path fill="currentColor" d="M24 149c-2-5 5-8 9-4 30 32 60 50 95 50 13 0 24-2 34-6l12 16c-13 7-28 10-46 10-40 0-74-23-104-66Z" />
      <path className="iris" fillRule="evenodd" d="M127 93a43.5 43.5 0 1 1 0 87 43.5 43.5 0 1 1 0-87Zm0 25a18.5 18.5 0 1 0 0 37 18.5 18.5 0 1 0 0-37Z" />
      <path className="tick" d="m166 178 17 16 40-43" />
    </svg>
  );
}

export function Brand() {
  return <Link href="/" className="brand"><Mark /><span>ZubeClaim <span className="accent">AI</span></span></Link>;
}
