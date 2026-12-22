import type { PagedResponse } from "./workspace-types";

export type MediaType = "image" | "video";

export type MediaResponse = {
  id: string;
  workspaceId: string;
  originalFileName: string;
  mediaType: MediaType;
  mimeType: string;
  sizeBytes: number;
  createdAtUtc: string;
  updatedAtUtc: string;
};

export type MediaListRequest = {
  page?: number;
  pageSize?: number;
  type?: MediaType;
  search?: string;
};

export type MediaListResponse = PagedResponse<MediaResponse>;

export const MEDIA_MAX_IMAGE_BYTES = 10 * 1024 * 1024;

export const MEDIA_MAX_SIZE_BYTES = 100 * 1024 * 1024;

export const MEDIA_MIME_TYPES = [
  "image/jpeg",
  "image/png",
  "image/webp",
  "video/mp4",
] as const;

export type MediaMimeType = (typeof MEDIA_MIME_TYPES)[number];

export function isMediaMimeType(value: unknown): value is MediaMimeType {
  return MEDIA_MIME_TYPES.some((mime) => mime === value);
}
