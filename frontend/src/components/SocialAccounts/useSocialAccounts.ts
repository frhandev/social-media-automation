"use client";

import { useEffect, useRef, useState } from "react";

import { useWorkspace } from "@/context/WorkspaceContext";
import { ApiError } from "@/lib/api/ApiError";

import { connectYouTube, getSocialAccounts } from "@/lib/api/social-accounts";

import type { SocialAccountResponse } from "@/types/platform/YouTubeOAuth";

type AccountsSnapshot = {
  key: string;
  accounts: SocialAccountResponse[];
  error: string | null;
};

function getErrorMessage(error: unknown): string {
  if (error instanceof ApiError) {
    switch (error.status) {
      case 400:
        return "The request could not be validated. Please try again.";

      case 401:
        return "Your session has expired. Please sign in again.";

      case 403:
        return "A verified workspace owner is required to connect YouTube.";

      case 404:
        return "The selected workspace is no longer available.";

      case 429:
        return "Too many requests. Please try again later.";

      case 503:
        return "YouTube integration is temporarily unavailable.";
    }
  }

  return "Unable to complete the request. Please try again.";
}

export function useSocialAccounts() {
  const { activeWorkspace, contextVersion, pending, state } = useWorkspace();

  const workspaceId = activeWorkspace?.id ?? null;

  const [revision, setRevision] = useState(0);

  const [snapshot, setSnapshot] = useState<AccountsSnapshot | null>(null);

  const [connectingKey, setConnectingKey] = useState<string | null>(null);

  const [actionError, setActionError] = useState<{
    key: string;
    message: string;
  } | null>(null);

  const actionController = useRef<AbortController | null>(null);

  const key =
    workspaceId && !pending
      ? `${workspaceId}:${contextVersion}:${revision}`
      : null;

  useEffect(() => {
    if (!key || !workspaceId) {
      return;
    }

    const controller = new AbortController();

    let active = true;

    void getSocialAccounts(workspaceId, controller.signal)
      .then((accounts) => {
        if (!active || controller.signal.aborted) {
          return;
        }

        setSnapshot({
          key,
          accounts,
          error: null,
        });
      })
      .catch((error: unknown) => {
        if (!active || controller.signal.aborted) {
          return;
        }

        setSnapshot({
          key,
          accounts: [],
          error: getErrorMessage(error),
        });
      });

    return () => {
      active = false;

      controller.abort();

      actionController.current?.abort();

      actionController.current = null;
    };
  }, [key, workspaceId]);

  const current = key && snapshot?.key === key ? snapshot : null;

  async function connect(): Promise<void> {
    if (
      !workspaceId ||
      !key ||
      pending ||
      activeWorkspace?.role !== "owner" ||
      actionController.current
    ) {
      return;
    }

    const controller = new AbortController();

    actionController.current = controller;

    setConnectingKey(key);

    setActionError(null);

    try {
      const url = await connectYouTube(workspaceId, controller.signal);

      if (
        controller.signal.aborted ||
        actionController.current !== controller
      ) {
        return;
      }

      window.location.assign(url);
    } catch (error: unknown) {
      if (!controller.signal.aborted) {
        setActionError({
          key,
          message: getErrorMessage(error),
        });
      }
    } finally {
      if (actionController.current === controller) {
        actionController.current = null;

        setConnectingKey(null);
      }
    }
  }

  function reload(): void {
    setRevision((value) => value + 1);
  }

  return {
    accounts: current?.accounts ?? [],
    loading: pending || state.status === "loading" || Boolean(key && !current),
    error: current?.error ?? null,
    actionError: actionError?.key === key ? actionError?.message : null,
    connecting: Boolean(key && connectingKey === key),
    canConnect: activeWorkspace?.role === "owner" && !pending,
    hasWorkspace: Boolean(workspaceId),
    connect,
    reload,
  };
}
