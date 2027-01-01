import { ApiError } from "./ApiError";
import { apiClient } from "./client";
import { getCsrfToken } from "./csrf";
import { isRecord } from "./types";
import { parsePostDetails } from "./posts";

import {
  validateWorkspaceSettingsTarget,
  WORKSPACE_ID_HEADER,
} from "./workspace-types";

import type {
  CreatePostRequest,
  PostDetailsResponse,
} from "@/types/post/PostContracts";

export async function createPost(
  workspaceId: string,
  request: CreatePostRequest,
  signal?: AbortSignal,
): Promise<PostDetailsResponse> {
  signal?.throwIfAborted();

  validateWorkspaceSettingsTarget(workspaceId);

  if (request.mediaAssetId !== null) {
    validateWorkspaceSettingsTarget(request.mediaAssetId);
  }

  const csrfToken = await getCsrfToken(signal);

  signal?.throwIfAborted();

  const response = await apiClient<unknown>(
    "/posts",
    {
      method: "POST",
      headers: {
        "Content-Type": "application/json",
        "X-CSRF-TOKEN": csrfToken,
        [WORKSPACE_ID_HEADER]: workspaceId,
      },
      body: JSON.stringify({
        title: request.title,
        description: request.description,
        mediaAssetId: request.mediaAssetId,
        platformContents: request.platformContents.map((content) => ({
          platform: content.platform,
          title: content.title,
          body: content.body,
          tags: content.tags,
          callToAction: content.callToAction,
        })),
      }),
      signal,
    },
    201,
  );

  signal?.throwIfAborted();

  if (!isRecord(response) || typeof response.id !== "string") {
    throw new ApiError("Unexpected post creation response.", 201);
  }

  const post = parsePostDetails(response, workspaceId, response.id);

  if (
    post.workflowStatus !== "draft" ||
    post.version !== 1 ||
    (post.mediaAssetId?.toLowerCase() ?? null) !==
      (request.mediaAssetId?.toLowerCase() ?? null)
  ) {
    throw new ApiError("Unexpected post creation result.", 201);
  }

  return post;
}
