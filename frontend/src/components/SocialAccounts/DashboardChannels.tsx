"use client";

import Link from "next/link";
import { ArrowUpRight } from "lucide-react";

import { Badge } from "@/components/ui/badge";
import { Button } from "@/components/ui/button";

import SocialAccountStatus from "./SocialAccountStatus";
import { useSocialAccounts } from "./useSocialAccounts";

export default function DashboardChannels() {
  const { accounts, loading, error, reload, hasWorkspace } =
    useSocialAccounts();

  const connected = accounts.filter(
    (account) => account.status === "connected",
  ).length;

  return (
    <section>
      <div className="mb-4 flex items-center justify-between gap-3 border-b border-border pb-3">
        <h2 className="editorial text-xl">Channels</h2>

        <div className="flex items-center gap-3">
          {!loading && !error && hasWorkspace && (
            <Badge variant="outline">
              {connected}/{accounts.length}
            </Badge>
          )}

          <Link
            href="/social-accounts"
            className="inline-flex items-center gap-1 text-xs font-semibold hover:underline"
          >
            Manage
            <ArrowUpRight size={13} aria-hidden="true" />
          </Link>
        </div>
      </div>

      {loading ? (
        <p role="status" className="text-sm text-muted-foreground">
          Loading channels...
        </p>
      ) : error ? (
        <div role="alert" className="space-y-3">
          <p className="text-sm text-muted-foreground">
            Unable to load channels.
          </p>

          <Button type="button" variant="outline" size="sm" onClick={reload}>
            Try again
          </Button>
        </div>
      ) : !hasWorkspace ? (
        <p className="text-sm text-muted-foreground">
          Select a workspace to view channels.
        </p>
      ) : accounts.length === 0 ? (
        <p className="text-sm text-muted-foreground">No channels connected.</p>
      ) : (
        <ul className="space-y-3">
          {accounts.map((account) => (
            <li
              key={account.id}
              className="flex items-center justify-between gap-3 rounded-lg border border-border bg-card p-4"
            >
              <div className="min-w-0">
                <p className="text-sm font-semibold">YouTube</p>

                <p className="mt-1 truncate text-xs text-muted-foreground">
                  {account.displayName}
                </p>
              </div>

              <SocialAccountStatus status={account.status} />
            </li>
          ))}
        </ul>
      )}
    </section>
  );
}
