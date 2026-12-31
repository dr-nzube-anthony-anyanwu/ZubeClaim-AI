"use client";

import Link from "next/link";
import { usePathname, useRouter } from "next/navigation";
import { createContext, useCallback, useContext, useEffect, useRef, useState, type ReactNode } from "react";
import { ApiError, get, send, type Duty, type Me, type Role } from "../lib/api-client";
import { mayByDuty } from "../lib/duty-text";
import { mustFinishSetup, pagesFor } from "../lib/navigation";
import { roleText } from "../lib/portal-text";
import { Brand } from "./brand";
import { Confirmation } from "./confirm";
import { Icon } from "./icons";

type Answer = Me | "signed-out" | "failed" | null;
const Person = createContext<{ me: Answer; reload: () => void }>({ me: null, reload: () => {} });

/** The frame of every signed-in page: who is here, and the menu for their role. */
export function AppFrame({ title, children }: { title: string; children: ReactNode }) {
  const path = usePathname();
  const [me, setMe] = useState<Answer>(null);
  const drawer = useRef<HTMLDialogElement>(null);
  const reload = useCallback(() => {
    get<Me>("/me").then(setMe, (error: unknown) => setMe(error instanceof ApiError && error.status === 401 ? "signed-out" : "failed"));
  }, []);
  useEffect(reload, [reload]);
  const known = me && typeof me === "object" ? me : null;
  useEffect(() => { drawer.current?.close(); }, [path]); // choosing a page closes the small-screen menu

  return (
    <div className={known ? "workspace" : "workspace alone"}>
      <a className="skip" href="#content">Skip to the content</a>
      {known && <div className="sidebar"><Brand /><Menu me={known} path={path} /></div>}
      <div className="workspace-page">
        <header className="topbar">
          <div className="topbar-brand"><Brand /></div>
          <p className="topbar-note">Fictional data only</p>
          {known && <p className="topbar-person"><Icon name="account" />{known.displayName}</p>}
          {known && <button type="button" className="plain drawer-button" aria-haspopup="dialog" onClick={() => drawer.current?.showModal()}><Icon name="menu" /><span className="sr-only">Menu</span></button>}
        </header>
        <main id="content" className="panel-page" tabIndex={-1}>
          <h1 className="page-title">{title}</h1>
          <Person.Provider value={{ me, reload }}>{children}</Person.Provider>
        </main>
      </div>
      {known && (
        <dialog ref={drawer} className="drawer" aria-label="Menu">
          <button type="button" className="plain" onClick={() => drawer.current?.close()}><Icon name="cross" /><span className="sr-only">Close the menu</span></button>
          <Menu me={known} path={path} />
        </dialog>
      )}
      <Confirmation />
    </div>
  );
}

function Menu({ me, path }: { me: Me; path: string }) {
  const router = useRouter();
  const [failed, setFailed] = useState(false);
  const working = me.memberships.find((m) => m.organizationId === me.organization?.id);
  return (
    <>
      <div className="working-in"><strong>{working?.organizationName ?? (me.isMember ? "My insurance" : "No organization")}</strong>
        <span>{working ? roleText[working.role] : me.isMember ? "Insured member" : ""}</span></div>
      <nav className="menu" aria-label="Main"><ul>{pagesFor(me).map((page) => (
        <li key={page.href}><Link href={page.href} aria-current={path === page.href || path.startsWith(`${page.href}/`) ? "page" : undefined}><Icon name={page.icon} />{page.label}</Link></li>))}</ul></nav>
      <button type="button" className="sign-out" onClick={() => {
        setFailed(false);
        send("POST", "/auth/sign-out").then(() => router.push("/sign-in"), () => setFailed(true));
      }}><Icon name="signout" />Sign out</button>
      <p role="status" className="sign-out-problem">{failed && "You are still signed in. Please try again."}</p>
    </>
  );
}

/** Shows its content only to these people. The API makes the real decision; this only avoids showing an empty page. */
export function Only({ roles = [], duties, member = false, anyone = false, children }:
  { roles?: Role[]; duties?: Duty[]; member?: boolean; anyone?: boolean; children: (me: Me, reload: () => void) => ReactNode }) {
  const { me, reload } = useContext(Person);
  if (me === null) return <Loading />;
  if (me === "signed-out") return <Message icon="lock" title="Your session has ended"><p>You are signed out. <Link href="/sign-in">Sign in</Link></p></Message>;
  if (me === "failed") return <Message icon="warning" title="No answer"><p role="alert">The service is not available right now. Please try again.</p><button type="button" onClick={reload}>Try again</button></Message>;
  if (anyone) return children(me, reload);
  if (mustFinishSetup(me)) return <Message icon="lock" title="Almost there"><p>First finish setting up <Link href="/account">your account</Link>.</p></Message>;
  if (member ? me.isMember && me.usedTwoSteps : me.organization && !me.mustSetUpTwoSteps && roles.includes(me.organization.role) && (!duties || mayByDuty(me, duties))) return children(me, reload);
  return <Message icon="lock" title="Not available to you"><p>This page is not for your role. Choose another page from the menu.{me.organization?.type === "Provider" && " Your clinic's administrator gives duties."}</p></Message>;
}

export function Loading() {
  return <div className="loading"><p role="status">Loading</p><span aria-hidden="true" /><span aria-hidden="true" /><span aria-hidden="true" /></div>;
}

export function Message({ icon, title, children }: { icon: "lock" | "warning"; title: string; children: ReactNode }) {
  return <div className="panel message"><Icon name={icon} /><h2>{title}</h2>{children}</div>;
}
