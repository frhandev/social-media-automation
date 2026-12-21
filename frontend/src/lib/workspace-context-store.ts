import { ApiError } from "./api/ApiError";

import {
  getWorkspaceContext,
  selectWorkspace,
  clearWorkspaceContext,
  type WorkspaceContextResponse,
} from "./api/workspaces";

export type WorkspaceState =
  | { status: "loading"; data: null }
  | { status: "ready"; data: WorkspaceContextResponse }
  | { status: "error"; data: null };

export type WorkspaceSnapshot = {
  state: WorkspaceState;
  pending: boolean;
  error: string | null;
};

const INITIAL_SNAPSHOT: WorkspaceSnapshot = {
  state: {
    status: "loading",
    data: null,
  },
  pending: false,
  error: null,
};

export class WorkspaceContextStore {
  private snapshot = INITIAL_SNAPSHOT;

  private listeners = new Set<() => void>();

  private request: AbortController | null = null;

  private sessionKey: object | null = null;

  constructor(private readonly revalidateSession: () => Promise<void>) {}

  getSnapshot = () => this.snapshot;

  getServerSnapshot = () => INITIAL_SNAPSHOT;

  subscribe = (listener: () => void) => {
    this.listeners.add(listener);

    return () => {
      this.listeners.delete(listener);
    };
  };

  private publish(snapshot: WorkspaceSnapshot) {
    this.snapshot = snapshot;

    for (const listener of this.listeners) {
      listener();
    }
  }

  private cancelRequest() {
    const request = this.request;

    this.request = null;

    request?.abort();
  }

  setSession = (sessionKey: object | null) => {
    if (this.sessionKey === sessionKey) {
      return;
    }

    this.cancelRequest();

    this.sessionKey = sessionKey;

    this.publish(INITIAL_SNAPSHOT);

    if (sessionKey !== null) {
      void this.refresh();
    }
  };

  belongsTo = (sessionKey: object | null) => this.sessionKey === sessionKey;

  stop = () => {
    this.cancelRequest();

    this.sessionKey = null;

    this.publish(INITIAL_SNAPSHOT);
  };

  private isCurrent(controller: AbortController) {
    return this.sessionKey !== null && this.request === controller;
  }

  refresh = async (): Promise<void> => {
    if (!this.sessionKey || this.snapshot.pending) {
      return;
    }

    const current = this.snapshot;

    this.cancelRequest();

    const controller = new AbortController();

    this.request = controller;

    // Preserve the verified context during revalidation.
    // Initial loading still uses the loading state.
    if (current.state.status !== "ready") {
      this.publish(INITIAL_SNAPSHOT);
    }

    const timer = setTimeout(() => controller.abort(), 15_000);

    try {
      const data = await getWorkspaceContext(controller.signal);

      if (!this.isCurrent(controller)) {
        return;
      }

      this.publish({
        state: {
          status: "ready",
          data,
        },
        pending: false,
        error: null,
      });
    } catch (cause) {
      if (!this.isCurrent(controller)) {
        return;
      }

      this.publish({
        state: {
          status: "error",
          data: null,
        },
        pending: false,
        error: "Unable to load workspace context.",
      });

      if (cause instanceof ApiError && cause.status === 401) {
        void this.revalidateSession();
      }
    } finally {
      clearTimeout(timer);

      if (this.request === controller) {
        this.request = null;
      }
    }
  };

  private async mutate(
    operation: (
      version: number,
      signal: AbortSignal,
    ) => Promise<WorkspaceContextResponse>,
  ): Promise<boolean> {
    const current = this.snapshot;

    if (
      !this.sessionKey ||
      current.pending ||
      current.state.status !== "ready"
    ) {
      return false;
    }

    this.cancelRequest();

    const controller = new AbortController();

    this.request = controller;

    this.publish({
      ...current,
      pending: true,
      error: null,
    });

    const timer = setTimeout(() => controller.abort(), 20_000);

    try {
      const data = await operation(
        current.state.data.contextVersion,
        controller.signal,
      );

      if (!this.isCurrent(controller)) {
        return false;
      }

      this.publish({
        state: { status: "ready", data },
        pending: false,
        error: null,
      });

      return true;
    } catch (cause) {
      if (!this.isCurrent(controller)) {
        return false;
      }

      if (cause instanceof ApiError && cause.status === 401) {
        this.publish({
          state: { status: "error", data: null },
          pending: false,
          error: "Your session is no longer available.",
        });

        void this.revalidateSession();

        return false;
      }

      const message =
        cause instanceof ApiError && cause.status === 409
          ? "Workspace context changed. Review the current selection and try again."
          : cause instanceof ApiError && cause.status === 404
            ? "This workspace is no longer available."
            : "The workspace operation could not be confirmed.";

      await this.reconcile(controller, message);

      return false;
    } finally {
      clearTimeout(timer);

      if (this.request === controller) {
        this.request = null;
      }
    }
  }

  private async reconcile(
    previous: AbortController,
    message: string,
  ): Promise<void> {
    if (!this.isCurrent(previous)) {
      return;
    }

    this.cancelRequest();

    const controller = new AbortController();

    this.request = controller;

    this.publish({
      state: { status: "loading", data: null },
      pending: true,
      error: null,
    });

    const timer = setTimeout(() => controller.abort(), 15_000);

    try {
      const data = await getWorkspaceContext(controller.signal);

      if (!this.isCurrent(controller)) {
        return;
      }

      this.publish({
        state: { status: "ready", data },
        pending: false,
        error: message,
      });
    } catch (cause) {
      if (!this.isCurrent(controller)) {
        return;
      }

      this.publish({
        state: { status: "error", data: null },
        pending: false,
        error: "Unable to confirm the current workspace. Please retry.",
      });

      if (cause instanceof ApiError && cause.status === 401) {
        void this.revalidateSession();
      }
    } finally {
      clearTimeout(timer);

      if (this.request === controller) {
        this.request = null;
      }
    }
  }

  select = (workspaceId: string) =>
    this.mutate((version, signal) =>
      selectWorkspace({ workspaceId }, version, signal),
    );

  clear = () =>
    this.mutate((version, signal) => clearWorkspaceContext(version, signal));
}
