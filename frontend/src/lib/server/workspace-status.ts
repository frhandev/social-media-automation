import { isRecord } from "../api/types";

import { currentUserUrl, selectSessionCookies } from "./session-check";

export type WorkspaceStatus = "ready" | "empty" | "anonymous" | "unavailable";

export const WORKSPACE_CREATION_PATH = "/workspaces/new";

export function workspaceRedirect(status: WorkspaceStatus): string | null {
  switch (status) {
    case "ready":
      return null;

    case "empty":
      return WORKSPACE_CREATION_PATH;

    case "anonymous":
      return "/login";

    case "unavailable":
      return "/session-unavailable";
  }
}

export async function checkServerWorkspaceStatus(
  cookies: Parameters<typeof selectSessionCookies>[0],
  backendOrigin: string,
  request: typeof fetch = fetch,
  timeoutMs = 8_000,
): Promise<WorkspaceStatus> {
  const cookie = selectSessionCookies(cookies);

  if (!cookie) {
    return "anonymous";
  }

  const controller = new AbortController();

  let timer: ReturnType<typeof setTimeout> | undefined;

  try {
    // Reuse the existing validated backend origin.
    const url = new URL(
      "/api/v1/workspaces/status",
      currentUserUrl(backendOrigin),
    ).href;

    const timeout = new Promise<WorkspaceStatus>((resolve) => {
      timer = setTimeout(() => {
        controller.abort();

        resolve("unavailable");
      }, timeoutMs);
    });

    const verification = (async (): Promise<WorkspaceStatus> => {
      const response = await request(url, {
        method: "GET",
        headers: {
          Cookie: cookie,
          Accept: "application/json",
        },
        cache: "no-store",
        redirect: "error",
        signal: controller.signal,
      });

      if (response.status === 401) {
        return "anonymous";
      }

      if (response.status !== 200) {
        return "unavailable";
      }

      const contentType = (response.headers.get("content-type") ?? "")
        .split(";")[0]
        .trim()
        .toLowerCase();

      if (contentType !== "application/json") {
        return "unavailable";
      }

      const data: unknown = await response.json();

      if (!isRecord(data) || typeof data.hasWorkspace !== "boolean") {
        return "unavailable";
      }

      return data.hasWorkspace ? "ready" : "empty";
    })();

    return await Promise.race([verification, timeout]);
  } catch {
    return "unavailable";
  } finally {
    clearTimeout(timer);
  }
}
