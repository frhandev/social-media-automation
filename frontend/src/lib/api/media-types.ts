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

export const MEDIA_MAX_SIZE_BYTES = 100 * 1024 * 1024;
