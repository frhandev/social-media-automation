"use client";

import {
  createContext,
  useContext,
  useEffect,
  useState,
  useSyncExternalStore,
  type ReactNode,
} from "react";
import { usePathname } from "next/navigation";
import { getCurrentUser, login, logout } from "@/lib/api/auth";
import {
  AuthSessionStore,
  SESSION_CHANNEL,
  SESSION_CHANGED,
  isSessionSignal,
} from "@/lib/auth-session";

const AuthContext = createContext<AuthSessionStore | null>(null);

export function AuthProvider({ children }: { children: ReactNode }) {
  const pathname = usePathname();
  // Lazy creation is pure: no browser API or network access during render.
  const [store] = useState(
    () => new AuthSessionStore({ getCurrentUser, login, logout }),
  );

  useEffect(() => {
    let channel: BroadcastChannel | null = null;
    try {
      if (typeof BroadcastChannel !== "undefined") {
        channel = new BroadcastChannel(SESSION_CHANNEL);
        channel.onmessage = (event) => {
          if (isSessionSignal(event.data)) void store.invalidate();
        };
      }
    } catch {
      /* focus and visibility are the fallback */
    }
    store.setAnnouncer(() => channel?.postMessage(SESSION_CHANGED));

    function onVisible() {
      if (document.visibilityState === "visible") void store.refresh();
    }
    function onPageShow(event: PageTransitionEvent) {
      if (event.persisted) void store.invalidate();
    }
    window.addEventListener("focus", onVisible);
    window.addEventListener("online", onVisible);
    window.addEventListener("pageshow", onPageShow);
    document.addEventListener("visibilitychange", onVisible);
    void store.start();

    return () => {
      window.removeEventListener("focus", onVisible);
      window.removeEventListener("online", onVisible);
      window.removeEventListener("pageshow", onPageShow);
      document.removeEventListener("visibilitychange", onVisible);
      store.setAnnouncer(() => {});
      channel?.close();
      store.stop();
    };
  }, [store]);

  useEffect(() => {
    void store.refresh();
  }, [pathname, store]);

  return <AuthContext.Provider value={store}>{children}</AuthContext.Provider>;
}

export function useAuthStore() {
  const store = useContext(AuthContext);
  if (!store) throw new Error("useAuth must be used inside AuthProvider.");
  return store;
}

export function useAuth() {
  const store = useAuthStore();
  const snapshot = useSyncExternalStore(
    store.subscribe,
    store.getSnapshot,
    store.getServerSnapshot,
  );
  return {
    ...snapshot,
    signIn: store.signIn,
    signOut: store.signOut,
    refresh: store.refresh,
    notifySessionChanged: store.notifySessionChanged,
  };
}
