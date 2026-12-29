"use client";

import Link from "next/link";
import { useRouter } from "next/navigation";
import { Only } from "../../components/app-frame";
import { Table } from "../../components/table";
import { State, useList } from "../../components/list";
import { send, type ClaimNotice, type ClaimSummary } from "../../lib/api-client";
import { stateText } from "../../lib/claim-text";
import { naira } from "../../lib/coverage-text";

export function ClaimList() {
  return (
    <Only roles={["ProviderAdmin", "ProviderClerk", "InsurerAdmin", "ClaimsReviewer", "SettlementOfficer", "Auditor"]}>
      {() => <List />}
    </Only>
  );
}

function List() {
  const router = useRouter();
  const claims = useList<ClaimSummary>("/claims");
  const notices = useList<ClaimNotice>("/notices");
  const unread = notices.items?.filter((n) => !n.isRead) ?? [];
  const label = (id: string) => claims.items?.find((c) => c.id === id)?.memberNumber ?? "a claim";

  return (
    <>
      {unread.length > 0 && (
        <div className="panel">
          <h2>New for you</h2>
          <ul>{unread.map((n) => (
            <li key={n.id}><button type="button" className="link" onClick={async () => {
              await send("POST", `/notices/${n.id}/read`);
              router.push(`/claims/${n.claimId}`);
            }}>{label(n.claimId)}: {stateText[n.state]}</button></li>))}</ul>
        </div>
      )}
      <div className="panel">
        <h2>All claims</h2>
        <State {...claims} empty="No claims yet. A clinic starts one after checking a patient's coverage." />
        {claims.items && claims.items.length > 0 && (
          <Table label="Claims">
            <thead><tr><th scope="col">Member</th><th scope="col">With</th><th scope="col">Service date</th><th scope="col">Total</th><th scope="col">Status</th></tr></thead>
            <tbody>{claims.items.map((c) => (
              <tr key={c.id}><td><Link href={`/claims/${c.id}`}>{c.memberNumber}</Link></td><td>{c.partner}</td><td>{c.serviceDate}</td>
                <td>{naira(c.total)}</td><td>{stateText[c.state]}{c.isMine && c.state === "UnderReview" ? " by you" : ""}</td></tr>))}</tbody>
          </Table>
        )}
      </div>
    </>
  );
}
