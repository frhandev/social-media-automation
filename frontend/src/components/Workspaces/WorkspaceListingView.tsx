"use client";

import Link from "next/link";

import { ChevronLeft, ChevronRight, Plus } from "lucide-react";

import { PageHeader } from "@/components/layout/PageHeader";

import { EmptyState, Page, Select } from "@/components/shared";

import { Button } from "@/components/ui/button";

import type { WorkspaceListResponse } from "@/lib/api/workspaces";

import {
  getWorkspacePaginationState,
  WORKSPACE_PAGE_SIZES,
} from "@/lib/workspace-listing";

import WorkspaceCard from "./WorkspaceCard";

type Props = {
  response: WorkspaceListResponse;
  onPageChange: (page: number) => void;
  onPageSizeChange: (pageSize: number) => void;
  preview?: boolean;
};

export default function WorkspaceListingView({
  response,
  onPageChange,
  onPageSizeChange,
  preview = false,
}: Props) {
  const { items, page, pageSize } = response;

  const pagination = getWorkspacePaginationState(response);

  function changePageSize(value: string) {
    const nextSize = Number(value);

    if (WORKSPACE_PAGE_SIZES.some((size) => size === nextSize)) {
      onPageSizeChange(nextSize);
    }
  }

  return (
    <Page className="space-y-8">
      <PageHeader
        eyebrow="Workspace management"
        title="Your workspaces."
        description={
          preview
            ? "Preview the workspace directory using sample data."
            : "Browse the workspaces you belong to."
        }
        action={
          <Button variant="brutal" size="lg" asChild>
            <Link href="/workspaces/new" prefetch={false}>
              <Plus aria-hidden="true" />
              Create workspace
            </Link>
          </Button>
        }
      />

      {preview && (
        <section
          aria-label="Preview information"
          className="rounded-lg border border-dashed border-border bg-secondary/30 p-4"
        >
          <p className="text-sm font-semibold">Workspace directory preview</p>

          <p className="mt-2 text-xs leading-6 text-muted-foreground">
            These are sample workspaces, not your actual memberships. Live data
            and workspace switching are not connected yet.
          </p>
        </section>
      )}

      <section aria-labelledby="workspace-list-title" className="space-y-5">
        <div className="flex flex-col gap-4 border-b border-border pb-4 sm:flex-row sm:items-end sm:justify-between">
          <div>
            <h2 id="workspace-list-title" className="editorial text-xl">
              {preview ? "Preview workspaces" : "Available workspaces"}
            </h2>

            <p
              role="status"
              aria-live="polite"
              aria-atomic="true"
              className="mt-2 text-xs text-muted-foreground"
            >
              {pagination.summary}
            </p>
          </div>

          <div className="flex flex-wrap items-center gap-3">
            <span
              aria-hidden="true"
              className="text-xs font-medium text-muted-foreground"
            >
              Per page
            </span>

            <Select
              label="Workspaces per page"
              value={String(pageSize)}
              onChange={changePageSize}
              options={WORKSPACE_PAGE_SIZES.map((size) => ({
                value: String(size),
                label: `${size} per page`,
              }))}
            />
          </div>
        </div>

        {items.length > 0 ? (
          <ul
            aria-label="Workspace list"
            className="grid grid-cols-1 gap-5 sm:grid-cols-2 lg:grid-cols-3"
          >
            {items.map((workspace) => (
              <li key={workspace.id} className="min-w-0">
                <WorkspaceCard workspace={workspace} />
              </li>
            ))}
          </ul>
        ) : (
          <EmptyState
            title="No workspaces on this page"
            description="There are no workspaces to display on the requested page."
          />
        )}

        <nav
          aria-label="Workspace pagination"
          className="flex flex-col items-center justify-between gap-4 border-t border-border pt-5 sm:flex-row"
        >
          <Button
            type="button"
            variant="outline"
            onClick={() => onPageChange(page - 1)}
            disabled={!pagination.canGoPrevious}
            aria-label="Previous workspace page"
          >
            <ChevronLeft aria-hidden="true" />
            Previous
          </Button>

          <p
            aria-live="polite"
            aria-atomic="true"
            className="text-sm font-medium tabular-nums"
          >
            {pagination.pageLabel}
          </p>

          <Button
            type="button"
            variant="outline"
            onClick={() => onPageChange(page + 1)}
            disabled={!pagination.canGoNext}
            aria-label="Next workspace page"
          >
            Next
            <ChevronRight aria-hidden="true" />
          </Button>
        </nav>
      </section>
    </Page>
  );
}
