"use client";

import { useState } from "react";
import Link from "next/link";
import { useRouter } from "next/navigation";
import { LogOut, LogIn, RefreshCw } from "lucide-react";
import { useAuth } from "@/context/AuthContext";
import { sessionIdentity } from "@/lib/auth-session";

export default function SessionAccount({
  onNavigate,
}: {
  onNavigate?: () => void;
}) {
  const { session, action, signOut, refresh } = useAuth();
  const { name, email, initials } = sessionIdentity(session);
  const router = useRouter();
  const [failed, setFailed] = useState(false);
  const iconClass =
    "rounded-md p-1.5 text-subtle hover:bg-secondary hover:text-foreground focus-visible:ring-2 focus-visible:ring-ring disabled:opacity-50";

  async function handleLogout() {
    setFailed(false);
    try {
      await signOut();
      onNavigate?.();
      router.replace("/login");
    } catch {
      setFailed(true);
    }
  }

  return (
    <div className="mt-3 rounded-md border border-border bg-card px-3 py-2.5">
      <div className="flex items-center gap-3">
        <span className="flex size-8 shrink-0 items-center justify-center rounded-md bg-ink font-display text-xs font-bold text-ink-foreground">
          {initials}
        </span>
        <span className="min-w-0 flex-1">
          <span className="block truncate text-sm font-medium">{name}</span>
          <span className="block truncate text-xs text-subtle">
            {action === "logout" ? "Signing out…" : email}
          </span>
        </span>
        {session.status === "authenticated" ? (
          <button
            type="button"
            onClick={handleLogout}
            disabled={action !== null}
            aria-label="Sign out"
            title="Sign out"
            className={iconClass}
          >
            <LogOut className="size-4" aria-hidden="true" />
          </button>
        ) : session.status === "anonymous" ? (
          <Link
            href="/login"
            onClick={onNavigate}
            aria-label="Sign in"
            title="Sign in"
            className={iconClass}
          >
            <LogIn className="size-4" aria-hidden="true" />
          </Link>
        ) : session.status === "error" ? (
          <button
            type="button"
            disabled={action !== null}
            onClick={() => {
              setFailed(false);
              void refresh();
            }}
            aria-label="Retry session check"
            title="Retry session check"
            className={iconClass}
          >
            <RefreshCw className="size-4" aria-hidden="true" />
          </button>
        ) : null}
      </div>
      {session.status === "authenticated" && !session.user.emailConfirmed && (
        <Link
          href="/resend-confirmation"
          onClick={onNavigate}
          className="mt-2 block text-xs font-semibold text-brand-2 hover:underline"
        >
          Verify your email
        </Link>
      )}
      {failed && (
        <p role="alert" className="mt-2 text-xs text-destructive">
          Sign-out could not be confirmed. Check your session and try again if
          needed.
        </p>
      )}
    </div>
  );
}
