import { ApiError } from "./ApiError";
import { apiClient } from "./client";
import { getCsrfToken } from "./csrf";
import { isRecord } from "./types";

import {
  normalizeWorkspaceListRequest,
  validateWorkspaceSettingsTarget,
  WORKSPACE_ID_HEADER,
} from "./workspace-types";

import {
  isMediaMimeType,
  MEDIA_MAX_IMAGE_BYTES,
  MEDIA_MAX_SIZE_BYTES,
  type MediaListRequest,
  type MediaListResponse,
  type MediaResponse,
} from "./media-types";

export type {
  MediaResponse,
  MediaListResponse,
  MediaListRequest,
  MediaType,
} from "./media-types";

function validateId(id: string): void {
  validateWorkspaceSettingsTarget(id);
}

function isValidId(value: unknown): value is string {
  if (typeof value !== "string") return false;

  try {
    validateId(value);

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

export function parseMediaResponse(
  value: unknown,
  workspaceId: string,
  status = 200,
): MediaResponse {
  if (
    !isRecord(value) ||
    !isValidId(value.id) ||
    !isValidId(value.workspaceId) ||
    value.workspaceId.toLowerCase() !== workspaceId.toLowerCase() ||
    typeof value.originalFileName !== "string" ||
    !value.originalFileName.trim() ||
    value.originalFileName.length > 255 ||
    (value.mediaType !== "image" && value.mediaType !== "video") ||
    !isMediaMimeType(value.mimeType) ||
    typeof value.sizeBytes !== "number" ||
    !Number.isSafeInteger(value.sizeBytes) ||
    value.sizeBytes <= 0 ||
    value.sizeBytes > MEDIA_MAX_SIZE_BYTES ||
    !isUtcDate(value.createdAtUtc) ||
    !isUtcDate(value.updatedAtUtc)
  ) {
    throw new ApiError("Unexpected media response.", status);
  }

  if (
    (value.mediaType === "image" &&
      (!value.mimeType.startsWith("image/") ||
        value.sizeBytes > MEDIA_MAX_IMAGE_BYTES)) ||
    (value.mediaType === "video" && value.mimeType !== "video/mp4")
  ) {
    throw new ApiError("Invalid media metadata.", status);
  }

  return {
    id: value.id,
    workspaceId: value.workspaceId,
    originalFileName: value.originalFileName,
    mediaType: value.mediaType,
    mimeType: value.mimeType,
    sizeBytes: value.sizeBytes,
    createdAtUtc: value.createdAtUtc,
    updatedAtUtc: value.updatedAtUtc,
  };
}

export async function listMedia(
  workspaceId: string,
  request: MediaListRequest = {},
  signal?: AbortSignal,
): Promise<MediaListResponse> {
  signal?.throwIfAborted();

  validateId(workspaceId);

  const { page, pageSize } = normalizeWorkspaceListRequest(request);

  const query = new URLSearchParams({
    page: String(page),
    pageSize: String(pageSize),
  });

  if (request.type !== undefined) {
    if (request.type !== "image" && request.type !== "video") {
      throw new RangeError("Invalid media type.");
    }

    query.set("type", request.type);
  }

  const search = request.search?.trim();

  if (search) {
    if (search.length > 255 || search.includes("\0")) {
      throw new RangeError("Invalid search value.");
    }

    query.set("search", search);
  }

  const response = await apiClient<unknown>(
    `/media?${query.toString()}`,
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
    response.totalPages !== Math.ceil(response.totalItems / pageSize) ||
    response.items.length > pageSize
  ) {
    throw new ApiError("Unexpected media listing response.", 200);
  }

  const items = response.items.map((item: unknown) =>
    parseMediaResponse(item, workspaceId),
  );

  if (
    new Set(items.map((item) => item.id.toLowerCase())).size !== items.length
  ) {
    throw new ApiError("Duplicate media identifiers.", 200);
  }

  if (request.type && items.some((item) => item.mediaType !== request.type)) {
    throw new ApiError("Unexpected media filter response.", 200);
  }

  const offset = (page - 1) * pageSize;

  if (
    items.length > Math.min(pageSize, Math.max(0, response.totalItems - offset))
  ) {
    throw new ApiError("Invalid media pagination response.", 200);
  }

  return {
    items,
    page,
    pageSize,
    totalItems: response.totalItems,
    totalPages: Math.ceil(response.totalItems / pageSize),
  };
}

export async function getMediaDetails(
  workspaceId: string,
  mediaId: string,
  signal?: AbortSignal,
): Promise<MediaResponse> {
  validateId(workspaceId);
  validateId(mediaId);

  signal?.throwIfAborted();

  const response = await apiClient<unknown>(
    `/media/${mediaId}`,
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

  const media = parseMediaResponse(response, workspaceId);

  if (media.id.toLowerCase() !== mediaId.toLowerCase()) {
    throw new ApiError("Unexpected media identifier.", 200);
  }

  return media;
}

export function validateMediaFile(file: File): void {
  if (
    !file.name.trim() ||
    file.name.length > 255 ||
    /[/\\:\x00-\x1f\x7f-\x9f]/u.test(file.name)
  ) {
    throw new RangeError("Invalid filename.");
  }

  const extension = file.name.split(".").pop()?.toLowerCase();

  const expectedMime =
    extension === "jpg" || extension === "jpeg"
      ? "image/jpeg"
      : extension === "png"
        ? "image/png"
        : extension === "webp"
          ? "image/webp"
          : extension === "mp4"
            ? "video/mp4"
            : null;

  if (!file.name.includes(".") || !expectedMime) {
    throw new RangeError("Only JPEG, PNG, WebP and MP4 files are supported.");
  }

  if (
    file.type &&
    file.type !== "application/octet-stream" &&
    file.type.toLowerCase() !== expectedMime
  ) {
    throw new RangeError("File extension and MIME type do not match.");
  }

  const limit =
    expectedMime === "video/mp4" ? MEDIA_MAX_SIZE_BYTES : MEDIA_MAX_IMAGE_BYTES;

  if (file.size <= 0) {
    throw new RangeError("The file is empty.");
  }

  if (file.size > limit) {
    throw new RangeError(
      expectedMime === "video/mp4"
        ? "Videos must not exceed 100 MiB."
        : "Images must not exceed 10 MiB.",
    );
  }
}

export async function uploadMedia(
  workspaceId: string,
  file: File,
  signal?: AbortSignal,
): Promise<MediaResponse> {
  validateId(workspaceId);
  validateMediaFile(file);

  signal?.throwIfAborted();

  const csrfToken = await getCsrfToken(signal);

  signal?.throwIfAborted();

  const form = new FormData();

  form.append("file", file, file.name);

  const response = await apiClient<unknown>(
    "/media",
    {
      method: "POST",
      headers: {
        [WORKSPACE_ID_HEADER]: workspaceId,
        "X-CSRF-TOKEN": csrfToken,
      },
      body: form,
      signal,
    },
    201,
  );

  signal?.throwIfAborted();

  return parseMediaResponse(response, workspaceId, 201);
}

export async function removeMedia(
  workspaceId: string,
  mediaId: string,
  signal?: AbortSignal,
): Promise<void> {
  validateId(workspaceId);
  validateId(mediaId);

  signal?.throwIfAborted();

  const csrfToken = await getCsrfToken(signal);

  signal?.throwIfAborted();

  await apiClient<void>(
    `/media/${mediaId}`,
    {
      method: "DELETE",
      headers: {
        [WORKSPACE_ID_HEADER]: workspaceId,
        "X-CSRF-TOKEN": csrfToken,
      },
      signal,
    },
    204,
  );

  signal?.throwIfAborted();
}

export function mediaContentUrl(workspaceId: string, mediaId: string): string {
  validateId(workspaceId);
  validateId(mediaId);

  return `/api/media-content/${workspaceId}/${mediaId}`;
}
