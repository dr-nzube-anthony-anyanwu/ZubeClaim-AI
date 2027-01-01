import type { Duty, Me, Role } from "./api-client";
import { mayByDuty } from "./duty-text.ts";

export interface Page { href: string; label: string; icon: "home" | "claims" | "approval" | "coverage" | "payments" | "activity" | "questions" | "platform" | "eye" | "account" | "people" | "phone" | "list" }

const home: Page = { href: "/home", label: "Home", icon: "home" };
const claims: Page = { href: "/claims", label: "Claims", icon: "claims" };
const authorizations: Page = { href: "/authorizations", label: "Authorizations", icon: "approval" };
const work: Page = { href: "/work", label: "All work", icon: "list" };
const outside: Page = { href: "/outside", label: "Outside insurers", icon: "phone" };
const visits: Page = { href: "/visits", label: "Visits", icon: "people" };
const plans: Page = { href: "/coverage", label: "Plans and members", icon: "coverage" };
const payments: Page = { href: "/payments", label: "Payments", icon: "payments" };
const money: Page = { href: "/money", label: "Money", icon: "payments" };
const activity: Page = { href: "/audit", label: "Activity", icon: "activity" };
const questions: Page = { href: "/questions", label: "Questions", icon: "questions" };
const check: Page = { href: "/coverage", label: "Check coverage", icon: "coverage" };

const pages: Record<Role, Page[]> = {
  PlatformOperator: [{ href: "/platform", label: "Platform", icon: "platform" }, activity],
  ProviderAdmin: [home, work, check, visits, authorizations, claims, outside, money, questions, activity],
  ProviderClerk: [home, work, check, visits, authorizations, claims, outside, money],
  InsurerAdmin: [home, authorizations, claims, plans, payments, questions, activity],
  ClaimsReviewer: [home, authorizations, claims, plans],
  SettlementOfficer: [home, payments, claims],
  Auditor: [home, authorizations, claims, plans, payments, questions, activity],
};

/** Pages of a clinic that need a duty. Home, All work and Activity are for everybody who has the role. */
const needs: Record<string, Duty[]> = {
  "/work": ["FrontDesk", "InsuranceDesk", "Billing"], "/coverage": ["FrontDesk", "InsuranceDesk"], "/visits": ["FrontDesk", "InsuranceDesk"], "/authorizations": ["InsuranceDesk"],
  "/claims": ["InsuranceDesk", "Billing"], "/outside": ["InsuranceDesk"], "/money": ["Billing"], "/questions": ["InsuranceDesk"],
};

/** True when this person must finish two-step sign-in before anything else opens. */
export function mustFinishSetup(me: Me): boolean {
  return me.mustSetUpTwoSteps || (!me.organization && me.isMember && !me.usedTwoSteps);
}

/** The menu. It is only a convenience: the API and the database decide what each person can open. */
export function pagesFor(me: Me): Page[] {
  return [
    ...(me.organization && !me.mustSetUpTwoSteps ? pages[me.organization.role].filter((p) => mayByDuty(me, needs[p.href] ?? []) || !needs[p.href]) : []),
    ...(me.isMember && me.usedTwoSteps ? [{ href: "/my", label: "My cover", icon: "eye" as const }] : []),
    { href: "/account", label: "Account", icon: "account" },
  ];
}

export function homeFor(me: Me): string {
  return mustFinishSetup(me) ? "/account" : pagesFor(me)[0].href;
}
