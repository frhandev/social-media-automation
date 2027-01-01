"use client";

import { useEffect, useId, useRef, useState } from "react";

import Link from "next/link";

import { useRouter } from "next/navigation";

import { LoaderCircle, Trash2 } from "lucide-react";

import { useAuthStore } from "@/context/AuthContext";

import { ApiError } from "@/lib/api/ApiError";

import { deletePost } from "@/lib/api/post-commands";

import type { PostDetailsResponse } from "@/types/post/PostContracts";

import { Button } from "@/components/ui/button";

type Props = {
  post: PostDetailsResponse;
  sessionKey: object;
  onReload: () => void;
};

type DeleteState = "idle" | "deleting" | "deleted" | "blocked";

function getErrorMessage(error: unknown): string {
  if (error instanceof ApiError) {
    switch (error.status) {
      case 400:
        return "The deletion request is invalid.";

      case 401:
        return "Your session has expired. Sign in again.";

      case 403:
        return "You do not have permission to delete this post.";

      case 404:
        return "This post is no longer available.";

      case 409:
        return (
          "This draft has changed or is no longer editable. " +
          "Reload the post before attempting deletion again."
        );

      case 429:
        return "Too many requests. Try again later.";
    }
  }

  return (
    "The deletion result could not be confirmed. " +
    "Reload the post before trying again."
  );
}

export default function DeletePostDialog({
  post,
  sessionKey,
  onReload,
}: Props) {
  const router = useRouter();

  const authStore = useAuthStore();

  const titleId = useId();

  const descriptionId = useId();

  const dialogRef = useRef<HTMLDialogElement | null>(null);

  const cancelRef = useRef<HTMLButtonElement | null>(null);

  const requestRef = useRef<AbortController | null>(null);

  const submitting = useRef(false);

  const [state, setState] = useState<DeleteState>("idle");

  const [error, setError] = useState("");

  const busy = state === "deleting";

  const blocked = state === "blocked";

  const deleted = state === "deleted";

  useEffect(() => {
    return () => {
      requestRef.current?.abort();
    };
  }, [sessionKey]);

  function isCurrentSession() {
    const current = authStore.getSnapshot();

    return current.session === sessionKey && current.action === null;
  }

  function openDialog() {
    if (submitting.current || blocked || deleted || !isCurrentSession()) {
      return;
    }

    setError("");

    dialogRef.current?.showModal();

    cancelRef.current?.focus();
  }

  function closeDialog() {
    if (submitting.current || busy) {
      return;
    }

    dialogRef.current?.close();
  }

  function reloadPost() {
    if (submitting.current || busy) {
      return;
    }

    dialogRef.current?.close();

    onReload();
  }

  async function confirmDelete() {
    if (
      submitting.current ||
      state !== "idle" ||
      post.workflowStatus !== "draft" ||
      !isCurrentSession()
    ) {
      return;
    }

    submitting.current = true;

    setState("deleting");

    setError("");

    const controller = new AbortController();

    requestRef.current = controller;

    try {
      await deletePost(
        post.workspaceId,
        post.id,
        post.version,
        controller.signal,
      );

      if (controller.signal.aborted || !isCurrentSession()) {
        return;
      }

      setState("deleted");

      dialogRef.current?.close();

      router.replace("/posts");
    } catch (requestError) {
      if (controller.signal.aborted || !isCurrentSession()) {
        return;
      }

      setError(getErrorMessage(requestError));

      const retryable =
        requestError instanceof ApiError && requestError.status === 429;

      setState(retryable ? "idle" : "blocked");

      if (requestError instanceof ApiError && requestError.status === 401) {
        void authStore.refresh(true);
      }
    } finally {
      if (requestRef.current === controller) {
        requestRef.current = null;
      }

      submitting.current = false;
    }
  }

  return (
    <>
      <Button
        type="button"
        variant="destructive"
        disabled={busy || blocked || deleted}
        onClick={openDialog}
      >
        <Trash2 size={15} />

        {deleted ? "Deleted" : "Delete post"}
      </Button>

      {blocked && (
        <Button type="button" variant="outline" onClick={reloadPost}>
          Reload post
        </Button>
      )}

      {deleted && (
        <p role="status" className="text-sm">
          Draft deleted. <Link href="/posts">All posts</Link>
        </p>
      )}

      <dialog
        ref={dialogRef}
        aria-labelledby={titleId}
        aria-describedby={descriptionId}
        aria-busy={busy}
        onCancel={(event) => {
          if (submitting.current || busy) {
            event.preventDefault();
          }
        }}
        className="fixed inset-0 m-auto max-h-[90dvh] w-[calc(100%-2rem)] max-w-md overflow-y-auto rounded-xl border border-border bg-background p-6 text-foreground shadow-xl backdrop:bg-black/60"
      >
        <div className="space-y-5">
          <div className="flex items-center gap-3">
            <div className="flex size-10 shrink-0 items-center justify-center rounded-lg bg-destructive/10 text-destructive">
              <Trash2 size={20} />
            </div>

            <h2 id={titleId} className="font-display text-lg font-bold">
              Delete draft?
            </h2>
          </div>

          <div
            id={descriptionId}
            className="space-y-3 text-sm text-muted-foreground"
          >
            <p className="wrap-break-word">
              This will permanently delete{" "}
              <strong className="text-foreground">{post.title}</strong> and its
              platform content.
            </p>

            {post.mediaAssetId && (
              <p>Attached media will remain in your media library.</p>
            )}

            <p className="font-medium text-destructive">
              This action cannot be undone.
            </p>
          </div>

          {error && (
            <p role="alert" className="error-note">
              {error}
            </p>
          )}

          <div className="flex flex-wrap justify-end gap-3 border-t border-border pt-4">
            <Button
              ref={cancelRef}
              type="button"
              variant="outline"
              disabled={busy}
              onClick={closeDialog}
            >
              {blocked ? "Close" : "Cancel"}
            </Button>

            {blocked ? (
              <Button type="button" variant="outline" onClick={reloadPost}>
                Reload post
              </Button>
            ) : (
              <Button
                type="button"
                variant="destructive"
                disabled={busy || deleted}
                onClick={() => void confirmDelete()}
              >
                {busy ? (
                  <LoaderCircle size={15} className="animate-spin" />
                ) : (
                  <Trash2 size={15} />
                )}

                {busy ? "Deleting…" : "Delete draft"}
              </Button>
            )}
          </div>
        </div>
      </dialog>
    </>
  );
}
