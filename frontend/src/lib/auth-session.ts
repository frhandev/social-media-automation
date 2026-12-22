import type { LoginRequest, UserResponse } from "./api/auth";

export type Session =
  | { status: "loading" | "anonymous" | "error"; user: null }
  | { status: "authenticated"; user: UserResponse };
export type SessionAction = "login" | "logout";
export type SessionSnapshot = {
  session: Session;
  action: SessionAction | null;
};
export const INITIAL_SESSION: SessionSnapshot = {
  session: { status: "loading", user: null },
  action: null,
};
export const SESSION_CHANNEL = "socialflow-auth-v1";
export const SESSION_CHANGED = "session-changed";
export const isSessionSignal = (value: unknown) => value === SESSION_CHANGED;

export type SessionApi = {
  getCurrentUser: (signal?: AbortSignal) => Promise<UserResponse | null>;
  login: (request: LoginRequest, signal?: AbortSignal) => Promise<UserResponse>;
  logout: (signal?: AbortSignal) => Promise<void>;
};
type Read = {
  controller: AbortController;
  promise: Promise<void>;
  timer?: ReturnType<typeof setTimeout>;
};
type Mutation = {
  controller: AbortController;
  timer: ReturnType<typeof setTimeout>;
};
const knownSession = (user: UserResponse | null): Session =>
  user
    ? { status: "authenticated", user }
    : { status: "anonymous", user: null };

// One instance per mounted provider; never a server module singleton.
export class AuthSessionStore {
  private snapshot = INITIAL_SESSION;
  private listeners = new Set<() => void>();
  private revalidationListeners = new Set<() => void>();
  private running = false;
  private read: Read | null = null;
  private mutation: Mutation | null = null;
  private dirty = false;

  constructor(
    private readonly api: SessionApi,
    private announce: () => void = () => {},
    private readonly readTimeoutMs = 10_000,
    private readonly mutationTimeoutMs = 20_000,
  ) {}

  getSnapshot = () => this.snapshot;
  getServerSnapshot = () => INITIAL_SESSION;
  subscribe = (listener: () => void) => {
    this.listeners.add(listener);
    return () => {
      this.listeners.delete(listener);
    };
  };

  subscribeRevalidated = (listener: () => void) => {
    this.revalidationListeners.add(listener);

    return () => {
      this.revalidationListeners.delete(listener);
    };
  };

  private publish(session: Session, action: SessionAction | null = null) {
    this.snapshot = { session, action };
    for (const listener of this.listeners) listener();
  }

  private cancelRead() {
    const read = this.read;
    this.read = null; // invalidate before aborting
    if (read) {
      clearTimeout(read.timer);
      read.controller.abort();
    }
  }

  start = () => {
    if (this.running) return this.refresh();
    this.running = true;
    return this.refresh();
  };

  stop = () => {
    this.running = false;
    this.dirty = false;
    this.cancelRead();
    const mutation = this.mutation;
    this.mutation = null;
    if (mutation) {
      clearTimeout(mutation.timer);
      mutation.controller.abort();
    }
    this.snapshot = INITIAL_SESSION;
  };

  // Coalesce ordinary reads; invalidation supersedes an older read.
  refresh = (force = false): Promise<void> => {
    if (!this.running) return Promise.resolve();

    if (this.mutation) {
      this.dirty = true;
      return Promise.resolve();
    }

    if (this.read && !force) {
      return this.read.promise;
    }

    this.cancelRead();

    const controller = new AbortController();

    const read: Read = {
      controller,
      promise: Promise.resolve(),
    };

    this.read = read;

    read.promise = Promise.resolve().then(async () => {
      if (!this.running || this.read !== read) return;

      try {
        const user = await this.api.getCurrentUser(controller.signal);

        if (this.running && this.read === read) {
          const current = this.snapshot.session;

          if (
            !force &&
            user &&
            current.status === "authenticated" &&
            current.user.id === user.id &&
            current.user.email === user.email &&
            current.user.fullName === user.fullName &&
            current.user.emailConfirmed === user.emailConfirmed
          ) {
            for (const listener of this.revalidationListeners) {
              listener();
            }

            return;
          }

          this.publish(knownSession(user));
        }
      } catch {
        if (this.running && this.read === read) {
          this.publish({
            status: "error",
            user: null,
          });
        }
      } finally {
        clearTimeout(read.timer);

        if (this.read === read) {
          this.read = null;
        }
      }
    });

    read.timer = setTimeout(() => {
      if (this.read !== read) return;

      this.cancelRead();

      if (this.running) {
        this.publish({
          status: "error",
          user: null,
        });
      }
    }, this.readTimeoutMs);

    if (force || this.snapshot.session.status !== "authenticated") {
      this.publish({
        status: "loading",
        user: null,
      });
    }

    return read.promise;
  };

  setAnnouncer = (announce: () => void) => {
    this.announce = announce;
  };

  private broadcast() {
    try {
      this.announce();
    } catch {
      /* focus revalidation remains available */
    }
  }

  // A notification is only a hint: the server decides who is authenticated.
  invalidate = () => this.refresh(true);
  notifySessionChanged = () => {
    if (!this.running) return;
    this.broadcast();
    void this.invalidate();
  };

  private async mutate<T>(
    action: SessionAction,
    work: (signal: AbortSignal) => Promise<T>,
    resultSession: (result: T) => Session,
    signal?: AbortSignal,
  ): Promise<T> {
    signal?.throwIfAborted();
    if (!this.running || this.mutation)
      throw new Error("Session operation unavailable.");
    const controller = new AbortController();
    const cancel = () => controller.abort(signal?.reason);
    signal?.addEventListener("abort", cancel, { once: true });
    const timer = setTimeout(() => controller.abort(), this.mutationTimeoutMs);
    const mutation: Mutation = { controller, timer };
    this.mutation = mutation;
    this.dirty = false;
    this.cancelRead();
    this.publish({ status: "loading", user: null }, action);
    let nextSession: Session | null = null;
    try {
      const result = await work(controller.signal);
      if (!this.running || this.mutation !== mutation)
        throw new Error("Session operation interrupted.");
      // A successful response may have committed even if the form was abandoned.
      if (controller.signal.aborted) throw controller.signal.reason;
      nextSession = resultSession(result);
      this.broadcast();
      return result;
    } catch (error) {
      if (this.running && this.mutation === mutation) {
        // Never infer anonymous from a failed login/logout. Reconcile with /me.
        this.dirty = true;
        this.publish({ status: "error", user: null }, action);
        // Even a failed/aborted response may have changed cookies on the server.
        this.broadcast();
      }
      throw error;
    } finally {
      clearTimeout(timer);
      signal?.removeEventListener("abort", cancel);
      if (this.running && this.mutation === mutation) {
        this.mutation = null;
        const recheck = this.dirty;
        this.dirty = false;
        if (recheck) void this.refresh(true);
        else this.publish(nextSession ?? this.snapshot.session);
      }
    }
  }

  signIn = (request: LoginRequest, signal?: AbortSignal) =>
    this.mutate(
      "login",
      (s) => this.api.login(request, s),
      knownSession,
      signal,
    );

  signOut = () =>
    this.mutate(
      "logout",
      (s) => this.api.logout(s),
      () => knownSession(null),
    );
}

export function getInitials(name: string): string {
  return (
    name
      .trim()
      .split(/\s+/)
      .filter(Boolean)
      .slice(0, 2)
      .map((part) => Array.from(part)[0]?.toUpperCase() ?? "")
      .join("") || "?"
  );
}

export function sessionIdentity(session: Session) {
  if (session.status === "authenticated")
    return {
      name: session.user.fullName,
      email: session.user.email,
      initials: getInitials(session.user.fullName),
    };
  const name =
    session.status === "loading"
      ? "Checking session…"
      : session.status === "error"
        ? "Session unavailable"
        : "Guest";
  return {
    name,
    email: session.status === "anonymous" ? "Sign in required" : "",
    initials: "?",
  };
}
