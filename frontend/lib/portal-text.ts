import { refusalText, verificationText } from "./access-text.ts";
import type { DashboardKey, OrganizationType, Role } from "./api-client";

export const tileText: Record<DashboardKey, { label: string; href: string }> = {
  OpenVisits: { label: "Open visits", href: "/visits" },
  OutsideToCheck: { label: "Outside answers to check", href: "/outside" },
  Drafts: { label: "Drafts to finish", href: "/claims" },
  QuestionsForUs: { label: "Questions to answer", href: "/claims" },
  DecisionsToAccept: { label: "Partly approved, to accept or appeal", href: "/claims" },
  AuthorizationQuestions: { label: "Authorizations: questions to answer", href: "/authorizations" },
  NoAnswerInTime: { label: "Insurer did not answer in time", href: "/authorizations" },
  OverdueRequests: { label: "Requests past your answer time", href: "/authorizations" },
  AnsweredInTime: { label: "Requests answered in time, last 30 days", href: "/authorizations" },
  AuthorizationsToUse: { label: "Approved authorizations to use", href: "/authorizations" },
  MyAuthorizationReviews: { label: "Your open authorization reviews", href: "/authorizations" },
  NewAuthorizations: { label: "New authorization requests", href: "/authorizations" },
  AuthorizationSecondApprovals: { label: "Authorizations: second approvals", href: "/authorizations" },
  WithInsurer: { label: "With the insurer", href: "/claims" },
  Refused: { label: "Not approved", href: "/claims" },
  AwaitingPayment: { label: "Approved, not paid yet", href: "/claims" },
  NewClaims: { label: "New claims to review", href: "/claims" },
  Appeals: { label: "Appeals you can take", href: "/claims" },
  MyReviews: { label: "Your open reviews", href: "/claims" },
  SecondApprovals: { label: "Second approvals", href: "/claims" },
  ReadyToPay: { label: "Ready to pay", href: "/payments" },
  ToAuthorize: { label: "Payments to authorize", href: "/payments" },
  PaymentsWithoutAnswer: { label: "Payments without an answer", href: "/payments" },
  Members: { label: "Members", href: "/coverage" },
  EnrolledToday: { label: "Members covered today", href: "/coverage" },
  OpenClaims: { label: "Open claims", href: "/claims" },
  HintsUseful: { label: "Hints reviewers found useful", href: "/claims" },
  HintsNotUseful: { label: "Hints reviewers found not useful", href: "/claims" },
  DecisionsJustBelowLimit: { label: "Decisions just below the second approval, last 90 days", href: "/claims" },
  Paid: { label: "Paid (simulated)", href: "/claims" },
};

/** Most numbers count things. This one is a share. */
export const tileNumber = (key: DashboardKey, count: number): string => key === "AnsweredInTime" ? `${count}%` : String(count);

/** Areas of the activity record, as the API names them. */
export const areas = {
  claim: "Claims", authorization: "Authorizations", document: "Documents", settlement: "Payments", settings: "Settings", staff: "Staff",
  invitation: "Invitations", member: "Member accounts", organization: "Organizations", outside: "Outside insurers", work: "Work",
} as const;

const special: Record<string, string> = {
  "claim.summary_requested": "Summary requested",
  "question.answered": "Question about totals answered",
  "claim.hint_answered": "Hint answered",
  "document.reading_corrected": "Value read from a document corrected",
  "claim.appealed_by_guardian": "Claim appealed by a parent or guardian",
  "member.guardian_linked": "Parent or guardian linked to a child",
  "member.guardian_ended": "Parent's or guardian's access to a child ended",
  "claim.appealed_by_member": "Claim appealed by the member",
  "settings.authorization_days_changed": "Validity of authorizations changed",
  "claim.authorization_used": "Authorization linked to a claim",
  "claim.authorization_removed": "Authorization removed from a claim",
  "authorization.information_requested": "Authorization: question sent to the clinic",
  "authorization.treated_without_answer": "Treatment without an answer noted",
  "authorization.treatment_note_revoked": "Note about treatment marked as a mistake",
  "authorization.withdrawal_asked": "Asked to take an approval back",
  "authorization.withdrawal_declined": "Approval kept, the second reviewer did not agree",
  "authorization.withdrawn": "Approval taken back",
  "settings.answer_time_changed": "Time to answer requests changed",
  "money.received_noted": "Money noted as arrived",
  "money.received_taken_back": "Note about money taken back",
  "outside.bill_noted": "Bill to an outside insurer noted",
  "outside.bill_taken_back": "Note about an outside bill taken back",
  "outside.money_noted": "Money from an outside insurer noted as arrived",
  "outside.money_taken_back": "Note about outside money taken back",
  "visit.quotation_made": "Cost estimate made for a patient",
  "visit.quotation_chosen": "Patient's choice of an estimate written down",
  "authorization.returned": "Authorization sent back by the second reviewer",
  "settings.second_approval_changed": "Second-approval amount changed",
  "staff.sign_in_reset_started": "Sign-in reset started",
  "organization.request_refused": "Request for access refused",
  "organization.administrator_reset_started": "Administrator's sign-in reset started",
  "settlement.reversal_prepared": "Payment reversal prepared",
  "plan.restart_accepted": "Plan published although earlier use will not count",
  "outside.insurer_added": "Outside insurer added to the clinic's list",
  "outside.insurer_closed": "Outside insurer taken off the clinic's list",
  "outside.recorded": "Answer of an outside insurer written down",
  "outside.checked": "Answer of an outside insurer checked by a colleague",
  "outside.doubted": "Answer of an outside insurer marked as doubtful",
  "outside.ended": "Record about an outside insurer ended",
  "staff.duties_changed": "Duties of a colleague changed",
  "staff.own_duties_changed": "Administrator changed their own duties",
  "work.taken": "Work taken",
  "work.given_back": "Work given back",
  "work.passed": "Work passed to a colleague",
  "member.account_removed": "Member's account access ended",
};

/** "claim.submitted" becomes "Claim submitted", so a new action is readable even before it has its own words. */
export function actionText(action: string): string {
  const text = action.replace(".", " ").replace(/_/g, " ");
  return special[action] ?? text.charAt(0).toUpperCase() + text.slice(1);
}

/** One word from a fixed list, or an old and a new setting. */
export function detailText(detail: string): string {
  return ({ ...verificationText, ...refusalText } as Record<string, string>)[detail] ?? detail;
}

export const typeText: Record<OrganizationType, string> = { Platform: "Platform", Provider: "Clinic or hospital", Insurer: "Insurer" };

export const roleText: Record<Role, string> = {
  PlatformOperator: "Platform operator", ProviderAdmin: "Clinic administrator", ProviderClerk: "Clinic staff", InsurerAdmin: "Insurer administrator",
  ClaimsReviewer: "Claims reviewer", SettlementOfficer: "Settlement officer", Auditor: "Auditor",
};
