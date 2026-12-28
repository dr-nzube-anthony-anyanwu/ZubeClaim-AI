import assert from "node:assert/strict";
import { test } from "node:test";
import { contentSecurityPolicy, fixedSecurityHeaders } from "../lib/security-headers.ts";

function directive(policy: string, name: string): string[] {
  const found = policy.split("; ").find((part) => part.startsWith(`${name} `));
  assert.ok(found, `${name} is missing`);
  return found.split(" ").slice(1);
}

test("production policy allows only nonce-marked scripts and styles", () => {
  const policy = contentSecurityPolicy("abc123", false);
  assert.ok(directive(policy, "script-src").includes("'nonce-abc123'"));
  assert.ok(directive(policy, "style-src").includes("'nonce-abc123'"));
  assert.doesNotMatch(policy, /unsafe-inline|unsafe-eval|https?:|\*/);
});

test("policy blocks framing, plugins and base address changes", () => {
  const policy = contentSecurityPolicy("abc123", false);
  for (const name of ["frame-ancestors", "object-src", "base-uri"]) {
    assert.deepEqual(directive(policy, name), ["'none'"]);
  }
});

test("development exceptions stay out of production", () => {
  assert.match(contentSecurityPolicy("n", true), /unsafe-eval/);
  assert.doesNotMatch(contentSecurityPolicy("n", false), /unsafe-eval/);
});

test("fixed headers have the expected safe values", () => {
  assert.equal(fixedSecurityHeaders["X-Content-Type-Options"], "nosniff");
  assert.equal(fixedSecurityHeaders["X-Frame-Options"], "DENY");
  assert.equal(fixedSecurityHeaders["Referrer-Policy"], "no-referrer");
});
