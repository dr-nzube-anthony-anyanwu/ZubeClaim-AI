"use client";

import { useRouter } from "next/navigation";
import { useState } from "react";
import { send, type Notice } from "../lib/api-client";
import { useList } from "./list";

/** New messages of one kind. Opening one marks it as read for the whole organization. */
export function Notices({ about }: { about: (notice: Notice) => { href: string; text: string } | null }) {
  const router = useRouter();
  const [showAll, setShowAll] = useState(false);
  const { items } = useList<Notice>("/notices");
  const unread = (items ?? []).flatMap((n) => { const shown = n.isRead ? null : about(n); return shown ? [{ id: n.id, ...shown }] : []; });
  if (unread.length === 0) return null;
  return (
    <div className="panel">
      <h2>New for you</h2>
      <ul>{(showAll ? unread : unread.slice(0, 5)).map((n) => (
        <li key={n.id}><button type="button" className="link" onClick={async () => {
          await send("POST", `/notices/${n.id}/read`);
          router.push(n.href);
        }}>{n.text}</button></li>))}</ul>
      {!showAll && unread.length > 5 && <button type="button" className="quiet" onClick={() => setShowAll(true)}>Show all {unread.length}</button>}
    </div>
  );
}
