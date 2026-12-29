"use client";

import { Pill } from "../../components/pill";
import { Table } from "../../components/table";
import type { Overview } from "../../lib/api-client";
import { categoryText, overviewLeft, overviewSays, shareText } from "../../lib/benefit-text";
import { explain, naira } from "../../lib/coverage-text";

/** All benefits of one confirmed person. The page always says that amounts can change, so that sentence never hints at anything. */
export function BenefitOverview({ overview }: { overview: Overview }) {
  if (overview.outcome !== "Covered") {
    const text = explain({ ...overview, memberShare: null, isPartlyUsed: false });
    return <><h3>{text.title}</h3><p>{text.detail}</p></>;
  }
  return (
    <>
      <h3>Eye care benefits, {overview.planName}</h3>
      {overview.yearlyLimit && overview.yearlyLeft && (
        <div className="limit"><p>Left of the yearly limit: {naira(overview.yearlyLeft)} of {naira(overview.yearlyLimit)}</p>
          <meter min={0} max={Number(overview.yearlyLimit)} value={Number(overview.yearlyLeft)} aria-label="Part of the yearly limit that is left">{naira(overview.yearlyLeft)}</meter></div>
      )}
      <Table label="Eye care benefits">
        <thead><tr><th scope="col">Service</th><th scope="col">Plan says</th><th scope="col">Patient pays</th><th scope="col">Plan accepts up to</th><th scope="col">Left of the benefit</th></tr></thead>
        <tbody>{overview.services.map((s) => {
          const says = overviewSays(s);
          return (
            <tr key={s.code}><td>{s.description}<p className="small-note">{s.code}, {categoryText[s.category]}</p></td>
              <td><Pill tone={says.tone}>{says.text}</Pill>{says.detail && <p className="small-note">{says.detail}</p>}{s.needsAuthorization && s.outcome === "Covered" && <p className="small-note">Needs authorization before treatment</p>}</td>
              <td>{s.outcome !== "Covered" ? "All of it" : s.isPartlyUsed ? "More than usual, ask the insurer" : <>{s.memberShare && naira(s.memberShare)}<p className="small-note">{shareText(s.memberPercent, s.memberFixed)}, at the plan&apos;s price</p></>}</td>
              <td className="amount">{s.priceLimit ? naira(s.priceLimit) : "Nothing"}</td>
              <td>{overviewLeft(s)}{s.exclusions && <p className="small-note">Not included: {s.exclusions}</p>}</td></tr>);
        })}</tbody>
      </Table>
      <p>Amounts can change while other claims are being decided.</p>
    </>
  );
}
