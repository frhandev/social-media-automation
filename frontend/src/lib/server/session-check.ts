import { parseUserResponse } from "../api/auth-types";

export type ServerSession =
  | { status: "authenticated"; userId: string }
  | { status: "anonymous" | "unavailable" };

type Cookie = { name: string; value: string };
const names = ["socialflow-dev", "__Host-socialflow"];
const allowedName = /^(?:socialflow-dev|__Host-socialflow)(?:C[1-9]\d*)?$/;

// Forward only Identity ticket cookies, including ASP.NET Core chunks.
export function selectSessionCookies(cookies: readonly Cookie[]): string | null {
  const selected = cookies.filter(({ name }) => allowedName.exec(name)?.[0] === name);
  if (!selected.some(({ name }) => names.includes(name))) return null;
  if (new Set(selected.map(({ name }) => name)).size !== selected.length) return null;
  if (selected.some(({ value }) => !value || /[^A-Za-z0-9._~-]/.test(value))) return null;
  return selected.map(({ name, value }) => `${name}=${value}`).join("; ");
}

export function currentUserUrl(origin: string): string {
  const url = new URL(origin);
  if (
    !["http:", "https:"].includes(url.protocol) ||
    url.username || url.password || url.pathname !== "/" || url.search || url.hash
  ) {
    throw new Error("Invalid backend origin.");
  }
  return new URL("/api/v1/auth/me", url.origin).href;
}

export async function checkServerSession(
  cookies: readonly Cookie[],
  backendOrigin: string,
  request: typeof fetch = fetch,
  timeoutMs = 8_000,
): Promise<ServerSession> {
  const cookie = selectSessionCookies(cookies);
  if (!cookie) return { status: "anonymous" };
  const controller = new AbortController();
  let timer: ReturnType<typeof setTimeout> | undefined;
  try {
    const url = currentUserUrl(backendOrigin);
    const timeout = new Promise<ServerSession>((resolve) => {
      timer = setTimeout(() => {
        controller.abort();
        resolve({ status: "unavailable" });
      }, timeoutMs);
    });
    const verification = (async (): Promise<ServerSession> => {
      const response = await request(url, {
        method: "GET",
        headers: { Cookie: cookie, Accept: "application/json" },
        cache: "no-store",
        redirect: "error",
        signal: controller.signal,
      });
      if (response.status === 401) return { status: "anonymous" };
      if (response.status !== 200) return { status: "unavailable" };
      const contentType = (response.headers.get("content-type") ?? "")
        .split(";")[0].trim().toLowerCase();
      if (contentType !== "application/json") return { status: "unavailable" };
      const user = parseUserResponse(await response.json(), 200);
      if (!user.fullName.trim() || !user.email.trim() ||
          user.id === "00000000-0000-0000-0000-000000000000") {
        return { status: "unavailable" };
      }
      return { status: "authenticated", userId: user.id };
    })();
    return await Promise.race([verification, timeout]);
  } catch {
    // Never expose cookie values, response bodies or transport diagnostics.
    return { status: "unavailable" };
  } finally {
    clearTimeout(timer);
  }
}
