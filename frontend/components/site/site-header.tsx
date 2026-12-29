"use client";

import Link from "next/link";
import { useEffect, useRef, useState } from "react";
import { solutions } from "../../lib/site-links";
import { Brand } from "../brand";
import { Icon } from "../icons";

export function SiteHeader() {
  const [open, setOpen] = useState<"none" | "menu" | "solutions">("none");
  const header = useRef<HTMLElement>(null);
  const opener = useRef<HTMLButtonElement>(null);

  // Escape or a click elsewhere closes an open menu. Escape also returns to the button that opened it.
  useEffect(() => {
    if (open === "none") return;
    const key = (event: KeyboardEvent) => { if (event.key === "Escape") { setOpen("none"); opener.current?.focus(); } };
    const click = (event: MouseEvent) => { if (!header.current?.contains(event.target as Node)) setOpen("none"); };
    document.addEventListener("keydown", key);
    document.addEventListener("click", click);
    return () => { document.removeEventListener("keydown", key); document.removeEventListener("click", click); };
  }, [open]);
  const toggle = (name: "menu" | "solutions", button: HTMLButtonElement) => {
    opener.current = button;
    setOpen(open === name ? "none" : name);
  };
  const close = () => setOpen("none");

  return (
    <header className="site-header" ref={header}>
      <div className="wide site-bar">
        <Brand />
        <nav className="site-nav" aria-label="Site">
          <Link href="/#product">Product</Link>
          <div className="drop">
            <button type="button" className="plain" aria-expanded={open === "solutions"} aria-controls="solutions-menu" onClick={(event) => toggle("solutions", event.currentTarget)}>Solutions <Icon name="chevron" /></button>
            <ul id="solutions-menu" className="drop-menu" hidden={open !== "solutions"}>{solutions.map((s) => <li key={s.href}><Link href={s.href} onClick={close}>{s.label}</Link></li>)}</ul>
          </div>
          <Link href="/#how-it-works">How it works</Link>
          <Link href="/security">Security</Link>
          <Link href="/#about">About</Link>
        </nav>
        <div className="site-actions">
          <Link href="/sign-in" className="sign-in-link">Sign in</Link>
          <Link href="/create-account" className="button violet">Create account</Link>
          <button type="button" className="plain menu-button" aria-expanded={open === "menu"} aria-controls="small-menu" onClick={(event) => toggle("menu", event.currentTarget)}>
            <Icon name={open === "menu" ? "cross" : "menu"} /><span className="sr-only">Menu</span></button>
        </div>
      </div>
      <nav id="small-menu" className="small-menu" aria-label="Small screen" hidden={open !== "menu"}>
        <ul>
          <li><Link href="/#product" onClick={close}>Product</Link></li>
          {solutions.map((s) => <li key={s.href}><Link href={s.href} onClick={close}>{s.label}</Link></li>)}
          <li><Link href="/#how-it-works" onClick={close}>How it works</Link></li>
          <li><Link href="/security" onClick={close}>Security</Link></li>
          <li><Link href="/#about" onClick={close}>About</Link></li>
          <li><Link href="/sign-in" onClick={close}>Sign in</Link></li>
          <li><Link href="/create-account" onClick={close}>Create account</Link></li>
        </ul>
      </nav>
    </header>
  );
}
