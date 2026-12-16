import {
  normalizeWorkspaceListRequest,
  type WorkspaceListRequest,
  type WorkspaceListResponse,
  type WorkspaceResponse,
} from "./api/workspace-types";

export const PREVIEW_WORKSPACES: readonly WorkspaceResponse[] = [
  {
    id: "00000000-0000-0000-0000-000000000008",
    name: "Ferhan Studio",
    timeZone: "Europe/Istanbul",
    currentUserRole: "owner",
    version: 1,
    createdAtUtc: "2026-12-16T09:00:00Z",
  },
  {
    id: "00000000-0000-0000-0000-000000000007",
    name: "Creator Collective",
    timeZone: "Europe/London",
    currentUserRole: "admin",
    version: 2,
    createdAtUtc: "2026-12-15T09:00:00Z",
  },
  {
    id: "00000000-0000-0000-0000-000000000006",
    name: "Brand Lab",
    timeZone: "Europe/Berlin",
    currentUserRole: "member",
    version: 1,
    createdAtUtc: "2026-12-14T09:00:00Z",
  },
  {
    id: "00000000-0000-0000-0000-000000000005",
    name: "Media House",
    timeZone: "UTC",
    currentUserRole: "owner",
    version: 1,
    createdAtUtc: "2026-12-13T09:00:00Z",
  },
  {
    id: "00000000-0000-0000-0000-000000000004",
    name: "Social Studio",
    timeZone: "Europe/Istanbul",
    currentUserRole: "admin",
    version: 3,
    createdAtUtc: "2026-12-12T09:00:00Z",
  },
  {
    id: "00000000-0000-0000-0000-000000000003",
    name: "Content Team",
    timeZone: "Asia/Dubai",
    currentUserRole: "member",
    version: 1,
    createdAtUtc: "2026-12-11T09:00:00Z",
  },
  {
    id: "00000000-0000-0000-0000-000000000002",
    name: "Creative Agency",
    timeZone: "Europe/Paris",
    currentUserRole: "owner",
    version: 1,
    createdAtUtc: "2026-12-10T09:00:00Z",
  },
  {
    id: "00000000-0000-0000-0000-000000000001",
    name: "Digital Studio",
    timeZone: "UTC",
    currentUserRole: "member",
    version: 2,
    createdAtUtc: "2026-12-09T09:00:00Z",
  },
];

export function paginateWorkspacePreview(
  workspaces: readonly WorkspaceResponse[],
  request: WorkspaceListRequest = {},
): WorkspaceListResponse {
  const { page, pageSize } = normalizeWorkspaceListRequest(request);

  const offset = (page - 1) * pageSize;

  const totalItems = workspaces.length;

  return {
    items: workspaces.slice(offset, offset + pageSize),
    page,
    pageSize,
    totalItems,
    totalPages: Math.ceil(totalItems / pageSize),
  };
}
