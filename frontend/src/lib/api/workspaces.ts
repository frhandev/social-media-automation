import { ApiError } from "./ApiError";
import { apiClient } from "./client";
import { getCsrfToken } from "./csrf";

import {
  parseWorkspaceResponse,
  type CreateWorkspaceRequest,
  type WorkspaceResponse,
} from "./workspace-types";

export type {
  CreateWorkspaceRequest,
  WorkspaceResponse,
  WorkspaceRole,
} from "./workspace-types";

export async function createWorkspace(
  request: CreateWorkspaceRequest,
  signal?: AbortSignal,
): Promise<WorkspaceResponse> {
  signal?.throwIfAborted();

  // Only send fields defined by the API contract.
  const { name, timeZone } = request;

  // Obtain a fresh CSRF token.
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

  // A newly created workspace must belong to its owner.
  if (workspace.currentUserRole !== "owner" || workspace.version !== 1) {
    throw new ApiError("Unexpected workspace creation response.", 201);
  }

  return workspace;
}
