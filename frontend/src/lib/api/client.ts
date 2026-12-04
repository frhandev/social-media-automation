import { ApiError } from "./ApiError";
import { parseProblemDetails, type ProblemDetails } from "./types";

const API_BASE_URL = "/api/v1";

function isAborted(error: unknown, signal?: AbortSignal): boolean {
  return (
    signal?.aborted === true ||
    (error instanceof Error && error.name === "AbortError")
  );
}

function parseRetryAfter(value: string | null): number | undefined {
  if (value === null) return undefined;

  const text = value.trim();

  if (/^\d+$/.test(text)) {
    const seconds = Number(text);

    return Number.isSafeInteger(seconds) ? seconds : undefined;
  }

  // Standard HTTP-date (IMF-fixdate).
  if (
    !/^[A-Za-z]{3}, \d{2} [A-Za-z]{3} \d{4} \d{2}:\d{2}:\d{2} GMT$/.test(text)
  ) {
    return undefined;
  }

  const date = Date.parse(text);

  if (!Number.isFinite(date) || new Date(date).toUTCString() !== text) {
    return undefined;
  }

  return Math.max(0, Math.ceil((date - Date.now()) / 1000));
}

function errorMessage(status: number, code?: string): string {
  if (status === 401 && code === "INVALID_CREDENTIALS") {
    return "Invalid email or password.";
  }

  switch (status) {
    case 400:
      if (code === "PASSWORD_RESET_FAILED") {
        return "The password reset request failed.";
      }

      if (code === "EMAIL_CONFIRMATION_FAILED") {
        return "The confirmation link is invalid, expired or already used.";
      }

      return "Please check the submitted information.";

    case 401:
      return "Authentication is required.";

    case 403:
      return "You do not have permission to perform this action.";

    case 409:
      return "The request conflicts with the current state.";

    case 429:
      return "Too many requests. Please try again later.";

    case 503:
      return "The service is temporarily unavailable.";

    default:
      return "The request could not be completed.";
  }
}

export async function apiClient<T>(
  endpoint: string,
  options: RequestInit = {},
  expectedStatus?: number,
): Promise<T> {
  let response: Response;

  try {
    response = await fetch(`${API_BASE_URL}${endpoint}`, {
      ...options,
      credentials: "same-origin",
      cache: "no-store",
      redirect: "error",
    });
  } catch (error) {
    if (isAborted(error, options.signal ?? undefined)) {
      throw error;
    }

    throw new ApiError("Unable to connect to the server.", 0);
  }

  const mediaType = (response.headers.get("content-type") ?? "")
    .split(";")[0]
    .trim()
    .toLowerCase();

  const isJson =
    mediaType === "application/json" || mediaType.endsWith("+json");

  if (!response.ok) {
    let problem: ProblemDetails | undefined;

    if (isJson) {
      try {
        problem = parseProblemDetails(await response.json());
      } catch (error) {
        if (isAborted(error, options.signal ?? undefined)) {
          throw error;
        }
      }
    }

    throw new ApiError(
      errorMessage(response.status, problem?.code),
      response.status,
      problem,
      parseRetryAfter(response.headers.get("Retry-After")),
    );
  }

  if (expectedStatus !== undefined && response.status !== expectedStatus) {
    throw new ApiError("Unexpected response status.", response.status);
  }

  if (response.status === 204) {
    return undefined as T;
  }

  try {
    if (isJson) {
      return (await response.json()) as T;
    }

    if (mediaType === "text/plain") {
      return (await response.text()) as T;
    }
  } catch (error) {
    if (isAborted(error, options.signal ?? undefined)) {
      throw error;
    }

    throw new ApiError("Unable to read the server response.", response.status);
  }

  throw new ApiError("Unexpected response format.", response.status);
}
