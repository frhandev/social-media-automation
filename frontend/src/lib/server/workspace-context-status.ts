import { parseWorkspaceContextResponse } from "../api/workspace-types";

import { currentUserUrl, selectSessionCookies } from "./session-check";

export type WorkspaceContextStatus =
  | "ready"
  | "unselected"
  | "anonymous"
  | "unavailable";

export async function checkServerWorkspaceContext(
  cookies: Parameters<typeof selectSessionCookies>[0],
  backendOrigin: string,
  request: typeof fetch = fetch,
  timeoutMs = 8_000,
): Promise<WorkspaceContextStatus> {
  const cookie = selectSessionCookies(cookies);

  if (!cookie) {
    return "anonymous";
  }

  const controller = new AbortController();

  let timer: ReturnType<typeof setTimeout> | undefined;

  try {
    const url = new URL(
      "/api/v1/workspaces/context",
      currentUserUrl(backendOrigin),
    ).href;

    const timeout = new Promise<WorkspaceContextStatus>((resolve) => {
      timer = setTimeout(() => {
        controller.abort();

        resolve("unavailable");
      }, timeoutMs);
    });

    const verification = (async (): Promise<WorkspaceContextStatus> => {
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

      const context = parseWorkspaceContextResponse(
        await response.json(),
        response.status,
      );

      return context.activeWorkspace === null ? "unselected" : "ready";
    })();

    return await Promise.race([verification, timeout]);
  } catch {
    return "unavailable";
  } finally {
    clearTimeout(timer);
  }
}
