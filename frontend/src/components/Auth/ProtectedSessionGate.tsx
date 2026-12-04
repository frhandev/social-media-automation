"use client";

import { useEffect, useState, type ReactNode } from "react";
import Link from "next/link";
import { LockKeyhole } from "lucide-react";
import { useAuth } from "@/context/AuthContext";
import { Button } from "@/components/ui/button";
import { decideClientAccess, SIGN_IN_PATH } from "@/lib/route-guard";

export default function ProtectedSessionGate({ serverUserId, children }: {
  serverUserId: string;
  children: ReactNode;
}) {
  const { session, action, refresh } = useAuth();
  const decision = decideClientAccess(session, serverUserId);
  // Retain mounted draft state during ordinary rechecks only. A rejected or
  // different identity unmounts the application subtree.
  const [admitted, setAdmitted] = useState(false);
  if (decision === "allow" && !admitted) setAdmitted(true);
  if (decision !== "allow" && decision !== "checking" && admitted) setAdmitted(false);

  useEffect(() => {
    if (decision === "sign-in") window.location.replace(SIGN_IN_PATH);
    if (decision === "reload") window.location.reload();
  }, [decision]);

  const showChildren = decision === "allow";
  const retainChildren = showChildren || (admitted && decision === "checking");
  return (
    <>
      {retainChildren && <div key={serverUserId} hidden={!showChildren}>{children}</div>}
      {!showChildren && (
        <div className="flex min-h-dvh items-center justify-center bg-background px-5 py-10">
          <section aria-labelledby="session-gate-title" className="w-full max-w-md rounded-lg border border-border bg-card p-6 sm:p-8">
            <LockKeyhole className="mb-4 size-6 text-brand-2" aria-hidden="true" />
            <p className="eyebrow">ACCOUNT ACCESS</p>
            <h1 id="session-gate-title" className="mt-3 font-display text-2xl font-bold">
              {decision === "retry" ? "Session unavailable." :
                decision === "sign-in" ? "Sign in required." : "Checking your session…"}
            </h1>
            <p role={decision === "retry" ? "alert" : "status"} className="mt-3 text-sm leading-7 text-muted-foreground">
              {decision === "retry" ? "We could not verify your session. Check your connection and try again." :
                decision === "sign-in" ? "Your session is no longer authenticated. Opening sign in…" :
                action === "logout" ? "Signing out…" : "Verifying your account before displaying the workspace."}
            </p>
            {decision === "retry" && (
              <div className="mt-6 space-y-3">
                <Button type="button" variant="brutal" className="w-full" onClick={() => void refresh()} disabled={action !== null}>Retry session check</Button>
                <Button asChild variant="outline" className="w-full"><Link href="/login">Go to sign in</Link></Button>
              </div>
            )}
            {decision === "sign-in" && <Link href="/login" className="mt-5 block text-sm font-semibold text-brand-2 underline">Continue to sign in</Link>}
          </section>
        </div>
      )}
    </>
  );
}
