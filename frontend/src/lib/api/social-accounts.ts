import { ApiError } from "./ApiError";
import { apiClient } from "./client";
import { getCsrfToken } from "./csrf";
import { isRecord } from "./types";

import {
  YOUTUBE_OAUTH_RETURN_PATH,
  type SocialAccountResponse,
} from "../../types/platform/YouTubeOAuth";

const UUID_PATTERN =
  /^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/i;

const EMPTY_UUID = "00000000-0000-0000-0000-000000000000";

function validateWorkspaceId(workspaceId: string): void {
  if (
    typeof workspaceId !== "string" ||
    !UUID_PATTERN.test(workspaceId) ||
    workspaceId === EMPTY_UUID
  ) {
    throw new ApiError("Invalid workspace identifier.", 400);
  }
}

function parseAccount(value: unknown): SocialAccountResponse {
  if (
    !isRecord(value) ||
    typeof value.id !== "string" ||
    !UUID_PATTERN.test(value.id) ||
    value.id === EMPTY_UUID ||
    value.platform !== "youtube" ||
    typeof value.displayName !== "string" ||
    !value.displayName.trim() ||
    value.displayName.length > 256 ||
    typeof value.providerAccountId !== "string" ||
    !/^UC[A-Za-z0-9_-]{1,126}$/.test(value.providerAccountId) ||
    (value.status !== "connected" &&
      value.status !== "expired" &&
      value.status !== "error") ||
    !Array.isArray(value.scopes) ||
    !value.scopes.every(
      (scope) => typeof scope === "string" && scope.length > 0,
    ) ||
    (value.lastVerifiedAtUtc !== null &&
      (typeof value.lastVerifiedAtUtc !== "string" ||
        Number.isNaN(Date.parse(value.lastVerifiedAtUtc))))
  ) {
    throw new ApiError("Invalid social account response.", 502);
  }

  return {
    id: value.id,
    platform: "youtube",
    displayName: value.displayName,
    providerAccountId: value.providerAccountId,
    status: value.status,
    scopes: [...value.scopes],
    lastVerifiedAtUtc: value.lastVerifiedAtUtc,
  };
}

export function validateYouTubeAuthorizationUrl(value: unknown): string {
  if (typeof value !== "string" || value.length > 8192) {
    throw new ApiError("Invalid authorization URL.", 502);
  }

  let url: URL;

  try {
    url = new URL(value);
  } catch {
    throw new ApiError("Invalid authorization URL.", 502);
  }

  if (
    url.origin !== "https://accounts.google.com" ||
    url.pathname !== "/o/oauth2/v2/auth" ||
    url.username ||
    url.password ||
    url.hash ||
    url.searchParams.get("response_type") !== "code" ||
    url.searchParams.get("code_challenge_method") !== "S256" ||
    url.searchParams.getAll("state").length !== 1 ||
    !/^[A-Za-z0-9_-]{43}$/.test(url.searchParams.get("state") ?? "") ||
    !url.searchParams.get("code_challenge") ||
    url.searchParams.has("client_secret") ||
    url.searchParams.has("code_verifier") ||
    url.searchParams.has("access_token") ||
    url.searchParams.has("refresh_token")
  ) {
    throw new ApiError("Unexpected authorization destination.", 502);
  }

  return url.href;
}

export async function getSocialAccounts(
  workspaceId: string,
  signal?: AbortSignal,
): Promise<SocialAccountResponse[]> {
  validateWorkspaceId(workspaceId);

  signal?.throwIfAborted();

  const result = await apiClient<unknown>(
    "/social-accounts",
    {
      headers: {
        "X-Workspace-Id": workspaceId,
      },
      signal,
    },
    200,
  );

  signal?.throwIfAborted();

  if (!Array.isArray(result)) {
    throw new ApiError("Invalid social accounts response.", 502);
  }

  const accounts = result.map(parseAccount);

  const identifiers = new Set(accounts.map((account) => account.id));

  if (identifiers.size !== accounts.length) {
    throw new ApiError("Duplicate social account identifiers.", 502);
  }

  return accounts;
}

export async function connectYouTube(
  workspaceId: string,
  signal?: AbortSignal,
): Promise<string> {
  validateWorkspaceId(workspaceId);

  signal?.throwIfAborted();

  const csrfToken = await getCsrfToken(signal);

  signal?.throwIfAborted();

  const result = await apiClient<unknown>(
    "/social-accounts/youtube/connect",
    {
      method: "POST",
      headers: {
        "Content-Type": "application/json",
        "X-CSRF-TOKEN": csrfToken,
        "X-Workspace-Id": workspaceId,
      },
      body: JSON.stringify({
        returnPath: YOUTUBE_OAUTH_RETURN_PATH,
      }),
      signal,
    },
    200,
  );

  signal?.throwIfAborted();

  if (!isRecord(result)) {
    throw new ApiError("Invalid authorization response.", 502);
  }

  return validateYouTubeAuthorizationUrl(result.authorizationUrl);
}
