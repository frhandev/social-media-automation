import { isMediaMimeType } from "../api/media-types";
import {
  validateWorkspaceSettingsTarget,
  WORKSPACE_ID_HEADER,
} from "../api/workspace-types";

import { currentUserUrl, selectSessionCookies } from "./session-check";

type MediaContentRequest = {
  workspaceId: string;
  mediaId: string;
  cookies: readonly { name: string; value: string }[];
  origin: string;
  range: string | null;
  signal?: AbortSignal;
};

function responseHeaders(): Headers {
  return new Headers({
    "Cache-Control": "private, no-store",
    "X-Content-Type-Options": "nosniff",
    "Cross-Origin-Resource-Policy": "same-origin",
  });
}

function failure(status: number): Response {
  return new Response(null, {
    status,
    headers: responseHeaders(),
  });
}

export async function proxyMediaContent(
  input: MediaContentRequest,
  request: typeof fetch = fetch,
): Promise<Response> {
  try {
    validateWorkspaceSettingsTarget(input.workspaceId);
    validateWorkspaceSettingsTarget(input.mediaId);
  } catch {
    return failure(400);
  }

  const cookie = selectSessionCookies(input.cookies);

  if (!cookie) {
    return failure(401);
  }

  if (input.range && !/^bytes=(?:\d+-\d*|-\d+)$/.test(input.range)) {
    return failure(400);
  }

  try {
    const origin = currentUserUrl(input.origin);

    const url = new URL(`/api/v1/media/${input.mediaId}/content`, origin);

    const headers = new Headers({
      Cookie: cookie,
      [WORKSPACE_ID_HEADER]: input.workspaceId,
      "Accept-Encoding": "identity",
    });

    if (input.range) {
      headers.set("Range", input.range);
    }

    const upstream = await request(url, {
      method: "GET",
      headers,
      cache: "no-store",
      redirect: "error",
      signal: input.signal,
    });

    if (upstream.status === 416) {
      const resultHeaders = responseHeaders();

      const contentRange = upstream.headers.get("Content-Range");

      if (contentRange) {
        resultHeaders.set("Content-Range", contentRange);
      }

      await upstream.body?.cancel().catch(() => {});

      return new Response(null, {
        status: 416,
        headers: resultHeaders,
      });
    }

    if (![200, 206].includes(upstream.status)) {
      await upstream.body?.cancel().catch(() => {});

      const status = [400, 401, 403, 404, 429].includes(upstream.status)
        ? upstream.status
        : 502;

      return failure(status);
    }

    const mime = upstream.headers
      .get("Content-Type")
      ?.split(";")[0]
      .trim()
      .toLowerCase();

    const encoding = upstream.headers.get("Content-Encoding");

    const contentRange = upstream.headers.get("Content-Range");

    if (
      !isMediaMimeType(mime) ||
      !upstream.body ||
      (encoding && encoding.toLowerCase() !== "identity") ||
      (upstream.status === 206 && !contentRange)
    ) {
      await upstream.body?.cancel().catch(() => {});

      return failure(502);
    }

    const resultHeaders = responseHeaders();

    resultHeaders.set("Content-Type", mime);

    for (const name of ["Content-Length", "Content-Range", "Accept-Ranges"]) {
      const value = upstream.headers.get(name);

      if (value !== null) {
        resultHeaders.set(name, value);
      }
    }

    return new Response(upstream.body, {
      status: upstream.status,
      headers: resultHeaders,
    });
  } catch {
    return failure(502);
  }
}
