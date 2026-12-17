import { ApiError } from "./api/ApiError";

import {
  getWorkspaces,
  type WorkspaceListRequest,
  type WorkspaceListResponse,
} from "./api/workspaces";

import type { Session, SessionAction } from "./auth-session";

export type ListingRequest = Required<WorkspaceListRequest>;

export type ListingFailure = {
  kind: "failure";
  message: string;
  recheckSession: boolean;
};

export type ListingState =
  | { kind: "loading" }
  | { kind: "success"; response: WorkspaceListResponse }
  | ListingFailure;

export type ListingResult =
  | Exclude<ListingState, { kind: "loading" }>
  | { kind: "cancelled" };

type Sender = (
  request: ListingRequest,
  signal: AbortSignal,
) => Promise<WorkspaceListResponse>;

type ActiveRequest = {
  controller: AbortController;
  finish: (result: ListingResult) => void;
};

export function canLoadWorkspaceListing(
  session: Session,
  action: SessionAction | null,
  serverUserId: string,
): session is Extract<Session, { status: "authenticated" }> {
  return (
    action === null &&
    session.status === "authenticated" &&
    session.user.id === serverUserId
  );
}

export function describeListingFailure(error: unknown): ListingFailure {
  let message = "Unable to load workspaces. Please try again.";

  let recheckSession = false;

  if (error instanceof ApiError) {
    if (error.status === 401) {
      message = "Your session could not be verified. Check your session again.";

      recheckSession = true;
    } else if (error.status === 403) {
      message = "You do not have permission to load workspaces.";
    } else if (error.status === 429) {
      message = "Too many requests. Wait before trying again.";
    } else if (error.isNetworkError) {
      message = "Unable to connect to the server. Check your connection.";
    }
  }

  return {
    kind: "failure",
    message,
    recheckSession,
  };
}

export class WorkspaceListingLoader {
  private active: ActiveRequest | null = null;

  constructor(private readonly timeoutMs = 15_000) {}

  start(
    request: ListingRequest,
    send: Sender = getWorkspaces,
  ): Promise<ListingResult> {
    this.cancel();

    const controller = new AbortController();

    return new Promise<ListingResult>((resolve) => {
      let timer: ReturnType<typeof setTimeout> | undefined;

      const active: ActiveRequest = {
        controller,

        finish: (result) => {
          if (this.active !== active) return;

          this.active = null;

          clearTimeout(timer);

          resolve(result);
        },
      };

      this.active = active;

      timer = setTimeout(() => {
        active.finish({
          kind: "failure",
          message: "The workspace request timed out. Please try again.",
          recheckSession: false,
        });

        controller.abort();
      }, this.timeoutMs);

      void Promise.resolve()
        .then(() => {
          controller.signal.throwIfAborted();

          return send(request, controller.signal);
        })
        .then(
          (response) =>
            active.finish({
              kind: "success",
              response,
            }),

          (error: unknown) => active.finish(describeListingFailure(error)),
        );
    });
  }

  cancel(): void {
    const active = this.active;

    if (!active) return;

    active.finish({
      kind: "cancelled",
    });

    active.controller.abort();
  }
}

export type CompletedListing = {
  request: ListingRequest;
  session: Session;
  result: Exclude<ListingResult, { kind: "cancelled" }>;
};

export function selectListingState(
  completed: CompletedListing | null,
  request: ListingRequest,
  session: Session,
): ListingState {
  if (completed?.request === request && completed.session === session) {
    return completed.result;
  }

  return {
    kind: "loading",
  };
}
