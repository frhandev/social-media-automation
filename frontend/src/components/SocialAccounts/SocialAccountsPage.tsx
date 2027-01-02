"use client";

import { useEffect, useState } from "react";

import {
  CheckCircle2,
  LoaderCircle,
  RefreshCw,
  ShieldAlert,
} from "lucide-react";

import { PageHeader } from "@/components/layout/PageHeader";
import { EmptyState, Page } from "@/components/shared";
import { Button } from "@/components/ui/button";

import SocialAccountCard from "./SocialAccountCard";
import SocialAccountsFilters from "./SocialAccountsFilters";
import { useSocialAccounts } from "./useSocialAccounts";

import type { SocialAccountsFilter } from "@/types/platform/SocialAccountsFilter";

type Feedback = {
  success: boolean;
  message: string;
};

function getFeedback(value: string): Feedback {
  switch (value) {
    case "connected":
      return {
        success: true,
        message: "YouTube authorization completed.",
      };

    case "denied":
      return {
        success: false,
        message: "YouTube authorization was cancelled.",
      };

    case "invalid_state":
    case "invalid_request":
      return {
        success: false,
        message:
          "The authorization request is no longer valid. Please try again.",
      };

    case "session_required":
      return {
        success: false,
        message: "Please sign in and connect your channel again.",
      };

    case "channel_unavailable":
      return {
        success: false,
        message: "A YouTube channel could not be identified for this account.",
      };

    case "offline_access_required":
      return {
        success: false,
        message: "Offline authorization was not granted. Please reconnect.",
      };

    case "provider_unavailable":
      return {
        success: false,
        message: "Google is temporarily unavailable. Please try again.",
      };

    case "conflict":
      return {
        success: false,
        message:
          "The connection changed during authorization. Please try again.",
      };

    default:
      return {
        success: false,
        message: "YouTube authorization could not be completed.",
      };
  }
}

export default function SocialAccountsPage() {
  const [filter, setFilter] = useState<SocialAccountsFilter>("all");

  const [feedback, setFeedback] = useState<Feedback | null>(null);

  const {
    accounts,
    loading,
    error,
    actionError,
    connecting,
    canConnect,
    hasWorkspace,
    connect,
    reload,
  } = useSocialAccounts();

  useEffect(() => {
    const url = new URL(window.location.href);

    const result = url.searchParams.get("youtube");

    if (!result) {
      return;
    }

    url.searchParams.delete("youtube");

    window.history.replaceState(
      window.history.state,
      "",
      `${url.pathname}${url.search}${url.hash}`,
    );

    queueMicrotask(() => {
      setFeedback(getFeedback(result));
    });
  }, []);

  const connectedCount = accounts.filter(
    (account) => account.status === "connected",
  ).length;

  const attentionCount = accounts.filter(
    (account) => account.status !== "connected",
  ).length;

  const filteredAccounts = accounts.filter((account) => {
    if (filter === "connected") {
      return account.status === "connected";
    }

    if (filter === "attention") {
      return account.status !== "connected";
    }

    return true;
  });

  return (
    <Page>
      <PageHeader
        eyebrow="Workspace integrations"
        title="Social accounts"
        description="Connect and monitor the channels available to your workspace."
      />

      {feedback && (
        <div
          role={feedback.success ? "status" : "alert"}
          className="flex items-center justify-between gap-4 rounded-lg border border-border bg-card p-4"
        >
          <p className="text-sm">{feedback.message}</p>

          <Button
            type="button"
            variant="outline"
            size="sm"
            onClick={() => setFeedback(null)}
          >
            Dismiss
          </Button>
        </div>
      )}

      {loading ? (
        <div
          role="status"
          className="flex items-center gap-3 rounded-lg border border-border p-6"
        >
          <LoaderCircle size={18} className="animate-spin" aria-hidden="true" />
          Loading connected accounts...
        </div>
      ) : !hasWorkspace ? (
        <EmptyState
          title="No workspace selected"
          description="Select a workspace to manage social accounts."
        />
      ) : error ? (
        <div
          role="alert"
          className="space-y-4 rounded-lg border border-border p-6"
        >
          <p className="text-sm">{error}</p>

          <Button type="button" variant="outline" onClick={reload}>
            <RefreshCw size={16} aria-hidden="true" />
            Try again
          </Button>
        </div>
      ) : (
        <>
          {actionError && (
            <p
              role="alert"
              className="rounded-lg border border-destructive/40 p-4 text-sm text-destructive"
            >
              {actionError}
            </p>
          )}

          <section
            aria-label="Account overview"
            className="grid gap-4 sm:grid-cols-2"
          >
            <div className="flex items-center justify-between gap-4 rounded-lg border border-border bg-card p-6">
              <div>
                <p className="eyebrow mb-3">CONNECTED ACCOUNTS</p>

                <p className="font-display text-5xl font-bold tabular-nums">
                  {connectedCount}
                </p>

                <p className="mt-2 text-xs text-muted-foreground">
                  Active channel connections
                </p>
              </div>

              <div className="grid size-13 shrink-0 place-items-center rounded-lg bg-brand">
                <CheckCircle2
                  size={24}
                  className="text-ink"
                  aria-hidden="true"
                />
              </div>
            </div>

            <div className="flex items-center justify-between gap-4 rounded-lg border border-border bg-card p-6">
              <div>
                <p className="eyebrow mb-3">NEEDS ATTENTION</p>

                <p className="font-display text-5xl font-bold tabular-nums">
                  {attentionCount}
                </p>

                <p className="mt-2 text-xs text-muted-foreground">
                  Connections requiring action
                </p>
              </div>

              <ShieldAlert
                size={24}
                className="text-muted-foreground"
                aria-hidden="true"
              />
            </div>
          </section>

          <section className="space-y-5">
            <div className="flex flex-wrap items-center justify-between gap-4">
              <div>
                <h2 className="editorial text-xl">Platform connections</h2>

                <p className="mt-2 text-xs text-muted-foreground">
                  {filteredAccounts.length} of {accounts.length} accounts
                </p>
              </div>

              <SocialAccountsFilters value={filter} onChange={setFilter} />
            </div>

            {accounts.length === 0 && filter === "all" ? (
              <div className="grid gap-5 md:grid-cols-2 xl:grid-cols-3">
                <SocialAccountCard
                  account={null}
                  canConnect={canConnect}
                  connecting={connecting}
                  onConnect={() => void connect()}
                />
              </div>
            ) : filteredAccounts.length > 0 ? (
              <div className="grid gap-5 md:grid-cols-2 xl:grid-cols-3">
                {filteredAccounts.map((account) => (
                  <SocialAccountCard
                    key={account.id}
                    account={account}
                    canConnect={canConnect}
                    connecting={connecting}
                    onConnect={() => void connect()}
                  />
                ))}
              </div>
            ) : (
              <EmptyState
                title="No matching accounts"
                description="No accounts match the selected filter."
              />
            )}

            <Button
              type="button"
              variant="outline"
              disabled={connecting}
              onClick={reload}
            >
              <RefreshCw size={16} aria-hidden="true" />
              Refresh status
            </Button>
          </section>
        </>
      )}
    </Page>
  );
}
