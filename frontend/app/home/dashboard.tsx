"use client";

import Link from "next/link";
import { Only } from "../../components/app-frame";
import { Icon } from "../../components/icons";
import { State, useList } from "../../components/list";
import type { DashboardTile, Me } from "../../lib/api-client";
import { naira } from "../../lib/coverage-text";
import { tileNumber, tileText } from "../../lib/portal-text";

export function Dashboard() {
  return (
    <Only roles={["ProviderAdmin", "ProviderClerk", "InsurerAdmin", "ClaimsReviewer", "SettlementOfficer", "Auditor"]}>
      {(me) => <Tiles key={me.organization?.id} me={me} />}
    </Only>
  );
}

function Tiles({ me }: { me: Me }) {
  const { items, problem } = useList<DashboardTile>("/dashboard");
  const name = me.memberships.find((m) => m.organizationId === me.organization?.id)?.organizationName;
  const forMe = items?.filter((t) => t.forMe) ?? [];
  const others = items?.filter((t) => !t.forMe) ?? [];
  const isClinic = me.organization?.type === "Provider";
  return (
    <>
      <p className="lead">{name}</p>
      {isClinic && <div className="quick"><Link href="/coverage" className="button">Check a patient&apos;s cover</Link></div>}
      <State items={items} problem={problem} />
      {forMe.length > 0 && (
        <section aria-labelledby="for-me"><h2 id="for-me" className="section-title">Waiting for you</h2>
          {forMe.every((t) => t.count === 0) && <p className="nothing"><Icon name="check" />Nothing is waiting for you right now.</p>}
          <TileList tiles={forMe} /></section>
      )}
      {others.length > 0 && <section aria-labelledby="overview"><h2 id="overview" className="section-title">Overview</h2><TileList tiles={others} /></section>}
      {items && <p className="small-note">Counted from your organization&apos;s records when this page opened.</p>}
    </>
  );
}

function TileList({ tiles }: { tiles: DashboardTile[] }) {
  return (
    <ul className="tiles">{tiles.map((t) => (
      <li key={t.key} className={t.forMe && t.count > 0 ? "tile busy" : "tile"}>
        <Link href={t.key === "Paid" && tiles.some((x) => x.key === "Members") ? "/payments" : tileText[t.key].href}>
          <span className="tile-label">{tileText[t.key].label}</span>
          <strong>{tileNumber(t.key, t.count)}</strong>
          {t.amount !== null && <span>{naira(t.amount)}</span>}
        </Link>
      </li>))}</ul>
  );
}
