"use client";

import { useCallback, useEffect, useState } from "react";
import { newestOnly } from "../lib/newest-only";
import { get } from "../lib/api-client";
import { Loading } from "./app-frame";
import { Icon } from "./icons";

export function useList<T>(path: string) {
  const [items, setItems] = useState<T[] | null>(null);
  const [problem, setProblem] = useState<string | null>(null);
  const [ask] = useState(newestOnly);
  const load = useCallback(() => {
    ask(get<T[]>(path), (found) => { setItems(found); setProblem(null); }, (error) => setProblem(error instanceof Error ? error.message : "Something went wrong."));
  }, [path, ask]);
  useEffect(load, [load]);
  return { items, problem, load };
}

export function State({ items, problem, empty = "Nothing here yet." }:
  { items: unknown[] | null; problem: string | null; empty?: string }) {
  if (problem) return <p role="alert" className="problem">{problem}</p>;
  if (!items) return <Loading />;
  return items.length === 0 ? <p className="nothing"><Icon name="check" />{empty}</p> : null;
}
