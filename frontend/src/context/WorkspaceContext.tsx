"use client";

import {
  createContext,
  useCallback,
  useContext,
  useEffect,
  useRef,
  useState,
  type ReactNode,
} from "react";

import { useAuth } from "@/context/AuthContext";

import { ApiError } from "@/lib/api/ApiError";

import {
  getWorkspaceContext,
  selectWorkspace,
  clearWorkspaceContext,
  type WorkspaceContextResponse,
} from "@/lib/api/workspaces";

type WorkspaceState =
  | { status: "loading"; data: null }
  | { status: "ready"; data: WorkspaceContextResponse }
  | { status: "error"; data: null };

type WorkspaceContextValue = {
  state: WorkspaceState;
  activeWorkspace: WorkspaceContextResponse["activeWorkspace"];
  contextVersion: number | null;
  pending: boolean;
  error: string | null;
  refresh: () => Promise<void>;
  select: (workspaceId: string) => Promise<boolean>;
  clear: () => Promise<boolean>;
};

const WorkspaceContext = createContext<WorkspaceContextValue | null>(null);

const INITIAL_STATE: WorkspaceState = {
  status: "loading",
  data: null,
};

function unavailable(): Promise<boolean> {
  return Promise.resolve(false);
}

function AuthenticatedWorkspaceProvider({ children }: { children: ReactNode }) {
  const { refresh: refreshSession } = useAuth();

  const [state, setState] = useState<WorkspaceState>(INITIAL_STATE);

  const [pending, setPending] = useState(false);

  const [error, setError] = useState<string | null>(null);

  const activeRequest = useRef<AbortController | null>(null);

  const mutationPending = useRef(false);

  const mounted = useRef(false);

  const refresh = useCallback(async () => {
    if (!mounted.current || mutationPending.current) {
      return;
    }

    activeRequest.current?.abort();

    const controller = new AbortController();

    activeRequest.current = controller;

    setState(INITIAL_STATE);
    setError(null);

    const timer = setTimeout(() => controller.abort(), 15_000);

    try {
      const data = await getWorkspaceContext(controller.signal);

      if (activeRequest.current !== controller) {
        return;
      }

      setState({
        status: "ready",
        data,
      });
    } catch (cause) {
      if (activeRequest.current !== controller) {
        return;
      }

      setState({
        status: "error",
        data: null,
      });

      setError("Unable to load workspace context. Please try again.");

      if (cause instanceof ApiError && cause.status === 401) {
        void refreshSession(true);
      }
    } finally {
      clearTimeout(timer);

      if (activeRequest.current === controller) {
        activeRequest.current = null;
      }
    }
  }, [refreshSession]);

  useEffect(() => {
    mounted.current = true;

    let disposed = false;

    void Promise.resolve().then(() => {
      if (!disposed) {
        return refresh();
      }
    });

    return () => {
      disposed = true;

      mounted.current = false;

      const request = activeRequest.current;

      activeRequest.current = null;

      mutationPending.current = false;

      request?.abort();
    };
  }, [refresh]);

  async function mutate(
    operation: (
      version: number,
      signal: AbortSignal,
    ) => Promise<WorkspaceContextResponse>,
  ): Promise<boolean> {
    if (
      !mounted.current ||
      mutationPending.current ||
      state.status !== "ready"
    ) {
      return false;
    }

    mutationPending.current = true;

    activeRequest.current?.abort();

    const controller = new AbortController();

    activeRequest.current = controller;

    setPending(true);
    setError(null);

    const timer = setTimeout(() => controller.abort(), 20_000);

    let failure: unknown;
    let failed = false;

    try {
      const data = await operation(
        state.data.contextVersion,
        controller.signal,
      );

      if (activeRequest.current !== controller) {
        return false;
      }

      setState({
        status: "ready",
        data,
      });

      return true;
    } catch (cause) {
      if (activeRequest.current !== controller) {
        return false;
      }

      failure = cause;
      failed = true;

      setState({
        status: "error",
        data: null,
      });
    } finally {
      clearTimeout(timer);

      if (activeRequest.current === controller) {
        activeRequest.current = null;

        mutationPending.current = false;

        setPending(false);
      }
    }

    if (!mounted.current || !failed) {
      return false;
    }

    if (failure instanceof ApiError && failure.status === 401) {
      setError("Your session is no longer available.");

      void refreshSession(true);

      return false;
    }

    // Reconcile with the server after a failed mutation.
    // Never automatically repeat the mutation.
    await refresh();

    if (!mounted.current) {
      return false;
    }

    if (failure instanceof ApiError && failure.status === 409) {
      setError(
        "Workspace context changed. Please review the current selection and try again.",
      );
    } else if (failure instanceof ApiError && failure.status === 404) {
      setError("This workspace is no longer available.");
    } else {
      setError(
        "The workspace operation could not be confirmed. Review the current context before trying again.",
      );
    }

    return false;
  }

  function select(workspaceId: string) {
    return mutate((version, signal) =>
      selectWorkspace({ workspaceId }, version, signal),
    );
  }

  function clear() {
    return mutate((version, signal) => clearWorkspaceContext(version, signal));
  }

  const data = state.status === "ready" ? state.data : null;

  return (
    <WorkspaceContext.Provider
      value={{
        state,
        activeWorkspace: data?.activeWorkspace ?? null,
        contextVersion: data?.contextVersion ?? null,
        pending,
        error,
        refresh,
        select,
        clear,
      }}
    >
      {children}
    </WorkspaceContext.Provider>
  );
}

export function WorkspaceProvider({ children }: { children: ReactNode }) {
  const { session, action } = useAuth();

  if (session.status !== "authenticated" || action !== null) {
    return (
      <WorkspaceContext.Provider
        value={{
          state: INITIAL_STATE,
          activeWorkspace: null,
          contextVersion: null,
          pending: false,
          error: null,
          refresh: async () => {},
          select: unavailable,
          clear: unavailable,
        }}
      >
        {children}
      </WorkspaceContext.Provider>
    );
  }

  return (
    <AuthenticatedWorkspaceProvider key={session.user.id}>
      {children}
    </AuthenticatedWorkspaceProvider>
  );
}

export function useWorkspace() {
  const context = useContext(WorkspaceContext);

  if (!context) {
    throw new Error("useWorkspace must be used inside WorkspaceProvider.");
  }

  return context;
}
