import { ApiError } from "./ApiError";
import { apiClient } from "./client";
import { isRecord } from "./types";

import {
  normalizeWorkspaceListRequest,
  validateWorkspaceSettingsTarget,
  WORKSPACE_ID_HEADER,
  type PagedResponse,
} from "./workspace-types";

import type { Platform } from "@/types/platform/Platform";

import type {
  PostListItemResponse,
  PostDetailsResponse,
  PostPlatformContentResponse,
  PostWorkflowStatus,
} from "@/types/post/PostContracts";

export type PostListRequest = {
  page?: number;
  pageSize?: number;
  status?: PostWorkflowStatus;
  platform?: Platform;
  search?: string;
};

export type PostListResponse = PagedResponse<PostListItemResponse>;

function isValidId(value: unknown): value is string {
  if (typeof value !== "string") {
    return false;
  }

  try {
    validateWorkspaceSettingsTarget(value);

    return true;
  } catch {
    return false;
  }
}

function isUtcDate(value: unknown): value is string {
  return (
    typeof value === "string" &&
    /^\d{4}-\d{2}-\d{2}T\d{2}:\d{2}:\d{2}(?:\.\d{1,7})?Z$/.test(value) &&
    Number.isFinite(Date.parse(value))
  );
}

function isPlatform(value: unknown): value is Platform {
  return value === "youtube" || value === "tiktok" || value === "instagram";
}

function isWorkflowStatus(value: unknown): value is PostWorkflowStatus {
  return value === "draft" || value === "ready";
}

function isNullableText(
  value: unknown,
  maxLength: number,
): value is string | null {
  return (
    value === null ||
    (typeof value === "string" &&
      value.length <= maxLength &&
      !value.includes("\0"))
  );
}

export function parsePostListItem(value: unknown): PostListItemResponse {
  if (
    !isRecord(value) ||
    !isValidId(value.id) ||
    typeof value.title !== "string" ||
    !value.title.trim() ||
    value.title.length > 200 ||
    !isWorkflowStatus(value.workflowStatus) ||
    (value.mediaAssetId !== null && !isValidId(value.mediaAssetId)) ||
    !Array.isArray(value.platforms) ||
    value.platforms.length > 3 ||
    !value.platforms.every(isPlatform) ||
    new Set(value.platforms).size !== value.platforms.length ||
    typeof value.version !== "number" ||
    !Number.isSafeInteger(value.version) ||
    value.version < 1 ||
    !isUtcDate(value.createdAtUtc) ||
    !isUtcDate(value.updatedAtUtc)
  ) {
    throw new ApiError("Unexpected post response.", 200);
  }

  return {
    id: value.id,
    title: value.title,
    workflowStatus: value.workflowStatus,
    mediaAssetId: value.mediaAssetId,
    platforms: value.platforms,
    version: value.version,
    createdAtUtc: value.createdAtUtc,
    updatedAtUtc: value.updatedAtUtc,
  };
}

function parsePlatformContent(value: unknown): PostPlatformContentResponse {
  if (
    !isRecord(value) ||
    !isPlatform(value.platform) ||
    !isNullableText(value.title, 200) ||
    typeof value.body !== "string" ||
    value.body.length > 5000 ||
    value.body.includes("\0") ||
    !Array.isArray(value.tags) ||
    value.tags.length > 30 ||
    !value.tags.every(
      (tag: unknown) => typeof tag === "string" && !tag.includes("\0"),
    ) ||
    !isNullableText(value.callToAction, 500)
  ) {
    throw new ApiError("Unexpected platform content response.", 200);
  }

  return {
    platform: value.platform,
    title: value.title,
    body: value.body,
    tags: value.tags,
    callToAction: value.callToAction,
  };
}

export function parsePostDetails(
  value: unknown,
  workspaceId: string,
  postId: string,
): PostDetailsResponse {
  if (
    !isRecord(value) ||
    !isValidId(value.workspaceId) ||
    value.workspaceId.toLowerCase() !== workspaceId.toLowerCase() ||
    !isValidId(value.id) ||
    value.id.toLowerCase() !== postId.toLowerCase() ||
    !isValidId(value.createdByUserId) ||
    !isNullableText(value.description, 5000) ||
    !Array.isArray(value.platformContents) ||
    value.platformContents.length > 3
  ) {
    throw new ApiError("Unexpected post details response.", 200);
  }

  const platformContents = value.platformContents.map((item: unknown) =>
    parsePlatformContent(item),
  );

  const common = parsePostListItem({
    ...value,
    platforms: platformContents.map((content) => content.platform),
  });

  return {
    id: common.id,
    workspaceId: value.workspaceId,
    createdByUserId: value.createdByUserId,
    title: common.title,
    description: value.description,
    mediaAssetId: common.mediaAssetId,
    workflowStatus: common.workflowStatus,
    platformContents,
    version: common.version,
    createdAtUtc: common.createdAtUtc,
    updatedAtUtc: common.updatedAtUtc,
  };
}

export async function listPosts(
  workspaceId: string,
  request: PostListRequest = {},
  signal?: AbortSignal,
): Promise<PostListResponse> {
  signal?.throwIfAborted();

  validateWorkspaceSettingsTarget(workspaceId);

  const { page, pageSize } = normalizeWorkspaceListRequest(request);

  const query = new URLSearchParams({
    page: String(page),
    pageSize: String(pageSize),
  });

  if (request.status !== undefined) {
    if (!isWorkflowStatus(request.status)) {
      throw new RangeError("Invalid post status.");
    }

    query.set("status", request.status);
  }

  if (request.platform !== undefined) {
    if (!isPlatform(request.platform)) {
      throw new RangeError("Invalid post platform.");
    }

    query.set("platform", request.platform);
  }

  const search = request.search?.trim();

  if (search) {
    if (search.length > 255 || search.includes("\0")) {
      throw new RangeError("Invalid search value.");
    }

    query.set("search", search);
  }

  const response = await apiClient<unknown>(
    `/posts?${query.toString()}`,
    {
      method: "GET",
      headers: {
        [WORKSPACE_ID_HEADER]: workspaceId,
      },
      signal,
    },
    200,
  );

  signal?.throwIfAborted();

  if (
    !isRecord(response) ||
    !Array.isArray(response.items) ||
    response.page !== page ||
    response.pageSize !== pageSize ||
    typeof response.totalItems !== "number" ||
    !Number.isSafeInteger(response.totalItems) ||
    response.totalItems < 0 ||
    response.totalItems > 2_147_483_647 ||
    response.totalPages !== Math.ceil(response.totalItems / pageSize) ||
    response.items.length > pageSize
  ) {
    throw new ApiError("Unexpected post listing response.", 200);
  }

  const items = response.items.map((item: unknown) => parsePostListItem(item));

  const uniqueIds = new Set(items.map((item) => item.id.toLowerCase()));

  if (uniqueIds.size !== items.length) {
    throw new ApiError("Duplicate post identifiers.", 200);
  }

  if (
    request.status &&
    items.some((item) => item.workflowStatus !== request.status)
  ) {
    throw new ApiError("Unexpected post status filter response.", 200);
  }

  const platform = request.platform;

  if (platform && items.some((item) => !item.platforms.includes(platform))) {
    throw new ApiError("Unexpected post platform filter response.", 200);
  }

  const offset = (page - 1) * pageSize;

  if (
    items.length > Math.min(pageSize, Math.max(0, response.totalItems - offset))
  ) {
    throw new ApiError("Invalid post pagination response.", 200);
  }

  return {
    items,
    page,
    pageSize,
    totalItems: response.totalItems,
    totalPages: Math.ceil(response.totalItems / pageSize),
  };
}

export async function getPostDetails(
  workspaceId: string,
  postId: string,
  signal?: AbortSignal,
): Promise<PostDetailsResponse> {
  signal?.throwIfAborted();

  validateWorkspaceSettingsTarget(workspaceId);

  validateWorkspaceSettingsTarget(postId);

  const response = await apiClient<unknown>(
    `/posts/${postId}`,
    {
      method: "GET",
      headers: {
        [WORKSPACE_ID_HEADER]: workspaceId,
      },
      signal,
    },
    200,
  );

  signal?.throwIfAborted();

  return parsePostDetails(response, workspaceId, postId);
}
