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
  UpdatePostRequest,
  PostDetailsResponse,
} from "@/types/post/PostContracts";

function validateTarget(workspaceId: string, mediaAssetId: string | null) {
  validateWorkspaceSettingsTarget(workspaceId);

  if (mediaAssetId !== null) {
    validateWorkspaceSettingsTarget(mediaAssetId);
  }
}

function buildPayload(request: CreatePostRequest) {
  return {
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
  };
}

function validateSavedPost(
  post: PostDetailsResponse,
  request: CreatePostRequest,
  expectedVersion: number,
  status: number,
) {
  if (
    post.workflowStatus !== "draft" ||
    post.version !== expectedVersion ||
    (post.mediaAssetId?.toLowerCase() ?? null) !==
      (request.mediaAssetId?.toLowerCase() ?? null)
  ) {
    throw new ApiError("Unexpected post save result.", status);
  }
}

export async function createPost(
  workspaceId: string,
  request: CreatePostRequest,
  signal?: AbortSignal,
): Promise<PostDetailsResponse> {
  signal?.throwIfAborted();

  validateTarget(workspaceId, request.mediaAssetId);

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
      body: JSON.stringify(buildPayload(request)),
      signal,
    },
    201,
  );

  signal?.throwIfAborted();

  if (!isRecord(response) || typeof response.id !== "string") {
    throw new ApiError("Unexpected post creation response.", 201);
  }

  const post = parsePostDetails(response, workspaceId, response.id);

  validateSavedPost(post, request, 1, 201);

  return post;
}

export async function updatePost(
  workspaceId: string,
  postId: string,
  request: UpdatePostRequest,
  signal?: AbortSignal,
): Promise<PostDetailsResponse> {
  signal?.throwIfAborted();

  validateTarget(workspaceId, request.mediaAssetId);

  validateWorkspaceSettingsTarget(postId);

  if (
    !Number.isSafeInteger(request.version) ||
    request.version < 1 ||
    request.version >= Number.MAX_SAFE_INTEGER
  ) {
    throw new RangeError("Invalid post version.");
  }

  const csrfToken = await getCsrfToken(signal);

  signal?.throwIfAborted();

  const response = await apiClient<unknown>(
    `/posts/${postId}`,
    {
      method: "PUT",
      headers: {
        "Content-Type": "application/json",
        "X-CSRF-TOKEN": csrfToken,
        [WORKSPACE_ID_HEADER]: workspaceId,
      },
      body: JSON.stringify({
        ...buildPayload(request),
        version: request.version,
      }),
      signal,
    },
    200,
  );

  signal?.throwIfAborted();

  const post = parsePostDetails(response, workspaceId, postId);

  validateSavedPost(post, request, request.version + 1, 200);

  return post;
}

export async function deletePost(
  workspaceId: string,
  postId: string,
  version: number,
  signal?: AbortSignal,
): Promise<void> {
  signal?.throwIfAborted();

  validateWorkspaceSettingsTarget(workspaceId);

  validateWorkspaceSettingsTarget(postId);

  if (!Number.isSafeInteger(version) || version < 1) {
    throw new RangeError("Invalid post version.");
  }

  const csrfToken = await getCsrfToken(signal);

  signal?.throwIfAborted();

  const query = new URLSearchParams({
    version: String(version),
  });

  await apiClient<void>(
    `/posts/${postId}?${query.toString()}`,
    {
      method: "DELETE",
      headers: {
        "X-CSRF-TOKEN": csrfToken,
        [WORKSPACE_ID_HEADER]: workspaceId,
      },
      signal,
    },
    204,
  );

  signal?.throwIfAborted();
}
