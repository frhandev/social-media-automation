import { ApiError } from "./api/ApiError";

export type AuthMode =
  | "login"
  | "register"
  | "forgot"
  | "reset"
  | "confirm"
  | "resend";
export type AuthField = "fullName" | "email" | "password" | "confirmPassword";
export type AuthFieldErrors = Partial<Record<AuthField, string>>;

export type AuthFormFailure = {
  message: string;
  fields: AuthFieldErrors;
  retryAfterSeconds?: number;
};

export function describeAuthFailure(
  error: unknown,
  mode: AuthMode,
): AuthFormFailure {
  const fields: AuthFieldErrors = {};
  const fallback = {
    message: "Something went wrong. Please try again.",
    fields,
  };
  if (!(error instanceof ApiError)) return fallback;

  if (error.status === 400) {
    if (mode === "reset" && error.code === "PASSWORD_RESET_FAILED") {
      return {
        message:
          "Unable to reset your password. The link may be invalid, expired or used, or the password may be rejected. Check your password or request a new link.",
        fields,
      };
    }
    if (mode === "confirm" && error.code === "EMAIL_CONFIRMATION_FAILED") {
      return {
        message:
          "The confirmation link is invalid, expired or already used. Request a new link if needed.",
        fields,
      };
    }
    for (const [field, messages] of Object.entries(error.fieldErrors)) {
      if (!messages.some((message) => message.trim())) continue;
      switch (field.toLowerCase()) {
        case "fullname":
          if (mode === "register") fields.fullName = "Check your full name.";
          break;
        case "email":
          fields.email = "Check your email address.";
          break;
        case "newpassword":
          if (mode === "reset")
            fields.password =
              "The password does not meet the server requirements.";
          break;
        case "password":
          fields.password =
            mode === "register"
              ? "The password does not meet the server requirements."
              : "Check your password.";
          break;
      }
    }
    return {
      message: "Please check the submitted information and try again.",
      fields,
    };
  }
  if (error.status === 401 && mode === "login") {
    return { message: "Invalid email or password.", fields };
  }
  if (
    error.status === 409 &&
    mode === "register" &&
    error.code === "EMAIL_ALREADY_EXISTS"
  ) {
    return {
      message:
        "Unable to register with this email. Try signing in or recovering your account.",
      fields: { email: "Unable to register with this email." },
    };
  }
  if (error.status === 429) {
    return {
      message: "Too many requests. Please try again later.",
      fields,
      retryAfterSeconds: error.retryAfterSeconds ?? 30,
    };
  }
  if (error.status === 503) {
    return {
      message:
        "The service is temporarily unavailable. Please try again later.",
      fields,
    };
  }
  if (error.isNetworkError) {
    return {
      message: "Unable to connect. Check your connection and try again.",
      fields,
    };
  }
  if (error.status === 403) {
    return {
      message: "You do not have permission to perform this action.",
      fields,
    };
  }
  return fallback;
}

export function cooldownDeadline(seconds: number, now = Date.now()): number {
  return Math.min(Number.MAX_SAFE_INTEGER, now + Math.max(0, seconds) * 1000);
}

export function remainingSeconds(deadline: number, now = Date.now()): number {
  return Math.max(0, Math.ceil((deadline - now) / 1000));
}

// Synchronous guard: it does not depend on a React render completing.
export class AuthSubmissionGate {
  private active: AbortController | null = null;
  private completed = false;
  private blockedUntil = 0;

  start(now = Date.now()): AbortController | null {
    if (this.active || this.completed || now < this.blockedUntil) return null;
    this.active = new AbortController();
    return this.active;
  }

  finish(
    controller: AbortController,
    succeeded: boolean,
    blockedUntil = 0,
  ): boolean {
    if (this.active !== controller || controller.signal.aborted) return false;
    this.active = null;
    this.completed = succeeded;
    this.blockedUntil = blockedUntil;
    return true;
  }

  cancel(): void {
    const active = this.active;
    this.active = null;
    active?.abort();
  }
}
