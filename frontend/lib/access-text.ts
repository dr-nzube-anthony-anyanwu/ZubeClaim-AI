import type { AccessRefusal, AccessRequest, VerificationMethod } from "./api-client";

export const verificationText: Record<VerificationMethod, string> = {
  CalledPublicNumber: "Called a publicly listed number",
  MetInPerson: "Met in person",
  OfficialRegister: "Found in an official register and contacted there",
  KnownPartner: "Already a known partner",
};
export const refusalText: Record<AccessRefusal, string> = {
  CouldNotVerify: "Could not be verified",
  NotAnEyeCareOrInsuranceOrganization: "Not an eye care or insurance organization",
  AlreadyHasAccess: "Already has access",
  Incomplete: "Incomplete or unclear",
};
/** Said honestly: in each of these cases nothing was stored. */
export const requestProblem: Record<number, string> = {
  404: "Requests are closed at the moment. Nothing was sent.",
  429: "Too many requests from here. Nothing was sent. Please try again in an hour.",
  503: "We cannot take new requests right now. Nothing was sent. Please try again later.",
};

export function answerText(request: AccessRequest): string {
  if (request.state === "Approved") return `Approved. ${request.verification ? verificationText[request.verification] : ""}`.trim();
  if (request.state === "Refused") return `Refused. ${request.refusal ? refusalText[request.refusal] : ""}`.trim();
  return request.state === "Expired" ? "Not answered within 30 days" : "Waiting";
}
