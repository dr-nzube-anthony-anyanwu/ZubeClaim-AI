import assert from "node:assert/strict";
import { test } from "node:test";
import { newestOnly } from "../lib/newest-only.ts";

const later = <T>(value: T, ms: number) => new Promise<T>((resolve) => setTimeout(() => resolve(value), ms));

test("an older answer that arrives late does not replace the newer one", async () => {
  const ask = newestOnly();
  const seen: string[] = [];
  ask(later("old", 30), (v) => seen.push(v), () => seen.push("problem"));
  ask(later("new", 5), (v) => seen.push(v), () => seen.push("problem"));
  await later(0, 60);
  assert.deepEqual(seen, ["new"]);
});

test("an older problem is ignored too, and the newest problem is told", async () => {
  const ask = newestOnly();
  const seen: string[] = [];
  ask(later(0, 20).then(() => { throw new Error("old"); }), () => seen.push("answer"), (e) => seen.push((e as Error).message));
  ask(later(0, 5).then(() => { throw new Error("new"); }), () => seen.push("answer"), (e) => seen.push((e as Error).message));
  await later(0, 50);
  assert.deepEqual(seen, ["new"]);
});
