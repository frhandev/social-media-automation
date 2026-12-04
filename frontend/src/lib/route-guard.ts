import type { Session } from "./auth-session";

export const SIGN_IN_PATH = "/login";
export const APP_HOME_PATH = "/dashboard";
export const SESSION_UNAVAILABLE_PATH = "/session-unavailable";

export function sessionRedirect(status: "anonymous" | "unavailable") {
  return status === "anonymous" ? SIGN_IN_PATH : SESSION_UNAVAILABLE_PATH;
}

export type GuardDecision = "allow" | "checking" | "retry" | "sign-in" | "reload";

// Do not reuse a server-rendered payload under a different identity.
export function decideClientAccess(session: Session, serverUserId: string): GuardDecision {
  switch (session.status) {
    case "loading": return "checking";
    case "error": return "retry";
    case "anonymous": return "sign-in";
    case "authenticated":
      return session.user.id === serverUserId ? "allow" : "reload";
  }
}
