"use client";

import { useState } from "react";

import Link from "next/link";

import {
  ArrowUpRight,
  ChevronLeft,
  ChevronRight,
  FileText,
  ImageIcon,
  LoaderCircle,
  Plus,
} from "lucide-react";

import { useWorkspace } from "@/context/WorkspaceContext";

import type { Platform } from "@/types/platform/Platform";

import type { PostWorkflowStatus } from "@/types/post/PostContracts";

import { EmptyState, Page } from "../shared";

import { PageHeader } from "../layout/PageHeader";
import { PlatformBadge } from "../layout/PlatformBadge";
import { StatusBadge } from "../layout/StatusBadge";

import { Button } from "../ui/button";

import useFilters from "./useFilters";
import Filters from "./Filters";

import { usePosts } from "./usePosts";

const PAGE_SIZE = 20;

function formatCreatedDate(value: string): string {
  return new Intl.DateTimeFormat("en-GB", {
    dateStyle: "medium",
    timeStyle: "short",
  }).format(new Date(value));
}

export function PostsPage() {
  const { state, activeWorkspace, contextVersion, pending } = useWorkspace();

  return (
    <Page>
      <PageHeader
        eyebrow="Content"
        title="Posts"
        description="From a first thought to the final publish. It all starts here."
        action={
          activeWorkspace && !pending ? (
            <Button variant="brutal" size="lg" asChild>
              <Link href="/posts/new">
                <Plus size={16} />
                Create post
              </Link>
            </Button>
          ) : undefined
        }
      />

      {state.status === "loading" || pending ? (
        <div
          role="status"
          className="flex items-center justify-center gap-2 py-12 text-muted-foreground"
        >
          <LoaderCircle size={18} className="animate-spin" />
          Loading workspace…
        </div>
      ) : !activeWorkspace || contextVersion === null ? (
        <EmptyState
          title="No active workspace."
          description="Select a workspace to view its posts."
        />
      ) : (
        <WorkspacePosts
          key={`${activeWorkspace.id}:${contextVersion}`}
          workspaceId={activeWorkspace.id}
          contextVersion={contextVersion}
        />
      )}
    </Page>
  );
}

function WorkspacePosts({
  workspaceId,
  contextVersion,
}: {
  workspaceId: string;
  contextVersion: number;
}) {
  const f = useFilters();

  const filterKey = JSON.stringify([f.search, f.status, f.platform]);

  return (
    <>
      <Filters f={f} postManagement />

      <PostResults
        key={filterKey}
        workspaceId={workspaceId}
        contextVersion={contextVersion}
        search={f.search}
        status={
          f.status === "draft" || f.status === "ready" ? f.status : undefined
        }
        platform={
          f.platform === "youtube" ||
          f.platform === "tiktok" ||
          f.platform === "instagram"
            ? f.platform
            : undefined
        }
      />
    </>
  );
}

function PostResults({
  workspaceId,
  contextVersion,
  search,
  status,
  platform,
}: {
  workspaceId: string;
  contextVersion: number;
  search: string;
  status?: PostWorkflowStatus;
  platform?: Platform;
}) {
  const [page, setPage] = useState(1);

  const { state, reload } = usePosts(workspaceId, contextVersion, {
    page,
    pageSize: PAGE_SIZE,
    search,
    status,
    platform,
  });

  if (state.status === "loading") {
    return (
      <div
        role="status"
        aria-live="polite"
        className="flex items-center justify-center gap-2 py-12 text-muted-foreground"
      >
        <LoaderCircle size={18} className="animate-spin" />
        Loading posts…
      </div>
    );
  }

  if (state.status === "error") {
    return (
      <div
        role="alert"
        className="space-y-4 rounded-lg border border-border p-6"
      >
        <div>
          <h2 className="font-semibold">Unable to load posts.</h2>

          <p className="mt-1 text-sm text-muted-foreground">{state.message}</p>
        </div>

        <Button variant="outline" onClick={reload}>
          Try again
        </Button>
      </div>
    );
  }

  const { items, totalItems, totalPages } = state.data;

  const hasFilters = Boolean(search.trim() || status || platform);

  const firstItem = items.length > 0 ? (page - 1) * PAGE_SIZE + 1 : 0;

  const lastItem = items.length > 0 ? firstItem + items.length - 1 : 0;

  return (
    <>
      <div className="flex flex-wrap gap-7 border-b border-border pb-5">
        <p className="text-xs text-muted-foreground">
          <strong className="mr-2 font-display text-2xl text-foreground">
            {totalItems}
          </strong>

          {hasFilters ? "Matching posts" : "All posts"}
        </p>
      </div>

      {items.length > 0 ? (
        <div className="table-wrap">
          <table className="data-table">
            <thead>
              <tr>
                {["Post", "Platforms", "Created", "Status", ""].map(
                  (heading, index) => (
                    <th key={index}>{heading}</th>
                  ),
                )}
              </tr>
            </thead>

            <tbody>
              {items.map((post) => (
                <tr key={post.id}>
                  <td>
                    <Link href={`/posts/${post.id}`} className="table-title">
                      <div
                        className="flex size-10 shrink-0 items-center justify-center rounded-md border border-border bg-muted text-muted-foreground"
                        aria-hidden="true"
                      >
                        {post.mediaAssetId ? (
                          <ImageIcon size={18} />
                        ) : (
                          <FileText size={18} />
                        )}
                      </div>

                      <div className="min-w-0">
                        <strong>{post.title}</strong>

                        <p>
                          {post.mediaAssetId
                            ? "Media attached"
                            : "No media attached"}
                        </p>
                      </div>
                    </Link>
                  </td>

                  <td data-label="Platforms">
                    <div className="flex gap-1">
                      {post.platforms.length > 0
                        ? post.platforms.map((platform) => (
                            <PlatformBadge
                              key={platform}
                              platform={platform}
                              showLabel={false}
                            />
                          ))
                        : "Not selected"}
                    </div>
                  </td>

                  <td
                    data-label="Created"
                    className="whitespace-nowrap text-subtle"
                  >
                    {formatCreatedDate(post.createdAtUtc)}
                  </td>

                  <td data-label="Status">
                    <StatusBadge status={post.workflowStatus} />
                  </td>

                  <td data-label="Actions">
                    <Button variant="ghost" size="iconSm" asChild>
                      <Link
                        aria-label={`View ${post.title}`}
                        href={`/posts/${post.id}`}
                      >
                        <ArrowUpRight size={16} />
                      </Link>
                    </Button>
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      ) : (
        <EmptyState
          title="No posts found."
          description={
            hasFilters
              ? "Try a different search or filter."
              : "Create your first post to get started."
          }
        />
      )}

      <div className="flex flex-wrap items-center justify-between gap-3 text-[11px] text-subtle">
        <span>
          {firstItem}–{lastItem} of {totalItems} posts
        </span>

        <span>Times shown in your local timezone</span>

        <div className="flex items-center gap-2">
          <Button
            variant="outline"
            size="sm"
            aria-label="Previous page"
            disabled={page <= 1}
            onClick={() => setPage((current) => current - 1)}
          >
            <ChevronLeft size={14} />
            Previous
          </Button>

          <span aria-live="polite">
            Page {page} of {Math.max(1, totalPages)}
          </span>

          <Button
            variant="outline"
            size="sm"
            aria-label="Next page"
            disabled={totalPages === 0 || page >= totalPages}
            onClick={() => setPage((current) => current + 1)}
          >
            Next
            <ChevronRight size={14} />
          </Button>
        </div>
      </div>
    </>
  );
}
