import type { ProblemDetails } from "./types";

export class ApiError extends Error {
  constructor(
    message: string,
    public readonly status: number,
    public readonly problemDetails?: ProblemDetails,
    public readonly retryAfterSeconds?: number,
  ) {
    super(message);
    this.name = "ApiError";
  }

  get code(): string | undefined {
    return this.problemDetails?.code;
  }

  get traceId(): string | undefined {
    return this.problemDetails?.traceId;
  }

  get fieldErrors(): Record<string, string[]> {
    return this.problemDetails?.errors ?? {};
  }

  get isNetworkError(): boolean {
    return this.status === 0;
  }

  get isUnauthorized(): boolean {
    return this.status === 401;
  }

  get isForbidden(): boolean {
    return this.status === 403;
  }

  get isRateLimited(): boolean {
    return this.status === 429;
  }
}
