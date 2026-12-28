export type ApiStatus = "ready" | "unavailable";

const defaultApiUrl = "http://127.0.0.1:8071";

/**
 * Asks the API whether it is ready. This runs only on the web server.
 * Anything other than a clear "healthy" counts as unavailable, so the page never shows false success.
 */
export async function getApiStatus(
  apiUrl: string = process.env.ZUBECLAIM_API_URL ?? defaultApiUrl,
  timeoutMs = 5000,
): Promise<ApiStatus> {
  try {
    const response = await fetch(new URL("/health/ready", apiUrl), {
      cache: "no-store",
      redirect: "error",
      signal: AbortSignal.timeout(timeoutMs),
    });
    if (!response.ok) return "unavailable";
    const body: unknown = await response.json();
    return typeof body === "object" && body !== null && "status" in body && body.status === "healthy"
      ? "ready"
      : "unavailable";
  } catch {
    return "unavailable";
  }
}
