/** Talks to the API from the browser. The sign-in cookie is invisible to this code. */
export type Role = "PlatformOperator" | "ProviderAdmin" | "ProviderClerk" | "InsurerAdmin" | "ClaimsReviewer" | "SettlementOfficer" | "Auditor";
export type OrganizationType = "Platform" | "Provider" | "Insurer";
export interface Membership { organizationId: string; organizationName: string; type: OrganizationType; role: Role }
export interface Me {
  displayName: string; email: string; twoStepsEnabled: boolean; mustSetUpTwoSteps: boolean;
  organization: { id: string; type: OrganizationType; role: Role } | null; memberships: Membership[];
}
export interface Staff { id: string; displayName: string; email: string; role: Role; status: "Active" | "Suspended" }
export interface Organization { id: string; type: OrganizationType; status: string; displayName: string }
export interface InsuredMember { id: string; memberNumber: string; displayName: string }
export interface Partner { id: string; name: string }
export interface Contract { id: string; partnerId: string; partnerName: string; startsOn: string; endsOn: string | null }
export interface PlanService { id: string; code: string; description: string; isCovered: boolean; price: string; memberPercent: number; waitingDays: number }
export interface PlanVersion { id: string; number: number; status: "Draft" | "Published"; startsOn: string; endsOn: string; annualLimit: string; services: PlanService[] }
export interface Plan { id: string; name: string; versions: PlanVersion[] }
export interface Enrollment { id: string; memberId: string; planName: string; versionNumber: number; startsOn: string; endsOn: string }
export interface Eligibility {
  outcome: "Covered" | "NotCovered" | "Unknown"; planName: string | null; memberShare: string | null; validUntil: string;
  reason: "None" | "NotConfirmed" | "NoContractOnDate" | "NotEnrolledOnDate" | "PlanNotEffective" | "ServiceNotListed" | "ServiceNotCovered" | "WaitingPeriod";
}

export const rolesFor: Record<OrganizationType, Role[]> = {
  Platform: ["PlatformOperator"],
  Provider: ["ProviderAdmin", "ProviderClerk"],
  Insurer: ["InsurerAdmin", "ClaimsReviewer", "SettlementOfficer", "Auditor"],
};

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
    details || (response.status === 422 && problem.title) || messages[response.status] || "Something went wrong.");
}

export async function get<T>(path: string): Promise<T> {
  return read<T>(await fetch(`/api/v1${path}`, { cache: "no-store" }));
}

export async function send<T = void>(method: "POST" | "PATCH" | "DELETE", path: string, body: object = {}): Promise<T> {
  // A new token each time: it changes when the signed-in person changes.
  const { token } = await get<{ token: string }>("/auth/csrf");
  return read<T>(await fetch(`/api/v1${path}`, {
    method,
    headers: { "Content-Type": "application/json", "X-CSRF-TOKEN": token },
    body: JSON.stringify(body),
  }));
}
