// Runs the real production website, over HTTPS, in front of a stand-in API. Run "npm run build" first.
import assert from "node:assert/strict";
import { execFileSync, spawn, type ChildProcess } from "node:child_process";
import { mkdtempSync, readdirSync, readFileSync, rmSync } from "node:fs";
import { createServer as createApi, type IncomingHttpHeaders, type Server } from "node:http";
import { request, type RequestOptions } from "node:https";
import { createServer, type AddressInfo } from "node:net";
import { tmpdir } from "node:os";
import { join } from "node:path";
import { after, before, test } from "node:test";

const folder = mkdtempSync(join(tmpdir(), "zubeclaim-web-"));
let site: ChildProcess;
let api: Server;
let apiIsHealthy = false;
let port: number;
let certificate: Buffer;
const received: { method?: string; url?: string; headers: IncomingHttpHeaders; body: string }[] = [];

interface Answer { status: number; headers: IncomingHttpHeaders; text: string }

function visit(path: string, options: RequestOptions = {}, body = ""): Promise<Answer> {
  return new Promise((resolve, reject) => {
    const call = request({ host: "127.0.0.1", servername: "localhost", port, path, ca: certificate, ...options }, (response) => {
      let text = "";
      response.setEncoding("utf8").on("data", (part) => { text += part; });
      response.on("end", () => resolve({ status: response.statusCode!, headers: response.headers, text }));
    });
    call.on("error", reject).end(body);
  });
}

async function freePort(): Promise<number> {
  const server = createServer().listen(0, "127.0.0.1");
  await new Promise((resolve) => server.once("listening", resolve));
  const free = (server.address() as AddressInfo).port;
  await new Promise((resolve) => server.close(resolve));
  return free;
}

before(async () => {
  execFileSync("../scripts/setup-local-https.sh", { env: { ...process.env, ZUBECLAIM_SECRETS_DIR: folder }, stdio: "ignore" });
  certificate = readFileSync(join(folder, "localhost.crt"));
  api = createApi((incoming, response) => {
    let body = "";
    incoming.on("data", (part) => { body += part; }).on("end", () => {
      received.push({ method: incoming.method, url: incoming.url, headers: incoming.headers, body });
      const ready = incoming.url === "/health/ready";
      response.writeHead(ready && !apiIsHealthy ? 503 : 200, { "content-type": "application/json", "set-cookie": ["a=1; Secure", "b=2; Secure"] });
      response.end(ready ? `{"status":"${apiIsHealthy ? "healthy" : "unavailable"}"}` : '{"from":"api"}');
    });
  }).listen(0, "127.0.0.1");
  await new Promise((resolve) => api.once("listening", resolve));
  port = await freePort();
  site = spawn(process.execPath, ["server.mjs", "--hostname", "127.0.0.1", "--port", String(port)], {
    env: { ...process.env, ZUBECLAIM_SECRETS_DIR: folder, ZUBECLAIM_API_URL: `http://127.0.0.1:${(api.address() as AddressInfo).port}` },
    stdio: "ignore",
  });
  for (let attempt = 0; attempt < 100; attempt++) {
    assert.equal(site.exitCode, null, "the site stopped during startup");
    try {
      await visit("/");
      return;
    } catch {
      await new Promise((resolve) => setTimeout(resolve, 200));
    }
  }
  assert.fail("the site did not start");
});

after(() => {
  site.kill();
  api.close();
  rmSync(folder, { recursive: true });
});

function nonceFrom(answer: Answer): string {
  const nonce = /script-src [^;]*'nonce-([^']+)'/.exec(String(answer.headers["content-security-policy"]))?.[1];
  assert.ok(nonce, "the policy has no nonce");
  return nonce;
}

for (const [path, status] of [["/", 200], ["/sign-in", 200], ["/invitation", 200], ["/account", 200], ["/coverage", 200], ["/reset", 200], ["/claims", 200], ["/payments", 200], ["/home", 200], ["/my", 200], ["/my/claims/00000000-0000-7000-8000-000000000000", 200], ["/my/children/00000000-0000-7000-8000-000000000000", 200], ["/my/children/00000000-0000-7000-8000-000000000000/claims/00000000-0000-7000-8000-000000000000", 200], ["/work", 200], ["/outside", 200], ["/outside/new", 200], ["/outside/00000000-0000-7000-8000-000000000000", 200], ["/audit", 200], ["/platform", 200], ["/questions", 200], ["/claims/00000000-0000-7000-8000-000000000000", 200], ["/create-account", 200], ["/create-account/request", 200], ["/create-account/request?for=insurer", 200], ["/solutions/clinics", 200], ["/solutions/insurers", 200], ["/solutions/members", 200], ["/solutions/constructor", 404], ["/security", 200], ["/privacy", 200], ["/terms", 200], ["/accessibility", 200], ["/missing-page", 404]] as const) {
  test(`${path} has the security headers and marks every script with the nonce`, async () => {
    const answer = await visit(path);
    const nonce = nonceFrom(answer);
    assert.equal(answer.status, status);
    assert.doesNotMatch(String(answer.headers["content-security-policy"]), /unsafe-/);
    assert.equal(answer.headers["x-content-type-options"], "nosniff");
    assert.equal(answer.headers["x-frame-options"], "DENY");
    assert.equal(answer.headers["x-powered-by"], undefined);
    const scripts = answer.text.match(/<script\b[^>]*>/g) ?? [];
    assert.ok(scripts.length > 0, "expected scripts on the page");
    for (const script of scripts) assert.ok(script.includes(`nonce="${nonce}"`), script);
    assert.doesNotMatch(answer.text, /<[^>]+\sstyle=/, "inline styles would be blocked");
  });
}

test("each page load gets a different nonce", async () => {
  const nonces = await Promise.all([1, 2, 3].map(async () => nonceFrom(await visit("/"))));
  assert.equal(new Set(nonces).size, 3);
});

test("the sign-in page reports the real API state, and the home page keeps it to itself", async () => {
  apiIsHealthy = false;
  assert.match((await visit("/sign-in")).text, /Service not available/);
  assert.ok(!/API (and|or) database|Service (not )?available/.test((await visit("/")).text), "the home page shows system status");
  apiIsHealthy = true;
  assert.match((await visit("/sign-in")).text, /Service available/);
});

test("API requests are passed on, but forged origin information is replaced", async () => {
  const answer = await visit("/api/v1/example?x=1", {
    method: "POST",
    headers: {
      cookie: "session=abc", "x-csrf-token": "token", "content-type": "application/json",
      "x-forwarded-for": "203.0.113.9", "x-forwarded-proto": "http", "x-forwarded-host": "attacker.example",
      forwarded: "for=203.0.113.9", "x-real-ip": "203.0.113.9",
    },
  }, '{"a":1}');
  const seen = received.at(-1)!;
  assert.equal(answer.text, '{"from":"api"}');
  assert.deepEqual(answer.headers["set-cookie"], ["a=1; Secure", "b=2; Secure"]);
  assert.equal(`${seen.method} ${seen.url} ${seen.body}`, 'POST /api/v1/example?x=1 {"a":1}');
  assert.equal(seen.headers.cookie, "session=abc");
  assert.equal(seen.headers["x-csrf-token"], "token");
  assert.equal(seen.headers["x-forwarded-for"], "127.0.0.1");
  assert.equal(seen.headers["x-forwarded-proto"], "https");
  for (const name of ["x-forwarded-host", "forwarded", "x-real-ip"]) assert.equal(seen.headers[name], undefined);
});

test("only the API path is passed on", async () => {
  const count = received.length;
  for (const path of ["/health/ready", "/apiary", "//127.0.0.1/api/v1/me"]) await visit(path);
  assert.equal(received.length, count);
});

test("another host name is refused", async () => {
  for (const host of ["attacker.example", `attacker.example:${port}`, "localhost"]) {
    assert.equal((await visit("/", { headers: { host } })).status, 400);
    assert.equal((await visit("/api/v1/me", { headers: { host } })).status, 400);
  }
});

test("old TLS versions are refused", async () => {
  await assert.rejects(visit("/", { minVersion: "TLSv1.1", maxVersion: "TLSv1.1" }));
});

test("server-only settings never reach the browser", async () => {
  assert.ok(!(await visit("/")).text.includes(String((api.address() as AddressInfo).port)));
  const files = readdirSync(".next/static", { recursive: true, withFileTypes: true }).filter((file) => file.isFile());
  assert.ok(files.length > 0, "no built browser files found");
  for (const file of files) {
    const text = readFileSync(join(file.parentPath, file.name), "utf8");
    for (const word of ["ZUBECLAIM_", "127.0.0.1:8071", "/health/ready", "openrouter", "sk-or-"]) {
      assert.ok(!text.includes(word), `${file.name} contains ${word}`);
    }
  }
});

test("a stopped API gives a clear, empty-handed answer", async () => {
  await new Promise((resolve) => { api.close(resolve); api.closeAllConnections(); });
  const answer = await visit("/api/v1/me");
  assert.equal(answer.status, 503);
  assert.equal(answer.text, '{"title":"Service unavailable","status":503}');
});
