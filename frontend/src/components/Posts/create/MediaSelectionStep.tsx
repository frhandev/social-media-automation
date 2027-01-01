"use client";

import { useEffect, useState } from "react";

import Link from "next/link";

import {
  Check,
  ArrowUpRight,
  ChevronLeft,
  ChevronRight,
  LoaderCircle,
  Search,
} from "lucide-react";

import {
  listMedia,
  type MediaResponse,
  type MediaListResponse,
} from "@/lib/api/media";

import { SectionTitle, sizeLabel } from "@/components/shared";

import { Button } from "@/components/ui/button";
import { StatusBadge } from "@/components/layout/StatusBadge";
import { cn } from "@/lib/utils";

import WizardMediaPreview from "./WizardMediaPreview";

type Props = {
  workspaceId: string;
  selectedMedia: MediaResponse | null;
  onSelect: (media: MediaResponse | null) => void;
};

type State =
  | { status: "loading" }
  | { status: "error" }
  | {
      status: "ready";
      data: MediaListResponse;
    };

const PAGE_SIZE = 8;

export default function MediaSelectionStep({
  workspaceId,
  selectedMedia,
  onSelect,
}: Props) {
  const [search, setSearch] = useState("");

  const [filter, setFilter] = useState<"all" | "image" | "video">("all");

  const [page, setPage] = useState(1);

  return (
    <div className="editor-layout">
      <section className="min-w-0">
        <SectionTitle>Start with the visual</SectionTitle>

        <div className="search-field mb-5">
          <Search size={16} />

          <input
            aria-label="Search media"
            placeholder="Search media library..."
            value={search}
            maxLength={255}
            onChange={(event) => {
              setSearch(event.target.value);
              setPage(1);
            }}
          />
        </div>

        <select
          aria-label="Filter media type"
          className="form-control mb-5"
          value={filter}
          onChange={(event) => {
            const value = event.target.value;

            if (value === "all" || value === "image" || value === "video") {
              setFilter(value);
              setPage(1);
            }
          }}
        >
          <option value="all">All media</option>
          <option value="image">Images</option>
          <option value="video">Videos</option>
        </select>

        <MediaResults
          key={JSON.stringify([workspaceId, search, filter, page])}
          workspaceId={workspaceId}
          search={search}
          filter={filter}
          page={page}
          selectedMedia={selectedMedia}
          onSelect={onSelect}
          onPageChange={setPage}
        />

        <p className="mt-5 text-xs leading-6 text-muted-foreground">
          Media is optional for drafts.{" "}
          <Link href="/media" className="font-semibold underline">
            Open Media Library
          </Link>
        </p>
      </section>

      <aside className="min-w-0">
        <SectionTitle>Selected Media</SectionTitle>

        {selectedMedia ? (
          <div className="overflow-hidden rounded-lg border border-border bg-card">
            <WizardMediaPreview media={selectedMedia} playback />

            <div className="space-y-4 p-5">
              <p className="break-all text-sm font-semibold">
                {selectedMedia.originalFileName}
              </p>

              <StatusBadge status="ready" />

              <dl className="space-y-2 text-xs text-muted-foreground">
                <div className="flex justify-between">
                  <dt>Type</dt>
                  <dd className="capitalize">{selectedMedia.mediaType}</dd>
                </div>

                <div className="flex justify-between">
                  <dt>Format</dt>
                  <dd>{selectedMedia.mimeType}</dd>
                </div>

                <div className="flex justify-between">
                  <dt>Size</dt>
                  <dd>{sizeLabel(selectedMedia.sizeBytes)}</dd>
                </div>
              </dl>

              <Button
                type="button"
                variant="ghost"
                size="sm"
                onClick={() => onSelect(null)}
              >
                Remove selection
              </Button>
            </div>
          </div>
        ) : (
          <div className="empty-state min-h-64">
            <p className="font-display text-lg font-semibold">
              Choose your media
            </p>

            <p>Select an image or video, or continue without media.</p>
          </div>
        )}
      </aside>
    </div>
  );
}

function MediaResults({
  workspaceId,
  search,
  filter,
  page,
  selectedMedia,
  onSelect,
  onPageChange,
}: Props & {
  search: string;
  filter: "all" | "image" | "video";
  page: number;
  onPageChange: (page: number) => void;
}) {
  const [state, setState] = useState<State>({
    status: "loading",
  });

  const [retry, setRetry] = useState(0);

  useEffect(() => {
    const controller = new AbortController();

    const timer = window.setTimeout(() => {
      void listMedia(
        workspaceId,
        {
          page,
          pageSize: PAGE_SIZE,
          search: search.trim() || undefined,
          type: filter === "all" ? undefined : filter,
        },
        controller.signal,
      )
        .then((data) => {
          if (!controller.signal.aborted) {
            setState({
              status: "ready",
              data,
            });
          }
        })
        .catch(() => {
          if (!controller.signal.aborted) {
            setState({
              status: "error",
            });
          }
        });
    }, 300);

    return () => {
      window.clearTimeout(timer);
      controller.abort();
    };
  }, [workspaceId, search, filter, page, retry]);

  if (state.status === "loading") {
    return (
      <div
        role="status"
        className="flex items-center justify-center gap-2 py-10 text-sm text-muted-foreground"
      >
        <LoaderCircle size={18} className="animate-spin" />
        Loading media…
      </div>
    );
  }

  if (state.status === "error") {
    return (
      <div className="space-y-3">
        <p role="alert" className="error-note">
          Unable to load the media library.
        </p>

        <Button
          type="button"
          variant="outline"
          size="sm"
          onClick={() => {
            setState({ status: "loading" });
            setRetry((previous) => previous + 1);
          }}
        >
          Try again
        </Button>
      </div>
    );
  }

  const { items, totalPages } = state.data;

  return (
    <div className="space-y-5">
      {items.length > 0 ? (
        <div className="media-picker-grid grid grid-cols-1 gap-4 sm:grid-cols-2">
          {items.map((media) => {
            const selected = selectedMedia?.id === media.id;

            return (
              <button
                key={media.id}
                type="button"
                aria-pressed={selected}
                onClick={() => onSelect(selected ? null : media)}
                className={cn(
                  "media-card text-left",
                  selected && "is-selected",
                )}
              >
                <div className="relative">
                  <WizardMediaPreview media={media} />

                  <span className={cn("media-select", selected && "bg-brand")}>
                    {selected ? (
                      <Check size={15} />
                    ) : (
                      <ArrowUpRight size={15} />
                    )}
                  </span>
                </div>

                <div className="p-4">
                  <h3 className="truncate text-sm font-semibold">
                    {media.originalFileName}
                  </h3>

                  <p className="mb-3 mt-1 text-xs text-subtle">
                    {media.mimeType}
                    {" · "}
                    {sizeLabel(media.sizeBytes)}
                  </p>

                  <StatusBadge status="ready" />
                </div>
              </button>
            );
          })}
        </div>
      ) : (
        <p className="text-sm text-muted-foreground">
          No matching media found.
        </p>
      )}

      {(totalPages > 1 || page > 1) && (
        <div className="flex items-center justify-between gap-2">
          <Button
            type="button"
            variant="outline"
            size="sm"
            disabled={page <= 1}
            onClick={() => onPageChange(page - 1)}
          >
            <ChevronLeft size={16} />
            Previous
          </Button>

          <p className="text-xs text-subtle">
            Page {page} of {Math.max(1, totalPages)}
          </p>

          <Button
            type="button"
            variant="outline"
            size="sm"
            disabled={page >= totalPages}
            onClick={() => onPageChange(page + 1)}
          >
            Next
            <ChevronRight size={16} />
          </Button>
        </div>
      )}
    </div>
  );
}
