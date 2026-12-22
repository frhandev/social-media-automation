"use client";

import {
  createContext,
  useContext,
  useEffect,
  useState,
  useSyncExternalStore,
  type ReactNode,
} from "react";

import { useAuth, useAuthStore } from "@/context/AuthContext";

import {
  WorkspaceContextStore,
  type WorkspaceState,
} from "@/lib/workspace-context-store";

import type { WorkspaceContextResponse } from "@/lib/api/workspaces";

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

export function WorkspaceProvider({ children }: { children: ReactNode }) {
  const authStore = useAuthStore();

  const { session, action } = useAuth();

  const [store] = useState(() => {
    let revalidationBlockedUntil = 0;

    return new WorkspaceContextStore(async () => {
      const now = Date.now();

      if (now < revalidationBlockedUntil) {
        return;
      }

      revalidationBlockedUntil = now + 30_000;

      await authStore.refresh(true);
    });
  });

  const snapshot = useSyncExternalStore(
    store.subscribe,
    store.getSnapshot,
    store.getServerSnapshot,
  );

  const sessionKey =
    session.status === "authenticated" && action === null ? session : null;

  useEffect(() => {
    function synchronizeSession() {
      const current = authStore.getSnapshot();

      const key =
        current.session.status === "authenticated" && current.action === null
          ? current.session
          : null;

      store.setSession(key);
    }

    const unsubscribe = authStore.subscribe(synchronizeSession);

    const unsubscribeRevalidated = authStore.subscribeRevalidated(() => {
      const current = authStore.getSnapshot();

      if (
        current.session.status === "authenticated" &&
        current.action === null &&
        store.belongsTo(current.session)
      ) {
        void store.refresh();
      }
    });

    synchronizeSession();

    return () => {
      unsubscribe();

      unsubscribeRevalidated();

      store.stop();
    };
  }, [authStore, store]);

  function hasCurrentSession() {
    const current = authStore.getSnapshot();

    return (
      current.action === null &&
      current.session.status === "authenticated" &&
      store.belongsTo(current.session)
    );
  }

  const available = sessionKey !== null && store.belongsTo(sessionKey);

  const state = available ? snapshot.state : INITIAL_STATE;

  const data = state.status === "ready" ? state.data : null;

  async function refresh(): Promise<void> {
    if (!hasCurrentSession()) {
      return;
    }

    await store.refresh();
  }

  async function select(workspaceId: string): Promise<boolean> {
    if (!hasCurrentSession()) {
      return false;
    }

    return store.select(workspaceId);
  }

  async function clear(): Promise<boolean> {
    if (!hasCurrentSession()) {
      return false;
    }

    return store.clear();
  }

  return (
    <WorkspaceContext.Provider
      value={{
        state,

        activeWorkspace: data?.activeWorkspace ?? null,

        contextVersion: data?.contextVersion ?? null,

        pending: available && snapshot.pending,

        error: available ? snapshot.error : null,

        refresh,

        select,

        clear,
      }}
    >
      {children}
    </WorkspaceContext.Provider>
  );
}

export function useWorkspace() {
  const context = useContext(WorkspaceContext);

  if (!context) {
    throw new Error("useWorkspace must be used inside WorkspaceProvider.");
  }

  return context;
}
