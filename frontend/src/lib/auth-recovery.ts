import {
  validateConfirmPassword,
  validateRegistrationPassword,
} from "./auth-validation";

export type RecoveryKind = "reset" | "confirm";

export type ResetLink = {
  kind: "reset";
  email: string;
  resetToken: string;
};

export type ConfirmationLink = {
  kind: "confirm";
  userId: string;
  confirmationToken: string;
};

export type RecoveryLink = ResetLink | ConfirmationLink;

export type RecoveryLinkResult =
  | {
      status: "ready";
      link: RecoveryLink;
    }
  | {
      status: "invalid" | "cleanup-failed" | "loading" | "cleared";
    };

const GUID = /^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/i;

const EMPTY_GUID = "00000000-0000-0000-0000-000000000000";

function validToken(token: string | null): token is string {
  return (
    token !== null &&
    token.length <= 2048 &&
    /^[A-Za-z0-9_-]+$/.test(token) &&
    token.length % 4 !== 1
  );
}

function validLinkEmail(email: string | null): email is string {
  return (
    email !== null &&
    email.length <= 254 &&
    /^[^\s@\u0000-\u001f\u007f]+@[^\s@\u0000-\u001f\u007f]+$/.test(email)
  );
}

export function parseRecoveryFragment(
  kind: RecoveryKind,
  hash: string,
): RecoveryLink | null {
  if (!hash.startsWith("#") || hash.length > 12288) {
    return null;
  }

  const fragment = hash.slice(1);

  try {
    decodeURIComponent(fragment);
  } catch {
    return null;
  }

  const params = new URLSearchParams(fragment);

  const expected =
    kind === "reset"
      ? ["email", "resetToken"]
      : ["userId", "confirmationToken"];

  let count = 0;
  let unexpected = false;

  params.forEach((_, key) => {
    count++;

    if (!expected.includes(key)) {
      unexpected = true;
    }
  });

  if (
    unexpected ||
    count !== 2 ||
    expected.some((key) => params.getAll(key).length !== 1)
  ) {
    return null;
  }

  if (kind === "reset") {
    const email = params.get("email");

    const resetToken = params.get("resetToken");

    return validLinkEmail(email) && validToken(resetToken)
      ? { kind, email, resetToken }
      : null;
  }

  const userId = params.get("userId");

  const confirmationToken = params.get("confirmationToken");

  return userId !== null &&
    GUID.test(userId) &&
    userId !== EMPTY_GUID &&
    validToken(confirmationToken)
    ? { kind, userId, confirmationToken }
    : null;
}

export function consumeRecoveryLink(
  kind: RecoveryKind,
  location: Pick<Location, "hash" | "search" | "pathname">,
  history: Pick<History, "state" | "replaceState">,
): RecoveryLinkResult {
  const { hash, search, pathname } = location;

  const link = search ? null : parseRecoveryFragment(kind, hash);

  if (hash || search) {
    try {
      history.replaceState(history.state, "", pathname);

      if (location.hash || location.search) {
        return { status: "cleanup-failed" };
      }
    } catch {
      return { status: "cleanup-failed" };
    }
  }

  return link ? { status: "ready", link } : { status: "invalid" };
}

export function validateResetPassword(
  newPassword: string,
  confirmation: string,
) {
  return {
    password: validateRegistrationPassword(newPassword),

    confirmPassword: validateConfirmPassword(newPassword, confirmation),
  };
}
