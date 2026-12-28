import assert from "node:assert/strict";
import { createServer, type RequestListener } from "node:http";
import type { AddressInfo } from "node:net";
import { test } from "node:test";
import { getApiStatus } from "../lib/api-status.ts";

async function withServer(listener: RequestListener, check: (url: string) => Promise<void>) {
  const server = createServer(listener).listen(0, "127.0.0.1");
  await new Promise((resolve) => server.once("listening", resolve));
  try {
    await check(`http://127.0.0.1:${(server.address() as AddressInfo).port}`);
  } finally {
    server.closeAllConnections();
    server.close();
  }
}

function answer(status: number, body: string, headers = {}): RequestListener {
  return (_request, response) => response.writeHead(status, headers).end(body);
}

test("ready only when the API clearly says healthy", async () => {
  await withServer(answer(200, '{"status":"healthy"}'), async (url) => {
    assert.equal(await getApiStatus(url), "ready");
  });
});

const failures: [string, RequestListener][] = [
  ["database down", answer(503, '{"status":"unavailable"}')],
  ["error status with a healthy body", answer(500, '{"status":"healthy"}')],
  ["success status with another body", answer(200, '{"status":"unavailable"}')],
  ["not JSON", answer(200, "<html>healthy</html>")],
  ["empty JSON value", answer(200, "null")],
  ["redirect to another address", answer(302, "", { location: "http://127.0.0.1:9/" })],
  ["no answer in time", () => {}],
];

for (const [name, listener] of failures) {
  test(`unavailable: ${name}`, async () => {
    await withServer(listener, async (url) => {
      assert.equal(await getApiStatus(url, 300), "unavailable");
    });
  });
}

test("unavailable: API not running or address invalid", async () => {
  assert.equal(await getApiStatus("http://127.0.0.1:1"), "unavailable");
  assert.equal(await getApiStatus("not an address"), "unavailable");
});
