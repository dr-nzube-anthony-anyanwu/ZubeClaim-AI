import type { Me, Role } from "./api-client";

export interface Page { href: string; label: string }

const home = { href: "/home", label: "Home" };
const claims = { href: "/claims", label: "Claims" };
const plans = { href: "/coverage", label: "Plans and members" };
const payments = { href: "/payments", label: "Payments" };
const activity = { href: "/audit", label: "Activity" };
const questions = { href: "/questions", label: "Questions" };
const check = { href: "/coverage", label: "Check coverage" };

const pages: Record<Role, Page[]> = {
  PlatformOperator: [{ href: "/platform", label: "Platform" }, activity],
  ProviderAdmin: [home, check, claims, questions, activity],
  ProviderClerk: [home, check, claims],
  InsurerAdmin: [home, claims, plans, payments, questions, activity],
  ClaimsReviewer: [home, claims, plans],
  SettlementOfficer: [home, payments, claims],
  Auditor: [home, claims, plans, payments, questions, activity],
};

/** True when this person must finish two-step sign-in before anything else opens. */
export function mustFinishSetup(me: Me): boolean {
  return me.mustSetUpTwoSteps || (!me.organization && me.isMember && !me.usedTwoSteps);
}

/** The menu. It is only a convenience: the API and the database decide what each person can open. */
export function pagesFor(me: Me): Page[] {
  return [
    ...(me.organization && !me.mustSetUpTwoSteps ? pages[me.organization.role] : []),
    ...(me.isMember && me.usedTwoSteps ? [{ href: "/my", label: "My cover" }] : []),
    { href: "/account", label: "Account" },
  ];
}

export function homeFor(me: Me): string {
  return mustFinishSetup(me) ? "/account" : pagesFor(me)[0].href;
}
