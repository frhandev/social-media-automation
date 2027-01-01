"use client";

import { useEffect, useState } from "react";

import { useAuthStore } from "@/context/AuthContext";

import { getPostDetails } from "@/lib/api/posts";

import { ApiError } from "@/lib/api/ApiError";

import type { PostDetailsResponse } from "@/types/post/PostContracts";

type DetailState =
  | {
      status: "loading";
    }
  | {
      status: "success";
      data: PostDetailsResponse;
    }
  | {
      status: "not-found";
    }
  | {
      status: "error";
      message: string;
    };

type DetailSnapshot = {
  key: string;
  state: DetailState;
};

const LOADING_STATE: DetailState = {
  status: "loading",
};

export function usePostDetails(
  workspaceId: string,
  postId: string,
  contextVersion: number,
  sessionKey: object,
) {
  const authStore = useAuthStore();

  const [revision, setRevision] = useState(0);

  const [snapshot, setSnapshot] = useState<DetailSnapshot | null>(null);

  const key = JSON.stringify([workspaceId, postId, contextVersion, revision]);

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
        const data = await getPostDetails(
          workspaceId,
          postId,
          controller.signal,
        );

        if (!isCurrent()) {
          return;
        }

        setSnapshot({
          key,
          state: {
            status: "success",
            data,
          },
        });
      } catch (error) {
        if (!isCurrent()) {
          return;
        }

        if (error instanceof ApiError && error.status === 401) {
          void authStore.refresh(true);
        }

        if (
          error instanceof RangeError ||
          (error instanceof ApiError && error.status === 404)
        ) {
          setSnapshot({
            key,
            state: {
              status: "not-found",
            },
          });

          return;
        }

        const message = controller.signal.aborted
          ? "The request timed out. Please try again."
          : error instanceof ApiError
            ? error.message
            : "Unable to load post details.";

        setSnapshot({
          key,
          state: {
            status: "error",
            message,
          },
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
  }, [key, workspaceId, postId, sessionKey, authStore]);

  const state = snapshot?.key === key ? snapshot.state : LOADING_STATE;

  function reload() {
    setRevision((value) => value + 1);
  }

  return {
    state,
    reload,
  };
}
