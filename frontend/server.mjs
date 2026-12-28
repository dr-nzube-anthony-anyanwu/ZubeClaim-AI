// The website's front door. It serves pages over HTTPS and passes /api requests to the ZubeClaim API, so the
// browser only ever talks to one address (ADR-009). It makes no access decisions.
import { readFileSync } from "node:fs";
import { request as callApi } from "node:http";
import { createServer } from "node:https";
import { homedir } from "node:os";
import { join } from "node:path";
import { parseArgs } from "node:util";
import next from "next";

const { values } = parseArgs({
  options: { dev: { type: "boolean", default: false }, hostname: { type: "string" }, port: { type: "string" } },
});
const hostname = values.hostname;
const port = Number(values.port);
const api = new URL(process.env.ZUBECLAIM_API_URL ?? "http://127.0.0.1:8071");
const secrets = process.env.ZUBECLAIM_SECRETS_DIR ?? join(homedir(), ".config", "zubeclaim-ai");
const allowedHosts = new Set([`localhost:${port}`, `127.0.0.1:${port}`]);

let certificate;
try {
  certificate = { key: readFileSync(join(secrets, "localhost.key")), cert: readFileSync(join(secrets, "localhost.crt")) };
} catch {
  console.error("The local HTTPS certificate is missing. Run scripts/setup-local-https.sh.");
  process.exit(1);
}

// These describe one connection only, or are set again below. The caller's versions are never trusted.
const dropped = new Set([
  "connection", "keep-alive", "proxy-authenticate", "proxy-authorization", "te", "trailer", "transfer-encoding", "upgrade",
  "host", "forwarded", "x-forwarded-for", "x-forwarded-host", "x-forwarded-proto", "x-real-ip",
]);

function passToApi(request, response) {
  const headers = Object.fromEntries(Object.entries(request.headers).filter(([name]) => !dropped.has(name)));
  headers.host = api.host;
  headers["x-forwarded-for"] = request.socket.remoteAddress;
  headers["x-forwarded-proto"] = "https";

  const forwarded = callApi(
    { hostname: api.hostname, port: api.port, path: request.url, method: request.method, headers, timeout: 15_000 },
    (answer) => {
      const answerHeaders = Object.fromEntries(Object.entries(answer.headers).filter(([name]) => !dropped.has(name)));
      response.writeHead(answer.statusCode, answerHeaders);
      answer.pipe(response);
    },
  );
  forwarded.on("timeout", () => forwarded.destroy(new Error("timeout")));
  forwarded.on("error", () => {
    if (response.headersSent) {
      response.destroy();
    } else {
      response.writeHead(503, { "content-type": "application/problem+json", "cache-control": "no-store" });
      response.end('{"title":"Service unavailable","status":503}');
    }
  });
  response.on("close", () => forwarded.destroy());
  request.pipe(forwarded);
}

const app = next({ dev: values.dev, hostname, port });
await app.prepare();
const showPage = app.getRequestHandler();

const server = createServer({ ...certificate, minVersion: "TLSv1.2" }, (request, response) => {
  if (!allowedHosts.has(request.headers.host)) {
    response.writeHead(400).end(); // another name pointing here could be an attack on the browser
  } else if (request.url.startsWith("/api/")) {
    passToApi(request, response);
  } else {
    showPage(request, response);
  }
});
if (values.dev) server.on("upgrade", app.getUpgradeHandler()); // live reload while developing
server.listen(port, hostname, () => console.log(`Website ready on https://localhost:${port}`));
