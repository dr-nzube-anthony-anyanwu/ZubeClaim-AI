import { NextResponse, type NextRequest } from "next/server";
import { contentSecurityPolicy, fixedSecurityHeaders } from "./lib/security-headers";

/**
 * Adds security headers to every response. It makes no access decisions:
 * the API alone decides who may see what.
 */
export function proxy(request: NextRequest) {
  const nonce = Buffer.from(crypto.getRandomValues(new Uint8Array(16))).toString("base64");
  const policy = contentSecurityPolicy(nonce, process.env.NODE_ENV === "development");

  // Next.js reads the policy from the request to put the nonce on its own scripts.
  const headers = new Headers(request.headers);
  headers.set("x-nonce", nonce);
  headers.set("Content-Security-Policy", policy);

  const response = NextResponse.next({ request: { headers } });
  response.headers.set("Content-Security-Policy", policy);
  for (const [name, value] of Object.entries(fixedSecurityHeaders)) {
    response.headers.set(name, value);
  }
  return response;
}
