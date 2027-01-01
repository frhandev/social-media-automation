"use client";

import { useEffect, useState, type ReactNode } from "react";

import Link from "next/link";

import { LoaderCircle } from "lucide-react";

import { useAuthStore } from "@/context/AuthContext";

import { ApiError } from "@/lib/api/ApiError";

import { getMediaDetails, type MediaResponse } from "@/lib/api/media";

import type { PostDetailsResponse } from "@/types/post/PostContracts";

import { Button } from "@/components/ui/button";
import { EmptyState } from "@/components/shared";

import { usePostDetails } from "../usePostDetails";

type Props = {
  workspaceId: string;
  contextVersion: number;
  postId: string;
  sessionKey: object;

  children: (
    post: PostDetailsResponse,
    media: MediaResponse | null,
  ) => ReactNode;
};

function LoadingDraft() {
  return (
    <div
      role="status"
      aria-live="polite"
      className="flex items-center justify-center gap-2 py-12 text-muted-foreground"
    >
      <LoaderCircle size={18} className="animate-spin" />
      Loading draft…
    </div>
  );
}

function BackToPosts() {
  return (
    <Button variant="outline" asChild>
      <Link href="/posts">All posts</Link>
    </Button>
  );
}

export default function EditDraftLoader({
  workspaceId,
  contextVersion,
  postId,
  sessionKey,
  children,
}: Props) {
  const { state, reload } = usePostDetails(
    workspaceId,
    postId,
    contextVersion,
    sessionKey,
  );

  if (state.status === "loading") {
    return <LoadingDraft />;
  }

  if (state.status === "not-found") {
    return (
      <EmptyState
        title="Post not found."
        description="This post is unavailable in the current workspace."
        action={<BackToPosts />}
      />
    );
  }

  if (state.status === "error") {
    return (
      <div
        role="alert"
        className="space-y-4 rounded-lg border border-border p-6"
      >
        <h2 className="font-semibold">Unable to load draft.</h2>

        <p className="text-sm text-muted-foreground">{state.message}</p>

        <Button variant="outline" onClick={reload}>
          Try again
        </Button>
      </div>
    );
  }

  const post = state.data;

  if (post.workflowStatus !== "draft") {
    return (
      <EmptyState
        title="This post cannot be edited."
        description="Only draft posts can be edited."
        action={
          <Button variant="outline" asChild>
            <Link href={`/posts/${post.id}`}>View post</Link>
          </Button>
        }
      />
    );
  }

  if (!post.mediaAssetId) {
    return children(post, null);
  }

  return (
    <AttachedMediaLoader
      key={`${post.id}:${post.version}:${post.mediaAssetId}`}
      workspaceId={workspaceId}
      mediaId={post.mediaAssetId}
      sessionKey={sessionKey}
    >
      {(media) => children(post, media)}
    </AttachedMediaLoader>
  );
}

type MediaState =
  | { status: "loading" }
  | {
      status: "success";
      data: MediaResponse;
    }
  | {
      status: "error";
      message: string;
    };

function AttachedMediaLoader({
  workspaceId,
  mediaId,
  sessionKey,
  children,
}: {
  workspaceId: string;
  mediaId: string;
  sessionKey: object;
  children: (media: MediaResponse) => ReactNode;
}) {
  const authStore = useAuthStore();

  const [revision, setRevision] = useState(0);

  const [state, setState] = useState<MediaState>({
    status: "loading",
  });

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
          status: "success",
          data: media,
        });
      } catch (error) {
        if (!isCurrent()) return;

        if (error instanceof ApiError && error.status === 401) {
          void authStore.refresh(true);
        }

        setState({
          status: "error",
          message: controller.signal.aborted
            ? "The media request timed out."
            : "The attached media could not be loaded.",
        });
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
  }, [workspaceId, mediaId, sessionKey, authStore, revision]);

  if (state.status === "loading") {
    return <LoadingDraft />;
  }

  if (state.status === "error") {
    return (
      <div
        role="alert"
        className="space-y-4 rounded-lg border border-border p-6"
      >
        <h2 className="font-semibold">Unable to load attached media.</h2>

        <p className="text-sm text-muted-foreground">{state.message}</p>

        <div className="flex flex-wrap gap-2">
          <Button
            variant="outline"
            onClick={() => {
              setState({ status: "loading" });

              setRevision((value) => value + 1);
            }}
          >
            Try again
          </Button>

          <BackToPosts />
        </div>
      </div>
    );
  }

  return children(state.data);
}
