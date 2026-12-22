"use client";

import Image from "next/image";

import { useEffect, useState } from "react";

import { Loader2, Trash2 } from "lucide-react";

import { Button } from "@/components/ui/button";

import { sizeLabel } from "@/components/shared";

import { formatDate } from "@/lib/helperFunctions";

import {
  getMediaDetails,
  mediaContentUrl,
  type MediaResponse,
} from "@/lib/api/media";

import { ApiError } from "@/lib/api/ApiError";

import { useAuthStore } from "@/context/AuthContext";

type Props = {
  workspaceId: string;
  mediaId: string;
  sessionKey: object;
  canDelete: boolean;
  busy: boolean;
  onDelete: () => void;
  onClose: () => void;
};

type DetailState =
  | { status: "loading" }
  | { status: "error" }
  | {
      status: "ready";
      media: MediaResponse;
    };

export default function MediaDetails({
  workspaceId,
  mediaId,
  sessionKey,
  canDelete,
  busy,
  onDelete,
  onClose,
}: Props) {
  const authStore = useAuthStore();

  const [state, setState] = useState<DetailState>({
    status: "loading",
  });

  const [reload, setReload] = useState(0);

  const [previewFailed, setPreviewFailed] = useState(false);

  const [confirmDelete, setConfirmDelete] = useState(false);

  useEffect(() => {
    const controller = new AbortController();

    let active = true;

    const timer = setTimeout(() => controller.abort(), 15_000);

    function isCurrent() {
      const current = authStore.getSnapshot();

      return (
        active && current.session === sessionKey && current.action === null
      );
    }

    async function load() {
      try {
        const media = await getMediaDetails(
          workspaceId,
          mediaId,
          controller.signal,
        );

        if (!isCurrent()) return;

        setState({
          status: "ready",
          media,
        });
      } catch (error) {
        if (!isCurrent()) return;

        setState({ status: "error" });

        if (error instanceof ApiError && error.status === 401) {
          void authStore.refresh(true);
        }
      } finally {
        clearTimeout(timer);
      }
    }

    void load();

    return () => {
      active = false;

      clearTimeout(timer);

      controller.abort();
    };
  }, [workspaceId, mediaId, sessionKey, authStore, reload]);

  function retry() {
    setPreviewFailed(false);

    setConfirmDelete(false);

    setState({ status: "loading" });

    setReload((value) => value + 1);
  }

  if (state.status === "loading") {
    return (
      <p role="status" className="flex items-center gap-2">
        <Loader2 className="size-4 animate-spin" />
        Loading media details...
      </p>
    );
  }

  if (state.status === "error") {
    return (
      <div className="space-y-4">
        <p role="alert" className="text-destructive">
          Media details could not be loaded.
        </p>

        <Button variant="outline" onClick={retry}>
          Try again
        </Button>
      </div>
    );
  }

  const media = state.media;

  const src = mediaContentUrl(workspaceId, media.id);

  return (
    <div className="space-y-5">
      {previewFailed ? (
        <div className="empty-state">
          <p role="alert">This media preview is unavailable.</p>

          <Button variant="outline" onClick={retry} disabled={busy}>
            Retry preview
          </Button>
        </div>
      ) : (
        <div className="overflow-hidden rounded-lg bg-secondary">
          {media.mediaType === "image" ? (
            <Image
              key={reload}
              unoptimized
              src={src}
              alt={media.originalFileName}
              width={640}
              height={400}
              className="max-h-96 w-full object-contain"
              onError={() => setPreviewFailed(true)}
            />
          ) : (
            <video
              key={reload}
              src={src}
              controls
              playsInline
              preload="metadata"
              className="max-h-96 w-full"
              onError={() => setPreviewFailed(true)}
            >
              Your browser does not support video playback.
            </video>
          )}
        </div>
      )}

      <dl className="facts">
        <div>
          <dt>File name</dt>
          <dd className="break-all">{media.originalFileName}</dd>
        </div>

        <div>
          <dt>File type</dt>
          <dd>{media.mimeType}</dd>
        </div>

        <div>
          <dt>File size</dt>
          <dd>{sizeLabel(media.sizeBytes)}</dd>
        </div>

        <div>
          <dt>Uploaded</dt>
          <dd>{formatDate(media.createdAtUtc, true, true)}</dd>
        </div>
      </dl>

      {canDelete && confirmDelete && (
        <div className="space-y-3 rounded-lg border border-destructive/30 p-4">
          <p className="text-sm font-semibold text-destructive">
            Permanently delete this file?
          </p>

          <p className="text-sm text-muted-foreground">
            This action cannot be undone.
          </p>

          <div className="flex flex-wrap gap-2">
            <Button variant="destructive" disabled={busy} onClick={onDelete}>
              {busy ? "Deleting..." : "Confirm deletion"}
            </Button>

            <Button
              variant="outline"
              disabled={busy}
              onClick={() => setConfirmDelete(false)}
            >
              Cancel
            </Button>
          </div>
        </div>
      )}

      <div className="flex flex-wrap gap-2">
        {canDelete && !confirmDelete && (
          <Button
            variant="destructive"
            disabled={busy}
            onClick={() => setConfirmDelete(true)}
          >
            <Trash2 size={16} />
            Delete media
          </Button>
        )}

        <Button variant="outline" disabled={busy} onClick={onClose}>
          Close details
        </Button>
      </div>
    </div>
  );
}
