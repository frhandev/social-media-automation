"use client";

import { useEffect, useState } from "react";

import { useAuth } from "@/context/AuthContext";

import type { Session } from "@/lib/auth-session";

import {
  canLoadWorkspaceListing,
  selectListingState,
  WorkspaceListingLoader,
  type CompletedListing,
  type ListingRequest,
} from "@/lib/workspace-listing-loader";

import WorkspaceListingView from "./WorkspaceListingView";

type Props = {
  serverUserId: string;
};

type AuthenticatedSession = Extract<Session, { status: "authenticated" }>;

type ContentProps = {
  session: AuthenticatedSession;
  request: ListingRequest;
  onPageChange: (page: number) => void;
  onPageSizeChange: (pageSize: number) => void;
  onRetry: () => void;
  onRecheckSession: () => void;
};

function WorkspaceListingContent({
  session,
  request,
  onPageChange,
  onPageSizeChange,
  onRetry,
  onRecheckSession,
}: ContentProps) {
  const [loader] = useState(() => new WorkspaceListingLoader());

  const [completed, setCompleted] = useState<CompletedListing | null>(null);

  useEffect(() => {
    console.log("[DEBUG] Loading listing:", request);
    let disposed = false;

    void loader.start(request).then((result) => {
      if (disposed || result.kind === "cancelled") {
        return;
      }

      setCompleted({
        request,
        session,
        result,
      });
    });

    return () => {
      disposed = true;

      loader.cancel();
    };
  }, [loader, request, session]);

  const state = selectListingState(completed, request, session);

  function handleRetry() {
    if (state.kind !== "failure") return;

    if (state.recheckSession) {
      onRecheckSession();

      return;
    }

    onRetry();
  }

  return (
    <WorkspaceListingView
      state={state}
      request={request}
      onPageChange={onPageChange}
      onPageSizeChange={onPageSizeChange}
      onRetry={handleRetry}
    />
  );
}

export default function WorkspaceListing({ serverUserId }: Props) {
  const { session, action, refresh } = useAuth();

  const [request, setRequest] = useState<ListingRequest>({
    page: 1,
    pageSize: 20,
  });

  if (!canLoadWorkspaceListing(session, action, serverUserId)) {
    return null;
  }

  function handlePageChange(page: number) {
    console.log("[DEBUG] Page change:", page);

    setRequest((previous) => ({
      ...previous,
      page,
    }));
  }

  function handlePageSizeChange(pageSize: number) {
    setRequest({
      page: 1,
      pageSize,
    });
  }

  function handleRetry() {
    setRequest((previous) => ({
      ...previous,
    }));
  }

  function handleRecheckSession() {
    void refresh(true);
  }

  return (
    <WorkspaceListingContent
      session={session}
      request={request}
      onPageChange={handlePageChange}
      onPageSizeChange={handlePageSizeChange}
      onRetry={handleRetry}
      onRecheckSession={handleRecheckSession}
    />
  );
}
