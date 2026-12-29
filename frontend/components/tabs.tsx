"use client";

import { useId, useState, type KeyboardEvent, type ReactNode } from "react";

export interface Tab { label: string; content: ReactNode }

/** Tabs that change only when a person asks. Arrow keys, Home and End move between them, as assistive software expects. */
export function Tabs({ label, tabs, className = "" }: { label: string; tabs: Tab[]; className?: string }) {
  const id = useId();
  const [chosen, setChosen] = useState(0);

  function move(event: KeyboardEvent<HTMLButtonElement>) {
    const next = { ArrowRight: chosen + 1, ArrowLeft: chosen - 1, Home: 0, End: tabs.length - 1 }[event.key];
    if (next === undefined) return;
    event.preventDefault();
    const target = (next + tabs.length) % tabs.length;
    setChosen(target);
    document.getElementById(`${id}-tab-${target}`)?.focus();
  }

  return (
    <div className={`tabs ${className}`}>
      <div role="tablist" aria-label={label} className="tab-list">{tabs.map((tab, i) => (
        <button key={tab.label} type="button" role="tab" id={`${id}-tab-${i}`} aria-selected={i === chosen} aria-controls={`${id}-panel-${i}`}
          tabIndex={i === chosen ? 0 : -1} onClick={() => setChosen(i)} onKeyDown={move}>{tab.label}</button>))}</div>
      {tabs.map((tab, i) => (
        <div key={tab.label} role="tabpanel" id={`${id}-panel-${i}`} aria-labelledby={`${id}-tab-${i}`} hidden={i !== chosen} tabIndex={0}>{tab.content}</div>))}
    </div>
  );
}
