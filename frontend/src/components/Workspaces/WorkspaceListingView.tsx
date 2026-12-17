"use client";

import Link from "next/link";

import {
  ChevronLeft,
  ChevronRight,
  Loader2,
  Plus,
  TriangleAlert,
} from "lucide-react";

import { PageHeader } from "@/components/layout/PageHeader";

import { EmptyState, Page, Select } from "@/components/shared";

import { Button } from "@/components/ui/button";

import {
  getPreviousWorkspacePage,
  getWorkspacePaginationState,
  WORKSPACE_PAGE_SIZES,
} from "@/lib/workspace-listing";

import type {
  ListingRequest,
  ListingState,
} from "@/lib/workspace-listing-loader";

import WorkspaceCard from "./WorkspaceCard";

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
  const response = state.kind === "success" ? state.response : null;

  const pagination = response ? getWorkspacePaginationState(response) : null;

  const requiresSessionCheck = state.kind === "failure" && state.recheckSession;

  function changePageSize(value: string) {
    const nextSize = Number(value);

    if (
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
        description="Browse the workspaces you belong to."
        action={
          <Button variant="brutal" size="lg" asChild>
            <Link href="/workspaces/new" prefetch={false}>
              <Plus aria-hidden="true" />
              Create workspace
            </Link>
          </Button>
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

        <div aria-busy={state.kind === "loading"}>
          {state.kind === "loading" && (
            <div className="flex min-h-48 flex-col items-center justify-center gap-3 rounded-lg border border-border bg-card p-6">
              <Loader2
                className="size-6 animate-spin text-brand-2"
                aria-hidden="true"
              />

              <p className="text-sm text-muted-foreground">
                Loading workspaces...
              </p>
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
                  <WorkspaceCard workspace={workspace} />
                </li>
              ))}
            </ul>
          )}

          {response && response.items.length === 0 && (
            <EmptyState
              title="No workspaces on this page"
              description="There are no workspaces to display on the requested page."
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
