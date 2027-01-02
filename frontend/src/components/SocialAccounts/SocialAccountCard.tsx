import { ArrowUpRight, Link2, LoaderCircle } from "lucide-react";

import { PlatformBadge } from "../layout/PlatformBadge";
import { Button } from "../ui/button";
import SocialAccountStatus from "./SocialAccountStatus";

import type { SocialAccountResponse } from "@/types/platform/YouTubeOAuth";
import type { SocialAccountStatus as AccountStatus } from "@/types/platform/SocialAccountStatus";

type Props = {
  account: SocialAccountResponse | null;
  canConnect: boolean;
  connecting: boolean;
  onConnect: () => void;
};

const STATUS_DESCRIPTION: Record<AccountStatus, string> = {
  connected: "Your YouTube channel is connected to this workspace.",
  not_connected: "Connect your YouTube channel to authorize future publishing.",
  expired:
    "Your YouTube authorization has expired. Reconnect to restore access.",
  error: "The connection requires attention. Reconnect your channel.",
};

export default function SocialAccountCard({
  account,
  canConnect,
  connecting,
  onConnect,
}: Props) {
  const status = account?.status ?? "not_connected";

  const connected = status === "connected";

  return (
    <article className="flex min-w-0 flex-col overflow-hidden rounded-lg border border-border bg-card transition-colors hover:border-ink/40">
      <div className="flex items-start justify-between gap-3 border-b border-border p-5">
        <div className="flex min-w-0 flex-col gap-3">
          <p className="eyebrow">SOCIAL INTEGRATION</p>
          <PlatformBadge platform="youtube" />
        </div>

        <SocialAccountStatus status={status} />
      </div>

      <div className="flex-1 space-y-5 p-5">
        <div>
          <h2 className="font-display text-2xl font-bold">YouTube</h2>

          <p className="mt-1 text-[11px] font-semibold uppercase tracking-widest text-subtle">
            Channel
          </p>

          <p className="mt-2 wrap-break-word text-sm font-semibold">
            {account?.displayName ?? "No channel connected"}
          </p>

          {account && (
            <p className="mt-2 break-all font-mono text-xs text-muted-foreground">
              {account.providerAccountId}
            </p>
          )}
        </div>

        <p className="min-h-12 text-xs leading-6 text-muted-foreground">
          {STATUS_DESCRIPTION[status]}
        </p>

        {account?.lastVerifiedAtUtc && (
          <p className="text-xs text-muted-foreground">
            Last verified{" "}
            <time dateTime={account.lastVerifiedAtUtc}>
              {new Date(account.lastVerifiedAtUtc).toLocaleString()}
            </time>
          </p>
        )}

        {!canConnect && !connected && (
          <p className="rounded-md border border-border bg-secondary/30 p-3 text-xs text-muted-foreground">
            Only the workspace owner can connect a channel.
          </p>
        )}
      </div>

      <div className="border-t border-border p-5">
        {connected && account ? (
          <Button variant="outline" className="w-full" asChild>
            <a
              href={`https://www.youtube.com/channel/${encodeURIComponent(
                account.providerAccountId,
              )}`}
              target="_blank"
              rel="noopener noreferrer"
            >
              View channel
              <ArrowUpRight size={16} aria-hidden="true" />
            </a>
          </Button>
        ) : (
          <Button
            type="button"
            variant="brutal"
            className="w-full"
            disabled={!canConnect || connecting}
            aria-busy={connecting}
            onClick={onConnect}
          >
            {connecting ? (
              <LoaderCircle
                size={16}
                className="animate-spin"
                aria-hidden="true"
              />
            ) : (
              <Link2 size={16} aria-hidden="true" />
            )}

            {connecting
              ? "Connecting..."
              : account
                ? "Reconnect YouTube"
                : "Connect YouTube"}
          </Button>
        )}
      </div>
    </article>
  );
}
