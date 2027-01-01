/** Talks to the API from the browser. The sign-in cookie is invisible to this code. */
export type Role = "PlatformOperator" | "ProviderAdmin" | "ProviderClerk" | "InsurerAdmin" | "ClaimsReviewer" | "SettlementOfficer" | "Auditor";
export type OrganizationType = "Platform" | "Provider" | "Insurer";
export interface Membership { organizationId: string; organizationName: string; type: OrganizationType; role: Role }
export interface Me {
  displayName: string; email: string; twoStepsEnabled: boolean; mustSetUpTwoSteps: boolean;
  organization: { id: string; type: OrganizationType; role: Role; duties: Duty[] } | null; memberships: Membership[];
  isMember: boolean; usedTwoSteps: boolean;
}
/** What a person does at a clinic. Everybody else has none. */
export type Duty = "FrontDesk" | "InsuranceDesk" | "Billing";
export interface Staff { id: string; displayName: string; email: string; role: Role; status: "Active" | "Suspended"; duties: Duty[] }
export type WorkKind = "Visit" | "Authorization" | "Claim" | "Outside";
export type WorkNext = "AnswerInsurer" | "UseApprovalSoon" | "NoAnswerInTime" | "ReadWithdrawal" | "AcceptOrAppeal" | "CheckOutside" | "SendClaim" | "ReadRefusal" | "ContinueVisit" | "CloseVisit" | "UseApproval" | "WaitForInsurer" | "WaitForPayment" | "Nothing";
export interface WorkItem {
  kind: WorkKind; id: string; person: string; partner: string; careOn: string; state: string; next: WorkNext; forMe: boolean; canOpen: boolean; canTake: boolean; takenBy: string | null; isMine: boolean; at: string;
}
export interface Colleague { id: string; name: string }
export interface ClaimMoney {
  id: string; partner: string; memberNumber: string; serviceDate: string; state: ClaimState; version: number; total: string; isAccepted: boolean;
  decisions: { number: number; outcome: ClaimState; submitted: string; allowed: string; memberPays: string; insurerPays: string; at: string }[];
  payments: { isReversal: boolean; amount: string; reference: string; completedAt: string }[];
}
export interface Organization { id: string; type: OrganizationType; status: string; displayName: string }
export interface InsuredMember { id: string; memberNumber: string; displayName: string; hasAccount: boolean }
export type GuardianRelation = "Parent" | "LegalGuardian";
/** What the insurer looked at. A fixed list, so nobody types private details. */
export type GuardianProof = "BirthCertificate" | "CourtPaper" | "FamilyPlanRecords";
export interface GuardianLink {
  id: string; childNumber: string; childName: string; guardianNumber: string; guardianName: string; relation: GuardianRelation; proof: GuardianProof;
  createdAt: string; lastDay: string; endedAt: string | null; isActive: boolean;
}
export interface MyChild { id: string; name: string; memberNumber: string; insurer: string; relation: GuardianRelation; lastDay: string }
export interface Partner { id: string; name: string }
export interface Contract { id: string; partnerId: string; partnerName: string; startsOn: string; endsOn: string | null }
export type ServiceCategory = "Consultation" | "Refraction" | "Lenses" | "Frames" | "ContactLenses" | "Medication" | "Investigation" | "Procedure" | "Other";
export type Counting = "Pieces" | "Pairs";
/** What a service is within a pair of glasses. Never a prescription. */
export type GlassesPart = "None" | "Frame" | "Lens" | "CompleteGlasses" | "Extra";
export type EyeSide = "NotStated" | "Right" | "Left" | "Both" | "NotApplicable";
export interface PlanService { id: string; code: string; description: string; isCovered: boolean; price: string; memberPercent: number; waitingDays: number; memberFixed: string | null; category: ServiceCategory; benefitId: string | null; needsAuthorization: boolean; part: GlassesPart; asksEye: boolean }
export interface PlanBenefit { id: string; code: string; name: string; amountLimit: string | null; times: number | null; everyMonths: number | null; exclusions: string | null; counting: Counting; moneyMonths: number | null; largerId: string | null; isLarger: boolean; countsFrom: string | null; continues: string[] }
export interface BenefitRoom { name: string; unitsLeft: number | null; amountLeft: string | null; framesLeft: number | null; lensesLeft: number | null; larger: { name: string; amountLeft: string | null } | null }
export interface PlanVersion { id: string; number: number; status: "Draft" | "Published"; startsOn: string; endsOn: string; annualLimit: string; services: PlanService[]; benefits: PlanBenefit[] }
export interface Plan { id: string; name: string; versions: PlanVersion[] }
export interface Enrollment { id: string; memberId: string; planName: string; versionNumber: number; startsOn: string; endsOn: string }
export interface Eligibility {
  outcome: "Covered" | "NotCovered" | "Unknown"; planName: string | null; memberShare: string | null; validUntil: string; isPartlyUsed: boolean; needsAuthorization: boolean;
  checkId: string; reason: "None" | "NotConfirmed" | "NoContractOnDate" | "NotEnrolledOnDate" | "PlanNotEffective" | "ServiceNotListed" | "ServiceNotCovered" | "WaitingPeriod" | "BenefitUsedUp" | "YearlyLimitUsedUp" | "AuthorizationMissing" | "ExtraWithoutLens";
}

export interface OverviewService {
  code: string; description: string; category: ServiceCategory; outcome: Eligibility["outcome"]; reason: Eligibility["reason"]; isPartlyUsed: boolean; memberShare: string | null;
  priceLimit: string | null; memberPercent: number; memberFixed: string | null; benefit: BenefitRoom | null; exclusions: string | null; needsAuthorization: boolean; part: GlassesPart; asksEye: boolean;
}
export interface Overview {
  checkId: string; outcome: Eligibility["outcome"]; reason: Eligibility["reason"]; planName: string | null; yearlyLimit: string | null; yearlyLeft: string | null; validUntil: string; services: OverviewService[];
}
export type ClaimState = "Draft" | "Submitted" | "UnderReview" | "NeedsInformation" | "Resubmitted" | "Approved" | "PartiallyApproved" | "Denied" | "AppealPending" | "Cancelled" | "AwaitingSecondApproval" | "SettlementPending" | "SettlementFailed" | "Settled" | "Reversed";
export type DecisionReason = "MeetsPlan" | "PriceAbovePlan" | "ServiceNotCovered" | "NotEnrolled" | "MissingEvidence" | "PossibleDuplicate" | "LimitReached" | "Other";
export interface ClaimSummary { id: string; partner: string; memberNumber: string; serviceDate: string; state: ClaimState; total: string; isMine: boolean; createdAt: string }
export interface ClaimLine { id: string; serviceCode: string; description: string; quantity: number; unitPrice: string; amount: string; finding: Eligibility["reason"] | null; most: string | null; suggested: string | null; benefit: BenefitRoom | null; eye: EyeSide; part: GlassesPart | null; authorizationId?: string | null }
export interface ClaimRevision { number: number; note: string | null; total: string; submittedAt: string | null; lines: ClaimLine[] }
export interface ClaimDocument { id: string; revision: number; fileName: string; size: number; scan: "Waiting" | "Clean" | "Infected"; canRemove: boolean }
export interface ClaimDecision { round: number; outcome: ClaimState; reason: DecisionReason; note: string | null; submitted: string; allowed: string; memberPays: string; insurerPays: string; decidedAt: string; needsSecondApproval: boolean; secondReviewerAgreed: boolean | null; secondReviewerNote: string | null; byMe: boolean }
export interface ClaimPayment { isReversal: boolean; amount: string; reference: string; completedAt: string }
export interface Claim {
  id: string; partner: string; memberNumber: string; planName: string; serviceDate: string; state: ClaimState; version: number; isMine: boolean;
  limitLeft: string | null; revisions: ClaimRevision[]; documents: ClaimDocument[]; decisions: ClaimDecision[];
  history: { state: ClaimState; revision: number; note: string | null; byUs: boolean; byMember: boolean; byGuardian: boolean; at: string }[];
  isAccepted: boolean; payments: ClaimPayment[];
  /** "choose": two linked authorizations fit this service, so the clinic says which one. */
  authorization: { linked: { id: string; code: string; validUntil: string }[]; missing: string[]; choose: string[] };
  visitId: string | null;
}
export interface UsableAuthorization { id: string; code: string; treatmentDate: string; validUntil: string }
export type AuthorizationState = "Requested" | "UnderReview" | "NeedsInformation" | "AwaitingSecondApproval" | "Approved" | "PartiallyApproved" | "Refused" | "Cancelled" | "Withdrawn";
/** The time the insurer promised itself. dueAt while it runs, remainingMinutes while a question pauses it. */
export interface AnswerClock { hours: number; dueAt: string | null; remainingMinutes: number | null; isOver: boolean; pauses: number; isAnswered: boolean }
export type TreatedReason = "Urgent" | "NoAnswer";
export interface AuthorizationSummary {
  id: string; partner: string; memberNumber: string; treatmentDate: string; state: AuthorizationState; isLate: boolean; code: string | null; validUntil: string | null; claimBy: string | null;
  isExpired: boolean; isUsed: boolean; isMine: boolean; createdAt: string; clock: AnswerClock | null; isTreated: boolean;
}
export interface AuthorizableService { code: string; description: string; priceLimit: string; asksEye: boolean }
export interface Authorization {
  summary: AuthorizationSummary; planName: string; version: number; reason: string; lateReason: string | null; validFrom: string | null; claimId: string | null; limitLeft: string | null;
  lines: ClaimLine[];
  decisions: { round: number; outcome: AuthorizationState; note: string | null; insurerPays: string; decidedAt: string; needsSecondApproval: boolean; secondReviewerAgreed: boolean | null; secondReviewerNote: string | null; byMe: boolean;
    lines: { lineId: string; units: number; allowed: string; memberPays: string; insurerPays: string }[] }[];
  history: { state: AuthorizationState; note: string | null; byUs: boolean; at: string }[];
  overlaps: { serviceCode: string; otherRequest: string | null; otherTreatment: string | null }[];
  treated: { id: string; reason: TreatedReason; treatedOn: string; notedAt: string; isRevoked: boolean }[];
  files: Pick<ClaimDocument, "id" | "fileName" | "size" | "scan" | "canRemove">[];
  /** For the insurer only: a second reviewer must still agree. */
  withdrawal: { reason: string; askedAt: string; byMe: boolean } | null; canWithdraw: boolean;
}
export interface MyAuthorization {
  id: string; clinic: string; insurer: string; treatmentDate: string; state: AuthorizationState; code: string | null; validUntil: string | null; note: string | null; isUsed: boolean; requestedAt: string; isOver: boolean;
  lines: { description: string; quantity: number; units: number | null; allowed: string | null; memberPays: string | null; eye: EyeSide }[];
}
export type VisitState = "Open" | "Sent" | "Closed";
export interface VisitSummary { id: string; insurer: string; memberNumber: string; serviceDate: string; state: VisitState; isUsable: boolean; total: string; createdAt: string }
export interface VisitLine { id: string; serviceCode: string; description: string; quantity: number; unitPrice: string; amount: string; eye: EyeSide }
export interface VisitRequest { id: string; state: AuthorizationState; code: string | null; validUntil: string | null; services: string[]; lineIds: string[]; isOver: boolean; isTreated: boolean }
export interface Visit {
  id: string; insurer: string; memberNumber: string; planName: string; serviceDate: string; lastDay: string; state: VisitState; isUsable: boolean; version: number; checkedUntil: string;
  referredBy: string | null; referredOn: string | null; total: string; lines: VisitLine[]; requests: VisitRequest[]; claim: { id: string; state: ClaimState } | null;
}
/** number 1 is the visit as entered, 2 the other choice. The API puts the cheaper one for the patient first. */
export interface QuotedOption {
  number: number; total: string; patientPays: string; insurerPays: string; patientPaysIfAgreed: string | null;
  lines: { description: string; quantity: number; amount: string; eye: EyeSide; finding: Eligibility["reason"]; allowed: string; insurerPays: string; patientPays: string }[];
}
export interface Quotation { id: string; createdAt: string; validUntil: string; isCurrent: boolean; chosenOption: number | null; chosenAt: string | null; isOutdated: boolean; options: QuotedOption[] }
export interface MyQuotation { id: string; clinic: string; insurer: string; serviceDate: string; madeAt: string; validUntil: string; isCurrent: boolean; chosenOption: number | null; options: QuotedOption[] }
export type ReadinessKind = "NoServices" | "FileNotScanned" | "EyeMissing" | "ApprovalMissing" | "ApprovalChoice" | "ApprovalEndsSoon" | "NotPaid" | "PriceAbovePlan" | "MoreThanLeft" | "DiffersFromVisit" | "CheckTooOld";
export interface ReadinessItem { kind: ReadinessKind; stops: boolean; codes: string[]; until: string | null }
export interface VisitService { code: string; description: string; category: ServiceCategory; isCovered: boolean; needsAuthorization: boolean; asksEye: boolean }
export type SettlementState = "Prepared" | "Sending" | "Paid" | "Failed" | "Cancelled";
export interface Payable { claimId: string; clinic: string; memberNumber: string; state: ClaimState; amount: string }
export interface Settlement { id: string; claimId: string; clinic: string; memberNumber: string; kind: "Payment" | "Reversal"; reversesId: string | null; amount: string; state: SettlementState; reason: string | null; reference: string | null; preparedByMe: boolean; preparedAt: string; completedAt: string | null }
export interface Ledger { claimsCost: string; simulatedBank: string; total: string; entries: { settlementId: string; account: "ClaimsCost" | "SimulatedBank"; amount: string; at: string }[] }
export interface Reconciliation { matched: number; differences: { settlementId: string; kind: "PaidButNotRecorded" | "RecordedButUnknownToService" | "AmountDiffers" | "UnknownToUs"; ours: string | null; theirs: string | null }[] }
/** About a claim or about an authorization, never both. */
export interface Notice { id: string; claimId: string | null; state: ClaimState | null; authorizationId: string | null; authorizationState: AuthorizationState | null; createdAt: string; isRead: boolean }

export interface MyCoverage {
  enrollmentId: string; insurer: string; memberNumber: string; memberName: string; planName: string; startsOn: string; endsOn: string;
  annualLimit: string; used: string; held: string; services: { description: string; isCovered: boolean; memberPercent: number; waitingDays: number; memberFixed: string | null; category: ServiceCategory; benefit: string | null; amountLimit: string | null; times: number | null; everyMonths: number | null; exclusions: string | null; needsAuthorization: boolean; counting: Counting | null; moneyMonths: number | null }[];
  benefits: MyBenefit[];
}
export interface MyCoverCheck { clinic: string; insurer: string; at: string; allBenefits: boolean }
export interface MyBenefit { name: string; amountLimit: string | null; amountLeft: string | null; times: number | null; everyMonths: number | null; unitsLeft: number | null; freeAgainOn: string | null; exclusions: string | null; counting: Counting; moneyMonths: number | null; isLarger: boolean; framesLeft: number | null; lensesLeft: number | null; larger: string | null }
export interface MyClaimSummary { id: string; clinic: string; insurer: string; planName: string; serviceDate: string; state: ClaimState; version: number; total: string; clinicAccepted: boolean; mayAppeal: boolean }
export interface MyClaim {
  claim: MyClaimSummary; lines: { description: string; quantity: number; amount: string; eye: EyeSide }[];
  decisions: { number: number; outcome: ClaimState; reason: DecisionReason; note: string | null; submitted: string; allowed: string; memberPays: string; insurerPays: string; at: string }[];
  payments: { isReversal: boolean; amount: string; at: string }[]; steps: { state: ClaimState; byMe: boolean; byMember: boolean; byGuardian: boolean; at: string }[];
}
export type OutsideAnswer = "Yes" | "Partly" | "No";
export type OutsideWay = "Telephone" | "Email" | "Letter" | "Portal";
export type OutsideState = "Recorded" | "Checked" | "Doubted" | "Ended";
export type OutsideCheck = "ComparedDocument" | "LookedInPortal" | "CalledBack";
export type OutsideRefusal = "NotCovered" | "PriceTooHigh" | "LimitReached" | "NotInsured" | "PapersMissing" | "NoReasonGiven" | "Other";
export interface OutsideInsurer { id: string; name: string }
/** What a clinic wrote down about an insurer that does not use ZubeClaim. Never an approval of ZubeClaim. */
export interface OutsideSummary {
  id: string; insurer: string; patientNumber: string; initials: string; serviceDate: string; answer: OutsideAnswer; way: OutsideWay; amount: string; validUntil: string | null;
  state: OutsideState; checkedHow: OutsideCheck | null; isOver: boolean; hasDocument: boolean; iCanCheck: boolean; recordedAt: string;
}
export interface OutsideEvent { state: OutsideState; how: OutsideCheck | null; spokeTo: string | null; spokeAt: string | null; reason: string | null; who: string; at: string }
export interface OutsideRecord {
  summary: OutsideSummary; answeredBy: string; answeredAt: string; reference: string | null; recordedBy: string; reason: string | null; version: number; canTakeFiles: boolean;
  services: { description: string; quantity: number; eye: EyeSide }[]; files: { id: string; fileName: string; size: number; scan: ClaimDocument["scan"]; canRemove: boolean }[]; history: OutsideEvent[];
  askedAt: string | null; refusal: OutsideRefusal | null;
}
export type DashboardKey = "OpenVisits" | "OutsideToCheck" | "Drafts" | "QuestionsForUs" | "DecisionsToAccept" | "AuthorizationQuestions" | "NoAnswerInTime" | "OverdueRequests" | "AnsweredInTime" | "AuthorizationsToUse" | "MyAuthorizationReviews" | "NewAuthorizations" | "AuthorizationSecondApprovals" | "WithInsurer" | "Refused" | "AwaitingPayment" | "NewClaims" | "Appeals" | "MyReviews" | "SecondApprovals" | "ReadyToPay" | "ToAuthorize" | "PaymentsWithoutAnswer" | "Members" | "EnrolledToday" | "OpenClaims" | "HintsUseful" | "HintsNotUseful" | "DecisionsJustBelowLimit" | "Paid";
export interface DashboardTile { key: DashboardKey; forMe: boolean; count: number; amount: string | null }
export interface AuditLine { at: string; action: string; who: string; succeeded: boolean; detail: string | null }
export type HintKind = "SameBillTwice" | "SimilarBill" | "PriceFarAbovePlan" | "ManyVisits" | "JustBelowSecondApproval" | "SplitBill" | "MayOverlap" | "DocumentDiffers" | "DocumentNotReadable" | "UnusualPattern";
export interface Hint { id: string; kind: HintKind; strength: "Notice" | "Strong"; detail: string | null; relatedClaimId: string | null; at: string; isUseful: boolean | null; note: string | null }
export interface ReadingValue {
  id: string; name: "ClinicName" | "MemberNumber" | "ServiceDate" | "Total" | "Item"; status: "Found" | "NotFound" | "Unclear"; value: string | null; code: string | null; quantity: number | null;
  page: number | null; quote: string | null; confidence: number | null; agreement: "Same" | "Differs" | "NotInDocument"; claimed: string | null; correction: string | null;
}
export type ReadingStatus = "Read" | "NothingFound" | "Unreadable" | "Locked" | "TooManyPages" | "TooLarge" | "TookTooLong";
export interface Reading { documentId: string; fileName: string; status: ReadingStatus; pages: number; usedOcr: boolean; values: ReadingValue[] }
export interface Hints { state: "Waiting" | "Running" | "Done" | "Failed" | null; hints: Hint[]; readings: Reading[]; documentsWaiting: number }
export interface Fact { id: string; kind: string; text: string; important: boolean }
export interface ClaimSummaryText {
  sentences: { text: string; facts: string[]; addedByRules: boolean }[]; facts: Fact[]; model: string | null; provider: string | null; whyBuiltIn: string | null;
  costUsd: string; milliseconds: number; at: string; isCurrent: boolean;
}
export interface SummaryStatus { state: "Waiting" | "Running" | "Done" | "Failed" | null; summary: ClaimSummaryText | null; modelIsLive: boolean }
export type Metric = "ClaimsReceived" | "ClaimsApproved" | "ClaimsRefused" | "ClaimsOpen" | "AppealsReceived" | "AmountClaimed" | "AmountPaid" | "DaysToDecision" | "PaymentsWithoutAnswer";
export type Period = "Today" | "ThisMonth" | "LastMonth" | "Last30Days" | "Last90Days" | "ThisYear" | "AllTime";
export interface Answer { understood: boolean; metric: Metric | null; period: Period | null; from: string | null; to: string | null; value: string | null; understoodByModel: boolean }
export interface Platform {
  organizations: { id: string; name: string; type: OrganizationType; status: "Active" | "Suspended"; createdAt: string; staff: number; claims: number }[];
  health: { signInsToday: number; refusedSignInsToday: number; resetsThisWeek: number; paymentsWithoutAnswer: number; documentsWaiting: number; modelCallsToday: number; modelCallsPerDay: number; modelUsdTotal: number; modelUsdLimit: number };
}

export type VerificationMethod = "CalledPublicNumber" | "MetInPerson" | "OfficialRegister" | "KnownPartner";
export type AccessRefusal = "CouldNotVerify" | "NotAnEyeCareOrInsuranceOrganization" | "AlreadyHasAccess" | "Incomplete";
export interface AccessRequest {
  id: string; type: OrganizationType; organizationName: string; city: string | null; contactName: string | null; jobTitle: string | null; email: string | null;
  state: "Waiting" | "Approved" | "Refused" | "Expired"; createdAt: string; decidedAt: string | null; verification: VerificationMethod | null; refusal: AccessRefusal | null; similarName: string | null;
}

export const rolesFor: Record<OrganizationType, Role[]> = {
  Platform: ["PlatformOperator"],
  Provider: ["ProviderAdmin", "ProviderClerk"],
  Insurer: ["InsurerAdmin", "ClaimsReviewer", "SettlementOfficer", "Auditor"],
};

/** The clinic's own notes about money that arrived, beside what insurers agreed to. */
export type MoneyPart = "WithInsurer" | "YourTurn" | "Agreed";
export type MoneyAge = "UpTo30" | "UpTo60" | "UpTo90" | "Over90";
export type MoneyDifferenceKind = "NothingArrived" | "TooLittle" | "TooMuch";
export type ReceivedWay = "BankTransfer" | "Cheque" | "Other";
export interface MoneyDifference { kind: MoneyDifferenceKind; amount: string; since: string }
export interface AnswerTime { insurer: string; answers: number; medianHours: number | null; longestHours: number | null; waiting: number }
export interface MoneyOverview {
  parts: { part: MoneyPart; claims: number; amount: string; ages: { age: MoneyAge; claims: number; amount: string }[] }[];
  differences: { kind: MoneyDifferenceKind; claims: number; amount: string }[];
  refusals: { insurer: string; reason: DecisionReason; claims: number; notPaid: string }[]; answerTimes: AnswerTime[];
}
export interface MoneyClaim {
  claimId: string; insurerId: string; insurer: string; memberNumber: string; serviceDate: string; state: ClaimState; part: MoneyPart | null; age: MoneyAge; sentOn: string;
  billed: string; agreed: string; arrived: string; open: string; difference: MoneyDifference | null;
}
export interface Received {
  id: string; insurer: string; amount: string; arrivedOn: string; way: ReceivedWay; reference: string | null; notedBy: string; notedAt: string; notMatched: string;
  takenBack: { by: string; at: string; reason: string } | null; claims: { claimId: string; memberNumber: string; amount: string }[];
}

/** Bills to insurers outside ZubeClaim. Counted on their own, and never beside a claim. */
export interface OutsideTime { insurer: string; answers: number; medianHours: number | null; longestHours: number | null; withoutDay: number }
export interface OutsideMoneyOverview {
  bills: number; amount: string; ages: { age: MoneyAge; bills: number; amount: string }[]; notBilled: number;
  differences: { kind: MoneyDifferenceKind; bills: number; amount: string }[]; refusals: { insurer: string; reason: OutsideRefusal | null; answers: number }[]; answerTimes: OutsideTime[];
}
export interface OutsideBilled { billId: string; amount: string; sentOn: string; age: MoneyAge; expected: string; arrived: string; open: string; difference: MoneyDifference | null }
export interface OutsideMoney {
  recordId: string; insurerId: string; insurer: string; patientNumber: string; serviceDate: string; state: OutsideState; named: string; bill: OutsideBilled | null;
}
export interface TakenBack { by: string; at: string; reason: string }
export interface OutsideBill { id: string; insurer: string; patientNumber: string; amount: string; sentOn: string; notedBy: string; notedAt: string; takenBack: TakenBack | null }
export interface OutsideReceived extends Omit<Received, "claims"> { bills: { billId: string; patientNumber: string; amount: string }[] }

export class ApiError extends Error {
  readonly status: number;
  constructor(status: number, message: string) {
    super(message);
    this.status = status;
  }
}

const messages: Record<number, string> = {
  400: "Please check what you entered.",
  401: "Please sign in.",
  403: "Your role does not allow this.",
  404: "Not found.",
  413: "The file is too large. The limit is 10 MB.",
  409: "This clashes with an existing record, such as overlapping dates or a name already used.",
  429: "Too many attempts. Please wait a minute.",
  503: "The service is not available right now.",
};

async function read<T>(response: Response): Promise<T> {
  const text = await response.text();
  let body: unknown;
  try { body = text ? JSON.parse(text) : undefined; } catch { body = undefined; }
  if (response.ok) return body as T;
  const problem = (body ?? {}) as { title?: string; errors?: Record<string, string[]> };
  const details = Object.values(problem.errors ?? {}).flat().join(" ");
  throw new ApiError(response.status,
    details || ([409, 422].includes(response.status) && problem.title !== "Conflict" && problem.title) || messages[response.status] || "Something went wrong.");
}

export async function get<T>(path: string): Promise<T> {
  return read<T>(await fetch(`/api/v1${path}`, { cache: "no-store" }));
}

export async function send<T = void>(method: "POST" | "PATCH" | "DELETE", path: string, body: object | File = {}, headers: Record<string, string> = {}): Promise<T> {
  // A new token each time: it changes when the signed-in person changes.
  const { token } = await get<{ token: string }>("/auth/csrf");
  return read<T>(await fetch(`/api/v1${path}`, {
    method,
    headers: { "Content-Type": body instanceof File ? "application/octet-stream" : "application/json", "X-CSRF-TOKEN": token, ...headers },
    body: body instanceof File ? body : JSON.stringify(body),
  }));
}
