import type { DashboardKey, OrganizationType } from "./api-client";

export const tileText: Record<DashboardKey, { label: string; href: string }> = {
  Drafts: { label: "Drafts to finish", href: "/claims" },
  QuestionsForUs: { label: "Questions to answer", href: "/claims" },
  DecisionsToAccept: { label: "Partly approved, to accept or appeal", href: "/claims" },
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
  Paid: { label: "Paid (simulated)", href: "/claims" },
};

/** Areas of the activity record, as the API names them. */
export const areas = {
  claim: "Claims", document: "Documents", settlement: "Payments", settings: "Settings", staff: "Staff",
  invitation: "Invitations", member: "Member accounts", organization: "Organizations",
} as const;

const special: Record<string, string> = {
  "claim.appealed_by_member": "Claim appealed by the member",
  "settings.second_approval_changed": "Second-approval amount changed",
  "staff.sign_in_reset_started": "Sign-in reset started",
  "organization.administrator_reset_started": "Administrator's sign-in reset started",
  "settlement.reversal_prepared": "Payment reversal prepared",
  "member.account_removed": "Member's account access ended",
};

/** "claim.submitted" becomes "Claim submitted", so a new action is readable even before it has its own words. */
export function actionText(action: string): string {
  const text = action.replace(".", " ").replaceAll("_", " ");
  return special[action] ?? text.charAt(0).toUpperCase() + text.slice(1);
}

export const typeText: Record<OrganizationType, string> = { Platform: "Platform", Provider: "Clinic or hospital", Insurer: "Insurer" };
