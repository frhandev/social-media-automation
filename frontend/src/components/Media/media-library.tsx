"use client";

import { useEffect, useRef, useState, type FormEvent } from "react";

import { Film, ImageIcon, Loader2, Search, Upload } from "lucide-react";

import { useAuth, useAuthStore } from "@/context/AuthContext";

import { useWorkspace } from "@/context/WorkspaceContext";

import { PageHeader } from "@/components/layout/PageHeader";

import { EmptyState, Modal, Page, Skeleton, Tabs } from "@/components/shared";

import { Button } from "@/components/ui/button";

import {
  listMedia,
  removeMedia,
  uploadMedia,
  validateMediaFile,
  type MediaListRequest,
  type MediaListResponse,
  type MediaResponse,
  type MediaType,
} from "@/lib/api/media";

import { ApiError } from "@/lib/api/ApiError";

import type Media from "@/types/media/Media";

import MediaCard from "./MediaCard";

import MediaDetails from "./MediaDetails";

import UploadArea from "./UploadArea";

type ListState =
  | { status: "loading" }
  | { status: "error"; message: string }
  | {
      status: "ready";
      data: MediaListResponse;
    };

const PAGE_SIZE = 20;

function toCardMedia(media: MediaResponse): Media {
  return {
    id: media.id,
    filename: media.originalFileName,
    type: media.mediaType,
    format: media.mimeType,
    width: 0,
    height: 0,
    sizeBytes: media.sizeBytes,
    uploadedAt: media.createdAtUtc,
    status: "ready",
    tone: "sand",
  };
}

function errorMessage(error: unknown): string {
  if (error instanceof RangeError) {
    return error.message;
  }

  if (error instanceof ApiError) {
    switch (error.status) {
      case 400:
        return "Check the request and try again.";

      case 401:
        return "Your session is no longer available.";

      case 403:
        return "You do not have permission for this operation.";

      case 404:
        return "The workspace or media is no longer available.";

      case 413:
        return "The file exceeds the upload limit.";

      case 415:
        return "The file format or content is invalid.";

      case 429:
        return "Too many requests. Try again later.";
    }
  }

  return "The operation could not be confirmed. Reload before retrying.";
}

export default function MediaLibrary() {
  const { session, action } = useAuth();

  const { state, activeWorkspace, contextVersion, pending } = useWorkspace();

  if (
    session.status !== "authenticated" ||
    action !== null ||
    state.status !== "ready" ||
    pending ||
    !activeWorkspace ||
    contextVersion === null
  ) {
    return <p role="status">Checking your workspace...</p>;
  }

  return (
    <WorkspaceMediaLibrary
      key={`${session.user.id}:${activeWorkspace.id}:${contextVersion}`}
      workspaceId={activeWorkspace.id}
      sessionKey={session}
      canManage={activeWorkspace.role === "owner"}
    />
  );
}

function WorkspaceMediaLibrary({
  workspaceId,
  sessionKey,
  canManage,
}: {
  workspaceId: string;
  sessionKey: object;
  canManage: boolean;
}) {
  const authStore = useAuthStore();

  const { refresh: refreshWorkspace } = useWorkspace();

  const [search, setSearch] = useState("");

  const [query, setQuery] = useState<MediaListRequest>({
    page: 1,
    pageSize: PAGE_SIZE,
  });

  const [list, setList] = useState<ListState>({
    status: "loading",
  });

  const [revision, setRevision] = useState(0);

  const [selected, setSelected] = useState<MediaResponse | null>(null);

  const [uploadOpen, setUploadOpen] = useState(false);

  const [busy, setBusy] = useState(false);

  const [message, setMessage] = useState("");

  const [mutationError, setMutationError] = useState("");

  const listRequest = useRef<AbortController | null>(null);

  const mutationRequest = useRef<AbortController | null>(null);

  useEffect(() => {
    const controller = new AbortController();

    listRequest.current = controller;

    const timer = setTimeout(() => controller.abort(), 15_000);

    function isCurrent() {
      const current = authStore.getSnapshot();

      return (
        listRequest.current === controller &&
        current.session === sessionKey &&
        current.action === null
      );
    }

    async function load() {
      try {
        const data = await listMedia(workspaceId, query, controller.signal);

        if (!isCurrent()) return;

        setList({
          status: "ready",
          data,
        });
      } catch (error) {
        if (!isCurrent()) return;

        setList({
          status: "error",
          message: errorMessage(error),
        });

        if (error instanceof ApiError && error.status === 401) {
          void authStore.refresh(true);
        }
      } finally {
        clearTimeout(timer);

        if (listRequest.current === controller) {
          listRequest.current = null;
        }
      }
    }

    void load();

    return () => {
      clearTimeout(timer);

      if (listRequest.current === controller) {
        listRequest.current = null;
      }

      controller.abort();
    };
  }, [workspaceId, query, revision, sessionKey, authStore]);

  useEffect(() => {
    console.log("[MEDIA] Mutation lifecycle started");

    return () => {
      console.warn("[MEDIA] Mutation lifecycle cleanup");

      const controller = mutationRequest.current;

      mutationRequest.current = null;

      controller?.abort();
    };
  }, [workspaceId, sessionKey]);

  function resetList() {
    const controller = listRequest.current;

    listRequest.current = null;

    controller?.abort();

    setSelected(null);

    setList({ status: "loading" });
  }

  function changeQuery(next: MediaListRequest) {
    if (mutationRequest.current) return;

    resetList();

    setQuery(next);

    setMessage("");

    setMutationError("");
  }

  function reloadList() {
    resetList();

    setRevision((value) => value + 1);
  }

  function submitSearch(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();

    changeQuery({
      ...query,
      page: 1,
      search: search.trim() || undefined,
    });
  }

  function changeFilter(filter: string) {
    const type: MediaType | undefined =
      filter === "Images" ? "image" : filter === "Videos" ? "video" : undefined;

    changeQuery({
      ...query,
      page: 1,
      type,
    });
  }

  function clearFilters() {
    setSearch("");

    changeQuery({
      page: 1,
      pageSize: PAGE_SIZE,
    });
  }

  async function performMutation(
    work: (signal: AbortSignal) => Promise<unknown>,
    successMessage: string,
    resetPage: boolean,
  ) {
    console.log("[MEDIA] performMutation started");

    if (!canManage || mutationRequest.current) {
      console.warn("[MEDIA] Mutation blocked", {
        canManage,
        mutationPending: mutationRequest.current !== null,
      });

      return;
    }

    const current = authStore.getSnapshot();

    if (current.session !== sessionKey || current.action !== null) {
      console.warn("[MEDIA] Session guard blocked mutation", {
        sameSession: current.session === sessionKey,
        action: current.action,
      });

      return;
    }

    console.log("[MEDIA] Session guard passed");

    const controller = new AbortController();

    mutationRequest.current = controller;

    const timer = setTimeout(() => controller.abort(), 120_000);

    setBusy(true);

    setMutationError("");

    setMessage("");

    function isCurrent() {
      const current = authStore.getSnapshot();

      return (
        mutationRequest.current === controller &&
        current.session === sessionKey &&
        current.action === null
      );
    }

    try {
      console.log("[MEDIA] Starting API operation");

      await work(controller.signal);

      console.log("[MEDIA] API operation completed");

      if (!isCurrent()) return;

      controller.signal.throwIfAborted();

      setMessage(successMessage);

      setUploadOpen(false);

      resetList();

      if (resetPage) {
        setSearch("");

        setQuery({
          page: 1,
          pageSize: PAGE_SIZE,
        });
      } else {
        setRevision((value) => value + 1);
      }
    } catch (error) {
      console.error("[MEDIA] Mutation failed", error);
      if (!isCurrent()) return;

      setMutationError(errorMessage(error));

      setUploadOpen(false);

      // The mutation might have committed before
      // the response was interrupted.
      reloadList();

      if (error instanceof ApiError && error.status === 401) {
        void authStore.refresh(true);
      }
    } finally {
      clearTimeout(timer);

      if (isCurrent()) {
        mutationRequest.current = null;

        setBusy(false);
      }
    }
  }

  function handleUpload(file: File) {
    console.log("[MEDIA] handleUpload", {
      name: file.name,
      size: file.size,
      type: file.type,
      canManage,
      mutationPending: mutationRequest.current !== null,
    });
    if (!canManage || mutationRequest.current) return;

    try {
      validateMediaFile(file);
    } catch (error) {
      setMutationError(errorMessage(error));

      return;
    }

    void performMutation(
      (signal) => uploadMedia(workspaceId, file, signal),
      "Media uploaded successfully.",
      true,
    );
  }

  function handleDelete(mediaId: string) {
    void performMutation(
      (signal) => removeMedia(workspaceId, mediaId, signal),
      "Media deleted successfully.",
      false,
    );
  }

  const filter =
    query.type === "image"
      ? "Images"
      : query.type === "video"
        ? "Videos"
        : "All";

  const hasFilters = Boolean(query.search || query.type);

  const data = list.status === "ready" ? list.data : null;

  return (
    <Page>
      <PageHeader
        eyebrow="Content assets"
        title="Media Library"
        description="Manage the media assets in your active workspace."
        action={
          canManage ? (
            <Button
              type="button"
              variant="outline"
              size="lg"
              disabled={busy}
              onClick={() => {
                setMutationError("");

                setUploadOpen(true);
              }}
            >
              <Upload size={16} />
              Upload media
            </Button>
          ) : (
            <p className="text-xs text-muted-foreground">Read-only access</p>
          )
        }
      />

      {message && (
        <p
          role="status"
          className="rounded-lg border border-border p-3 text-sm"
        >
          {message}
        </p>
      )}

      {mutationError && !uploadOpen && (
        <p role="alert" className="text-sm text-destructive">
          {mutationError}
        </p>
      )}

      <div className="flex flex-wrap items-end justify-between gap-4">
        <form
          onSubmit={submitSearch}
          className="flex flex-wrap items-center gap-2"
        >
          <div className="search-field">
            <Search size={16} aria-hidden="true" />

            <input
              aria-label="Search media"
              placeholder="Find media..."
              value={search}
              maxLength={255}
              disabled={busy}
              onChange={(event) => setSearch(event.target.value)}
            />
          </div>

          <Button type="submit" variant="outline" disabled={busy}>
            Search
          </Button>
        </form>

        {data && (
          <p className="text-xs text-muted-foreground">
            <strong className="mr-1 text-foreground">{data.totalItems}</strong>
            matching assets
          </p>
        )}
      </div>

      <fieldset disabled={busy}>
        <Tabs
          items={["All", "Videos", "Images"]}
          value={filter}
          onChange={changeFilter}
          label="Media filters"
        />
      </fieldset>

      {list.status === "loading" && (
        <div className="media-grid" aria-busy="true">
          {Array.from({ length: 6 }, (_, index) => (
            <Skeleton key={index} className="h-64 w-full" />
          ))}
        </div>
      )}

      {list.status === "error" && (
        <div className="space-y-4 rounded-lg border border-border p-5">
          <p role="alert" className="text-destructive">
            {list.message}
          </p>

          <div className="flex flex-wrap gap-2">
            <Button variant="outline" disabled={busy} onClick={reloadList}>
              Try again
            </Button>

            <Button
              variant="outline"
              disabled={busy}
              onClick={() => void refreshWorkspace()}
            >
              Verify workspace
            </Button>
          </div>
        </div>
      )}

      {data && data.items.length === 0 && (
        <EmptyState
          title={
            data.totalItems > 0
              ? "No media on this page"
              : hasFilters
                ? "No matching media"
                : "No media available"
          }
          description={
            data.totalItems > 0
              ? "Return to the first page."
              : hasFilters
                ? "Try another search or clear the filters."
                : "Files uploaded to this workspace will appear here."
          }
          action={
            data.totalItems > 0 ? (
              <Button
                variant="outline"
                disabled={busy}
                onClick={() =>
                  changeQuery({
                    ...query,
                    page: 1,
                  })
                }
              >
                First page
              </Button>
            ) : hasFilters ? (
              <Button variant="outline" disabled={busy} onClick={clearFilters}>
                Clear filters
              </Button>
            ) : canManage ? (
              <Button
                variant="outline"
                disabled={busy}
                onClick={() => {
                  setMutationError("");

                  setUploadOpen(true);
                }}
              >
                Upload your first file
              </Button>
            ) : undefined
          }
        />
      )}

      {data && data.items.length > 0 && (
        <div className="media-grid">
          {data.items.map((media) => (
            <MediaCard
              key={media.id}
              media={toCardMedia(media)}
              onClick={() => {
                if (!busy) setSelected(media);
              }}
              thumbnail={
                <div className="media-art art-sand">
                  {media.mediaType === "image" ? (
                    <ImageIcon size={32} />
                  ) : (
                    <Film size={32} />
                  )}
                </div>
              }
            />
          ))}
        </div>
      )}

      {data && data.totalPages > 0 && (
        <div className="flex flex-wrap items-center justify-between gap-4">
          <Button
            variant="outline"
            disabled={busy || data.page <= 1}
            onClick={() =>
              changeQuery({
                ...query,
                page: data.page - 1,
              })
            }
          >
            Previous
          </Button>

          <span className="text-sm text-muted-foreground">
            Page {data.page} of {data.totalPages}
          </span>

          <Button
            variant="outline"
            disabled={busy || data.page >= data.totalPages}
            onClick={() =>
              changeQuery({
                ...query,
                page: data.page + 1,
              })
            }
          >
            Next
          </Button>
        </div>
      )}

      <Modal
        open={uploadOpen && canManage}
        onOpenChange={(open) => {
          if (!busy) setUploadOpen(open);
        }}
        title="Upload media"
        description="Upload one image or video to this workspace."
      >
        {uploadOpen && canManage && (
          <div className="space-y-4">
            <UploadArea disabled={busy} onFile={handleUpload} />

            {busy && (
              <p role="status" className="flex items-center gap-2 text-sm">
                <Loader2 className="size-4 animate-spin" />
                Uploading media...
              </p>
            )}

            {mutationError && (
              <p role="alert" className="text-sm text-destructive">
                {mutationError}
              </p>
            )}
          </div>
        )}
      </Modal>

      <Modal
        open={selected !== null}
        onOpenChange={(open) => {
          if (!open && !busy) setSelected(null);
        }}
        title={selected?.originalFileName ?? "Media details"}
        description="View media content and file information."
      >
        {selected && (
          <MediaDetails
            key={selected.id}
            workspaceId={workspaceId}
            mediaId={selected.id}
            sessionKey={sessionKey}
            canDelete={canManage}
            busy={busy}
            onDelete={() => handleDelete(selected.id)}
            onClose={() => setSelected(null)}
          />
        )}
      </Modal>
    </Page>
  );
}
