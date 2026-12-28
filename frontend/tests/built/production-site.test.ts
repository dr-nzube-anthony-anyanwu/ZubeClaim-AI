// Runs against the real production build. Run "npm run build" first.
import assert from "node:assert/strict";
import { spawn, type ChildProcess } from "node:child_process";
import { readdirSync, readFileSync } from "node:fs";
import { createServer, type AddressInfo } from "node:net";
import { join } from "node:path";
import { after, before, test } from "node:test";

const marker = "canary-server-only-value";
let site: ChildProcess;
let address: string;

async function freePort(): Promise<number> {
  const server = createServer().listen(0, "127.0.0.1");
  await new Promise((resolve) => server.once("listening", resolve));
  const { port } = server.address() as AddressInfo;
  await new Promise((resolve) => server.close(resolve));
  return port;
}

before(async () => {
  const port = await freePort();
  address = `http://127.0.0.1:${port}`;
  site = spawn(process.execPath,
    ["node_modules/next/dist/bin/next", "start", "--hostname", "127.0.0.1", "--port", String(port)],
    { env: { ...process.env, ZUBECLAIM_API_URL: `http://127.0.0.1:1/${marker}` }, stdio: "ignore" });
  for (let attempt = 0; attempt < 100; attempt++) {
    assert.equal(site.exitCode, null, "the site stopped during startup");
    try {
      await fetch(address);
      return;
    } catch {
      await new Promise((resolve) => setTimeout(resolve, 200));
    }
  }
  assert.fail("the site did not start");
});

after(() => { site.kill(); });

function nonceFrom(response: Response): string {
  const nonce = /script-src [^;]*'nonce-([^']+)'/.exec(response.headers.get("content-security-policy") ?? "")?.[1];
  assert.ok(nonce, "the policy has no nonce");
  return nonce;
}

for (const [path, status] of [["/", 200], ["/missing-page", 404]] as const) {
  test(`${path} has the security headers and marks every script with the nonce`, async () => {
    const response = await fetch(address + path);
    const html = await response.text();
    const nonce = nonceFrom(response);

    assert.equal(response.status, status);
    assert.doesNotMatch(response.headers.get("content-security-policy")!, /unsafe-/);
    assert.equal(response.headers.get("x-content-type-options"), "nosniff");
    assert.equal(response.headers.get("x-frame-options"), "DENY");
    assert.equal(response.headers.get("x-powered-by"), null);

    const scripts = html.match(/<script\b[^>]*>/g) ?? [];
    assert.ok(scripts.length > 0, "expected scripts on the page");
    for (const script of scripts) assert.ok(script.includes(`nonce="${nonce}"`), script);
    assert.doesNotMatch(html, /<[^>]+\sstyle=/, "inline styles would be blocked");
  });
}

test("each page load gets a different nonce", async () => {
  const nonces = await Promise.all([1, 2, 3].map(async () => nonceFrom(await fetch(address))));
  assert.equal(new Set(nonces).size, 3);
});

test("the page says the API is unavailable when it is down", async () => {
  const html = await (await fetch(address)).text();
  assert.match(html, /API or database is unavailable/);
  assert.doesNotMatch(html, /API and database are ready/);
});

test("server-only settings never reach the browser", async () => {
  const html = await (await fetch(address)).text();
  assert.ok(!html.includes(marker));

  const files = readdirSync(".next/static", { recursive: true, withFileTypes: true }).filter((file) => file.isFile());
  assert.ok(files.length > 0, "no built browser files found");
  for (const file of files) {
    const text = readFileSync(join(file.parentPath, file.name), "utf8");
    for (const word of ["ZUBECLAIM_", "127.0.0.1:8071", "/health/ready"]) {
      assert.ok(!text.includes(word), `${file.name} contains ${word}`);
    }
  }
});
