"use client";

import Link from "next/link";

import {
  ChevronLeft,
  ChevronRight,
  ArrowLeft,
  Plus,
  TriangleAlert,
} from "lucide-react";

import { PageHeader } from "@/components/layout/PageHeader";

import { EmptyState, Page, Select, Skeleton } from "@/components/shared";

import { Button } from "@/components/ui/button";

import {
  getPreviousWorkspacePage,
  getWorkspaceEmptyState,
  getWorkspacePaginationState,
  WORKSPACE_PAGE_SIZES,
} from "@/lib/workspace-listing";

import type {
  ListingRequest,
  ListingState,
} from "@/lib/workspace-listing-loader";

import WorkspaceCard from "./WorkspaceCard";

import { useRef, useState } from "react";
import { useRouter } from "next/navigation";
import { useWorkspace } from "@/context/WorkspaceContext";
import { useSessionOperation } from "@/hooks/useSessionOperation";

type Props = {
  state: ListingState;
  request: ListingRequest;
  onPageChange: (page: number) => void;
  onPageSizeChange: (pageSize: number) => void;
  onRetry: () => void;
};

export default function WorkspaceListingView({
  state,
  request,
  onPageChange,
  onPageSizeChange,
  onRetry,
}: Props) {
  const router = useRouter();

  const { begin } = useSessionOperation();

  const {
    state: contextState,
    activeWorkspace,
    pending,
    error: contextError,
    select,
    refresh,
  } = useWorkspace();

  const [selectingId, setSelectingId] = useState<string | null>(null);

  const selectionLock = useRef(false);

  const selectionDisabled =
    contextState.status !== "ready" || pending || selectingId !== null;

  async function handleSelectWorkspace(workspaceId: string) {
    if (selectionDisabled || selectionLock.current) {
      return;
    }

    const isCurrent = begin();

    if (!isCurrent) {
      return;
    }

    selectionLock.current = true;
    setSelectingId(workspaceId);

    try {
      const selected = await select(workspaceId);

      if (selected && isCurrent()) {
        router.push("/dashboard");
      }
    } finally {
      selectionLock.current = false;
      setSelectingId(null);
    }
  }

  const response = state.kind === "success" ? state.response : null;

  const pagination = response ? getWorkspacePaginationState(response) : null;
  const emptyState = response ? getWorkspaceEmptyState(response) : null;

  const requiresSessionCheck = state.kind === "failure" && state.recheckSession;

  function changePageSize(value: string) {
    const nextSize = Number(value);

    if (
      !requiresSessionCheck &&
      nextSize !== request.pageSize &&
      WORKSPACE_PAGE_SIZES.some((size) => size === nextSize)
    ) {
      onPageSizeChange(nextSize);
    }
  }

  return (
    <Page className="space-y-8">
      <PageHeader
        eyebrow="Workspace management"
        title="Your workspaces."
        description="Select a workspace to continue managing your content."
        action={
          <div className="flex flex-wrap items-center gap-3">
            {activeWorkspace && (
              <Button
                type="button"
                variant="outline"
                size="lg"
                disabled={selectionDisabled}
                onClick={() => {
                  void handleSelectWorkspace(activeWorkspace.id);
                }}
              >
                <ArrowLeft aria-hidden="true" />
                Dashboard
              </Button>
            )}
            <Button variant="brutal" size="lg" asChild>
              <Link href="/workspaces/new" prefetch={false}>
                <Plus aria-hidden="true" />
                Create workspace
              </Link>
            </Button>
          </div>
        }
      />

      <section aria-labelledby="workspace-list-title" className="space-y-5">
        <div className="flex flex-col gap-4 border-b border-border pb-4 sm:flex-row sm:items-end sm:justify-between">
          <div>
            <h2 id="workspace-list-title" className="editorial text-xl">
              Available workspaces
            </h2>

            <p
              role="status"
              aria-live="polite"
              aria-atomic="true"
              className="mt-2 text-xs text-muted-foreground"
            >
              {pagination
                ? pagination.summary
                : state.kind === "loading"
                  ? "Loading workspaces..."
                  : "Workspace list unavailable."}
            </p>
          </div>

          <fieldset
            disabled={requiresSessionCheck}
            className="flex min-w-0 flex-wrap items-center gap-3"
          >
            <legend className="sr-only">Workspace page size</legend>

            <span
              aria-hidden="true"
              className="text-xs font-medium text-muted-foreground"
            >
              Per page
            </span>

            <Select
              label="Workspaces per page"
              value={String(request.pageSize)}
              onChange={changePageSize}
              options={WORKSPACE_PAGE_SIZES.map((size) => ({
                value: String(size),
                label: `${size} per page`,
              }))}
            />
          </fieldset>
        </div>

        {contextState.status === "loading" && (
          <p role="status" className="text-sm text-muted-foreground">
            Checking workspace context...
          </p>
        )}

        {(contextError || contextState.status === "error") && (
          <div
            role="alert"
            className="space-y-3 rounded-lg border border-destructive bg-card p-4"
          >
            <div className="flex items-start gap-3">
              <TriangleAlert
                className="mt-0.5 size-5 shrink-0 text-destructive"
                aria-hidden="true"
              />

              <p className="text-sm text-foreground">
                {contextError ??
                  "Unable to load workspace context. Please try again."}
              </p>
            </div>

            {contextState.status === "error" && (
              <Button
                type="button"
                variant="outline"
                disabled={pending}
                onClick={() => void refresh()}
              >
                Retry workspace context
              </Button>
            )}
          </div>
        )}

        <div aria-busy={state.kind === "loading"}>
          {state.kind === "loading" && (
            <div
              aria-hidden="true"
              className="grid grid-cols-1 gap-5 sm:grid-cols-2 lg:grid-cols-3"
            >
              {[1, 2, 3].map((index) => (
                <div
                  key={index}
                  className="space-y-5 rounded-lg border border-border bg-card p-6"
                >
                  <Skeleton className="size-12 motion-reduce:animate-none" />
                  <Skeleton className="h-6 w-3/4 motion-reduce:animate-none" />
                  <div className="space-y-3 border-t border-border pt-4">
                    <Skeleton className="h-4 w-2/3 motion-reduce:animate-none" />
                    <Skeleton className="h-4 w-1/2 motion-reduce:animate-none" />
                  </div>
                </div>
              ))}
            </div>
          )}

          {state.kind === "failure" && (
            <div
              role="alert"
              className="space-y-4 rounded-lg border border-border bg-card p-6"
            >
              <TriangleAlert
                className="size-6 text-destructive"
                aria-hidden="true"
              />

              <h3 className="font-display text-lg font-semibold">
                Unable to load workspaces
              </h3>

              <p className="wrap-anywhere text-sm text-muted-foreground">
                {state.message}
              </p>

              <Button type="button" variant="outline" onClick={onRetry}>
                {state.recheckSession ? "Check session" : "Try again"}
              </Button>
            </div>
          )}

          {response && response.items.length > 0 && (
            <ul
              aria-label="Workspace list"
              className="grid grid-cols-1 gap-5 sm:grid-cols-2 lg:grid-cols-3"
            >
              {response.items.map((workspace) => (
                <li key={workspace.id} className="min-w-0">
                  <WorkspaceCard
                    workspace={workspace}
                    active={
                      activeWorkspace?.id.toLowerCase() ===
                      workspace.id.toLowerCase()
                    }
                    pending={selectingId === workspace.id}
                    disabled={selectionDisabled}
                    onSelect={(workspaceId) => {
                      void handleSelectWorkspace(workspaceId);
                    }}
                  />
                </li>
              ))}
            </ul>
          )}

          {emptyState?.kind === "no-memberships" && (
            <EmptyState
              title="No workspaces yet"
              description="You have no active workspace memberships. Create a workspace to get started."
              action={
                <Button variant="outline" asChild>
                  <Link href="/workspaces/new" prefetch={false}>
                    <Plus aria-hidden="true" />
                    Create your first workspace
                  </Link>
                </Button>
              }
            />
          )}

          {emptyState?.kind === "out-of-range" && (
            <EmptyState
              title="Page unavailable"
              description="The number of available workspace pages has changed."
              action={
                <Button
                  type="button"
                  variant="outline"
                  onClick={() => onPageChange(emptyState.targetPage)}
                >
                  Go to page {emptyState.targetPage}
                </Button>
              }
            />
          )}

          {emptyState?.kind === "empty-page" && (
            <EmptyState
              title="No workspaces on this page"
              description="The workspace list may have changed. Refresh this page to check again."
              action={
                <Button
                  type="button"
                  variant="outline"
                  onClick={() => onPageChange(emptyState.targetPage)}
                >
                  Refresh page
                </Button>
              }
            />
          )}
        </div>

        <nav
          aria-label="Workspace pagination"
          className="flex flex-col items-center justify-between gap-4 border-t border-border pt-5 sm:flex-row"
        >
          <Button
            type="button"
            variant="outline"
            disabled={!pagination?.canGoPrevious}
            aria-label="Previous workspace page"
            onClick={() => {
              if (response && pagination?.canGoPrevious) {
                onPageChange(getPreviousWorkspacePage(response));
              }
            }}
          >
            <ChevronLeft aria-hidden="true" />
            Previous
          </Button>

          <p
            aria-live="polite"
            aria-atomic="true"
            className="text-sm font-medium tabular-nums"
          >
            {pagination?.pageLabel ?? `Page ${request.page}`}
          </p>

          <Button
            type="button"
            variant="outline"
            disabled={!pagination?.canGoNext}
            aria-label="Next workspace page"
            onClick={() => {
              console.log("[DEBUG] Next clicked", {
                responsePage: response?.page,
                canGoNext: pagination?.canGoNext,
              });

              if (response && pagination?.canGoNext) {
                onPageChange(response.page + 1);
              }
            }}
          >
            Next
            <ChevronRight aria-hidden="true" />
          </Button>
        </nav>
      </section>
    </Page>
  );
}
