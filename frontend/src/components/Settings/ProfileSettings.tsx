"use client";

import Link from "next/link";
import { Save, UserRound } from "lucide-react";
import { useAuth } from "@/context/AuthContext";
import { sessionIdentity } from "@/lib/auth-session";
import { Button } from "@/components/ui/button";
import { Input } from "@/components/ui/input";
import { Label } from "@/components/ui/label";
import { Badge } from "@/components/ui/badge";

export default function ProfileSettings() {
  const { session, refresh } = useAuth();
  const identity = sessionIdentity(session);
  return (
    <section aria-labelledby="profile-heading" className="space-y-6">
      <div className="flex flex-wrap items-start justify-between gap-3">
        <div>
          <p className="eyebrow mb-2">PERSONAL INFORMATION</p>
          <h2 id="profile-heading" className="font-display text-2xl font-bold">
            Profile settings
          </h2>
          <p className="mt-2 text-sm text-muted-foreground">
            Account details associated with your profile.
          </p>
        </div>
        <Badge variant="outline">Read-only profile</Badge>
      </div>
      <div className="panel space-y-6">
        <div className="flex items-center gap-4 border-b border-border pb-6">
          <div className="flex size-16 shrink-0 items-center justify-center rounded-xl border-2 border-ink bg-brand font-display text-xl font-bold text-ink shadow-brutal-xs">
            {identity.initials}
          </div>
          <div className="min-w-0">
            <p className="wrap-break-word font-display text-lg font-bold">
              {identity.name}
            </p>
            <p className="mt-1 wrap-break-word text-xs text-subtle">
              {identity.email}
            </p>
            <p className="mt-2 text-[11px] text-muted-foreground">
              Profile photo management is not available yet.
            </p>
          </div>
        </div>
        {session.status === "authenticated" ? (
          <div className="space-y-5">
            <div className="space-y-2">
              <Label htmlFor="profile-full-name">Full name</Label>
              <Input
                id="profile-full-name"
                value={session.user.fullName}
                readOnly
              />
            </div>
            <div className="space-y-2">
              <Label htmlFor="profile-email">Email address</Label>
              <Input
                id="profile-email"
                type="email"
                value={session.user.email}
                readOnly
              />
            </div>
            <div className="rounded-md border border-border bg-secondary/40 p-4">
              <div className="flex items-start gap-3">
                <UserRound
                  size={17}
                  className="mt-0.5 shrink-0"
                  aria-hidden="true"
                />
                <div>
                  <p className="text-sm font-semibold">
                    {session.user.emailConfirmed
                      ? "Email verified"
                      : "Email not verified"}
                  </p>
                  {!session.user.emailConfirmed && (
                    <Link
                      href="/resend-confirmation"
                      className="mt-2 block text-xs font-semibold text-brand-2 hover:underline"
                    >
                      Request verification link
                    </Link>
                  )}
                  <p className="mt-1 text-xs leading-6 text-muted-foreground">
                    Profile updates are not implemented yet.
                  </p>
                </div>
              </div>
            </div>
            <div className="flex justify-end border-t border-border pt-5">
              <Button type="button" variant="brutal" disabled>
                <Save size={15} />
                Save changes
              </Button>
            </div>
          </div>
        ) : session.status === "anonymous" ? (
          <Button asChild variant="brutal">
            <Link href="/login">Sign in</Link>
          </Button>
        ) : session.status === "error" ? (
          <Button
            type="button"
            variant="outline"
            onClick={() => void refresh()}
          >
            Retry session check
          </Button>
        ) : (
          <p role="status" className="text-sm text-muted-foreground">
            Checking your session…
          </p>
        )}
      </div>
    </section>
  );
}
