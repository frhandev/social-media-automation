"use client";

import { useEffect, useState } from "react";

import {
  listPosts,
  type PostListRequest,
  type PostListResponse,
} from "@/lib/api/posts";

import { ApiError } from "@/lib/api/ApiError";

type PostsState =
  | {
      status: "loading";
    }
  | {
      status: "success";
      data: PostListResponse;
    }
  | {
      status: "error";
      message: string;
    };

type PostsSnapshot = {
  key: string;
  state: PostsState;
};

const LOADING_STATE: PostsState = {
  status: "loading",
};

function getErrorMessage(error: unknown): string {
  if (error instanceof ApiError) {
    return error.message;
  }

  return "Unable to load posts. Please try again.";
}

export function usePosts(
  workspaceId: string,
  contextVersion: number,
  request: PostListRequest,
) {
  const { page = 1, pageSize = 20, search = "", status, platform } = request;

  const [revision, setRevision] = useState(0);

  const key = JSON.stringify([
    workspaceId,
    contextVersion,
    page,
    pageSize,
    search,
    status,
    platform,
    revision,
  ]);

  const [snapshot, setSnapshot] = useState<PostsSnapshot | null>(null);

  useEffect(() => {
    const controller = new AbortController();

    let active = true;

    const timer = setTimeout(() => {
      void load();
    }, 300);

    async function load() {
      try {
        const data = await listPosts(
          workspaceId,
          {
            page,
            pageSize,
            search,
            status,
            platform,
          },
          controller.signal,
        );

        if (!active || controller.signal.aborted) {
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
        if (!active || controller.signal.aborted) {
          return;
        }

        setSnapshot({
          key,
          state: {
            status: "error",
            message: getErrorMessage(error),
          },
        });
      }
    }

    return () => {
      active = false;

      clearTimeout(timer);

      controller.abort();
    };
  }, [key, workspaceId, page, pageSize, search, status, platform]);

  const state = snapshot?.key === key ? snapshot.state : LOADING_STATE;

  function reload() {
    setRevision((current) => current + 1);
  }

  return {
    state,
    reload,
  };
}
