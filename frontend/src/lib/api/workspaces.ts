import { ApiError } from "./ApiError";
import { apiClient } from "./client";
import { getCsrfToken } from "./csrf";

import {
  normalizeWorkspaceListRequest,
  parseWorkspaceListResponse,
  parseWorkspaceResponse,
  parseWorkspaceContextResponse,
  validateWorkspaceContextMutation,
  WORKSPACE_CONTEXT_VERSION_HEADER,
  type CreateWorkspaceRequest,
  type WorkspaceListRequest,
  type WorkspaceListResponse,
  type WorkspaceResponse,
  type WorkspaceContextResponse,
  type SelectWorkspaceRequest,
  validateWorkspaceSettingsTarget,
  WORKSPACE_ID_HEADER,
  type UpdateWorkspaceRequest,
} from "./workspace-types";

export type {
  CreateWorkspaceRequest,
  PagedResponse,
  WorkspaceListRequest,
  WorkspaceListResponse,
  WorkspaceResponse,
  WorkspaceRole,
  ActiveWorkspaceResponse,
  WorkspaceContextResponse,
  SelectWorkspaceRequest,
  UpdateWorkspaceRequest,
} from "./workspace-types";

export async function createWorkspace(
  request: CreateWorkspaceRequest,
  signal?: AbortSignal,
): Promise<WorkspaceResponse> {
  signal?.throwIfAborted();

  const { name, timeZone } = request;

  const csrfToken = await getCsrfToken(signal);

  signal?.throwIfAborted();

  const response = await apiClient<unknown>(
    "/workspaces",
    {
      method: "POST",
      headers: {
        "Content-Type": "application/json",
        "X-CSRF-TOKEN": csrfToken,
      },
      body: JSON.stringify({
        name,
        timeZone,
      }),
      signal,
    },
    201,
  );

  const workspace = parseWorkspaceResponse(response, 201);

  if (workspace.currentUserRole !== "owner" || workspace.version !== 1) {
    throw new ApiError("Unexpected workspace creation response.", 201);
  }

  return workspace;
}

export async function getWorkspaces(
  request: WorkspaceListRequest = {},
  signal?: AbortSignal,
): Promise<WorkspaceListResponse> {
  signal?.throwIfAborted();

  const { page, pageSize } = normalizeWorkspaceListRequest(request);

  const query = new URLSearchParams({
    page: String(page),
    pageSize: String(pageSize),
  });

  const response = await apiClient<unknown>(
    `/workspaces?${query.toString()}`,
    {
      method: "GET",
      signal,
    },
    200,
  );

  signal?.throwIfAborted();

  const result = parseWorkspaceListResponse(response, 200);

  if (result.page !== page || result.pageSize !== pageSize) {
    throw new ApiError("Unexpected workspace pagination response.", 200);
  }

  return result;
}

// Read the current session workspace context.
export async function getWorkspaceContext(
  signal?: AbortSignal,
): Promise<WorkspaceContextResponse> {
  signal?.throwIfAborted();

  const response = await apiClient<unknown>(
    "/workspaces/context",
    {
      method: "GET",
      signal,
    },
    200,
  );

  signal?.throwIfAborted();

  return parseWorkspaceContextResponse(response, 200);
}

// Select or switch the active workspace.
export async function selectWorkspace(
  request: SelectWorkspaceRequest,
  expectedVersion: number,
  signal?: AbortSignal,
): Promise<WorkspaceContextResponse> {
  signal?.throwIfAborted();

  const { workspaceId } = request;

  if (typeof workspaceId !== "string") {
    throw new RangeError("Invalid workspace identifier.");
  }

  validateWorkspaceContextMutation(expectedVersion, workspaceId);

  const csrfToken = await getCsrfToken(signal);

  signal?.throwIfAborted();

  const response = await apiClient<unknown>(
    "/workspaces/context",
    {
      method: "PUT",
      headers: {
        "Content-Type": "application/json",
        "X-CSRF-TOKEN": csrfToken,
        [WORKSPACE_CONTEXT_VERSION_HEADER]: String(expectedVersion),
      },
      body: JSON.stringify({
        workspaceId,
      }),
      signal,
    },
    200,
  );

  signal?.throwIfAborted();

  const context = parseWorkspaceContextResponse(response, 200);

  if (
    context.activeWorkspace?.id.toLowerCase() !== workspaceId.toLowerCase() ||
    (context.contextVersion !== expectedVersion &&
      context.contextVersion !== expectedVersion + 1)
  ) {
    throw new ApiError("Unexpected workspace selection response.", 200);
  }

  return context;
}

// Clear the active workspace selection.
export async function clearWorkspaceContext(
  expectedVersion: number,
  signal?: AbortSignal,
): Promise<WorkspaceContextResponse> {
  signal?.throwIfAborted();

  validateWorkspaceContextMutation(expectedVersion);

  const csrfToken = await getCsrfToken(signal);

  signal?.throwIfAborted();

  const response = await apiClient<unknown>(
    "/workspaces/context",
    {
      method: "DELETE",
      headers: {
        "X-CSRF-TOKEN": csrfToken,
        [WORKSPACE_CONTEXT_VERSION_HEADER]: String(expectedVersion),
      },
      signal,
    },
    200,
  );

  signal?.throwIfAborted();

  const context = parseWorkspaceContextResponse(response, 200);

  if (
    context.activeWorkspace !== null ||
    (context.contextVersion !== expectedVersion &&
      context.contextVersion !== expectedVersion + 1)
  ) {
    throw new ApiError("Unexpected workspace clear response.", 200);
  }

  return context;
}

export async function getWorkspaceSettings(
  workspaceId: string,
  signal?: AbortSignal,
): Promise<WorkspaceResponse> {
  signal?.throwIfAborted();

  validateWorkspaceSettingsTarget(workspaceId);

  const response = await apiClient<unknown>(
    `/workspaces/${workspaceId}`,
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

  const workspace = parseWorkspaceResponse(response, 200);

  if (workspace.id.toLowerCase() !== workspaceId.toLowerCase()) {
    throw new ApiError("Unexpected workspace settings response.", 200);
  }

  return workspace;
}

export async function updateWorkspaceSettings(
  workspaceId: string,
  request: UpdateWorkspaceRequest,
  expectedVersion: number,
  signal?: AbortSignal,
): Promise<WorkspaceResponse> {
  signal?.throwIfAborted();

  validateWorkspaceSettingsTarget(workspaceId);

  if (!Number.isSafeInteger(expectedVersion) || expectedVersion < 1) {
    throw new RangeError("Invalid workspace settings version.");
  }

  const { name, timeZone } = request;

  if (name === undefined && timeZone === undefined) {
    throw new RangeError("At least one workspace setting is required.");
  }

  const csrfToken = await getCsrfToken(signal);

  signal?.throwIfAborted();

  const response = await apiClient<unknown>(
    `/workspaces/${workspaceId}`,
    {
      method: "PATCH",
      headers: {
        "Content-Type": "application/json",
        "X-CSRF-TOKEN": csrfToken,
        [WORKSPACE_ID_HEADER]: workspaceId,
        "If-Match": `"rev-${expectedVersion}"`,
      },
      body: JSON.stringify({
        name,
        timeZone,
      }),
      signal,
    },
    200,
  );

  signal?.throwIfAborted();

  const workspace = parseWorkspaceResponse(response, 200);

  if (
    workspace.id.toLowerCase() !== workspaceId.toLowerCase() ||
    workspace.currentUserRole !== "owner" ||
    (workspace.version !== expectedVersion &&
      workspace.version !== expectedVersion + 1)
  ) {
    throw new ApiError("Unexpected workspace settings update response.", 200);
  }

  return workspace;
}
