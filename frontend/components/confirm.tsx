"use client";

import { useEffect, useRef, useState } from "react";

interface Question { text: string; yes: string; answer: (agreed: boolean) => void }
let show: ((question: Question) => void) | null = null;

/** Asks before something final happens. Without an open page to ask on, the answer is no. */
export function confirmFirst(text: string, yes: string): Promise<boolean> {
  return new Promise((answer) => { if (show) show({ text, yes, answer }); else answer(false); });
}

/** The browser's own dialog element keeps the keyboard inside, closes with Escape, and returns to where the person was. */
export function Confirmation() {
  const box = useRef<HTMLDialogElement>(null);
  const [question, setQuestion] = useState<Question | null>(null);
  useEffect(() => { show = setQuestion; return () => { show = null; }; }, []);
  useEffect(() => { if (question && !box.current?.open) box.current?.showModal(); }, [question]);
  const close = (agreed: boolean) => { question?.answer(agreed); setQuestion(null); box.current?.close(); };
  return (
    <dialog ref={box} className="confirm" role="alertdialog" aria-labelledby="confirm-title" aria-describedby="confirm-text"
      onCancel={(event) => { event.preventDefault(); close(false); }}>
      <h2 id="confirm-title">Are you sure?</h2>
      <p id="confirm-text">{question?.text}</p>
      <div className="confirm-buttons">
        <button type="button" className="quiet" onClick={() => close(false)}>Go back</button>
        <button type="button" onClick={() => close(true)}>{question?.yes}</button>
      </div>
    </dialog>
  );
}
