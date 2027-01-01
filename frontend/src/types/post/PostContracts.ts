import type { Platform } from "../platform/Platform";

export type PostWorkflowStatus = "draft" | "ready";

export interface PostListItemResponse {
  id: string;
  title: string;
  workflowStatus: PostWorkflowStatus;
  mediaAssetId: string | null;
  platforms: Platform[];
  version: number;
  createdAtUtc: string;
  updatedAtUtc: string;
}

export interface PostPlatformContentResponse {
  platform: Platform;
  title: string | null;
  body: string;
  tags: string[];
  callToAction: string | null;
}

export interface PostDetailsResponse {
  id: string;
  workspaceId: string;
  createdByUserId: string;
  title: string;
  description: string | null;
  mediaAssetId: string | null;
  workflowStatus: PostWorkflowStatus;
  platformContents: PostPlatformContentResponse[];
  version: number;
  createdAtUtc: string;
  updatedAtUtc: string;
}

export interface PostPlatformContentRequest {
  platform: Platform;
  title: string | null;
  body: string;
  tags: string[];
  callToAction: string | null;
}

export interface CreatePostRequest {
  title: string;
  description: string | null;
  mediaAssetId: string | null;
  platformContents: PostPlatformContentRequest[];
}

export interface UpdatePostRequest extends CreatePostRequest {
  version: number;
}
