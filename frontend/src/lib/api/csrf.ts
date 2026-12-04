import { ApiError } from "./ApiError";
import { apiClient } from "./client";
import { isRecord } from "./types";

export async function getCsrfToken(signal?: AbortSignal): Promise<string> {
  const response = await apiClient<unknown>("/auth/csrf", { signal }, 200);

  if (
    !isRecord(response) ||
    typeof response.csrfToken !== "string" ||
    !response.csrfToken.trim()
  ) {
    throw new ApiError("Invalid CSRF response.", 200);
  }

  return response.csrfToken;
}
