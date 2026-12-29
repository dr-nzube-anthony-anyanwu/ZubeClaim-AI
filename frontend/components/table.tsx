"use client";

import { useEffect, useRef, useState, type ReactNode } from "react";

/** A table that scrolls inside its own box on a small screen. Only then the keyboard can stop on it, to scroll it. */
export function Table({ label, children }: { label: string; children: ReactNode }) {
  const box = useRef<HTMLDivElement>(null);
  const [scrolls, setScrolls] = useState(false);
  useEffect(() => {
    const element = box.current!;
    const observer = new ResizeObserver(() => setScrolls(element.scrollWidth > element.clientWidth));
    observer.observe(element);
    observer.observe(element.firstElementChild!);
    return () => observer.disconnect();
  }, []);
  return (
    <div ref={box} className="table-scroll" {...(scrolls && { tabIndex: 0, role: "region", "aria-label": label })}>
      <table>{children}</table>
    </div>
  );
}
