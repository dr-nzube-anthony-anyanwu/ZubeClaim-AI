"use client";

import { useCallback, useEffect, useState } from "react";
import { get } from "../lib/api-client";
import { Loading } from "./app-frame";
import { Icon } from "./icons";

export function useList<T>(path: string) {
  const [items, setItems] = useState<T[] | null>(null);
  const [problem, setProblem] = useState<string | null>(null);
  const load = useCallback(() => {
    get<T[]>(path).then(setItems, (error: unknown) => setProblem(error instanceof Error ? error.message : "Something went wrong."));
  }, [path]);
  useEffect(load, [load]);
  return { items, problem, load };
}

export function State({ items, problem, empty = "Nothing here yet." }:
  { items: unknown[] | null; problem: string | null; empty?: string }) {
  if (problem) return <p role="alert" className="problem">{problem}</p>;
  if (!items) return <Loading />;
  return items.length === 0 ? <p className="nothing"><Icon name="check" />{empty}</p> : null;
}
