import { ApiError } from "./ApiError";
import { isRecord } from "./types";

export type WorkspaceRole = "owner" | "admin" | "member";

export type CreateWorkspaceRequest = {
  name: string;
  timeZone?: string | null;
};

export type WorkspaceResponse = {
  id: string;
  name: string;
  timeZone: string;
  currentUserRole: WorkspaceRole;
  version: number;
  createdAtUtc: string;
};

export type WorkspaceListRequest = {
  page?: number;
  pageSize?: number;
};

export type PagedResponse<T> = {
  items: T[];
  page: number;
  pageSize: number;
  totalItems: number;
  totalPages: number;
};

export type WorkspaceListResponse = PagedResponse<WorkspaceResponse>;

const INT32_MAX = 2_147_483_647;
const DEFAULT_PAGE = 1;
const DEFAULT_PAGE_SIZE = 20;
const MAX_PAGE_SIZE = 100;

function isWorkspaceRole(value: unknown): value is WorkspaceRole {
  return value === "owner" || value === "admin" || value === "member";
}

function isValidUuid(value: unknown): value is string {
  return (
    typeof value === "string" &&
    /^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/i.test(
      value,
    ) &&
    value !== "00000000-0000-0000-0000-000000000000"
  );
}

function isNonBlankText(value: unknown, maxLength: number): value is string {
  return (
    typeof value === "string" &&
    value.trim().length > 0 &&
    value.length <= maxLength &&
    !value.includes("\0")
  );
}

function isUtcTimestamp(value: unknown): value is string {
  if (
    typeof value !== "string" ||
    !/^\d{4}-\d{2}-\d{2}T\d{2}:\d{2}:\d{2}(?:\.\d{1,7})?Z$/.test(value) ||
    value.startsWith("0000-")
  ) {
    return false;
  }

  const date = new Date(value);

  return (
    Number.isFinite(date.getTime()) &&
    date.toISOString().slice(0, 19) === value.slice(0, 19)
  );
}

function isIntegerInRange(
  value: unknown,
  min: number,
  max: number,
): value is number {
  return (
    typeof value === "number" &&
    Number.isSafeInteger(value) &&
    value >= min &&
    value <= max
  );
}

function hasValidOffset(page: number, pageSize: number): boolean {
  return (page - 1) * pageSize <= INT32_MAX;
}

export function normalizeWorkspaceListRequest(
  request: WorkspaceListRequest = {},
): Required<WorkspaceListRequest> {
  const { page = DEFAULT_PAGE, pageSize = DEFAULT_PAGE_SIZE } = request;

  if (
    !isIntegerInRange(page, 1, INT32_MAX) ||
    !isIntegerInRange(pageSize, 1, MAX_PAGE_SIZE) ||
    !hasValidOffset(page, pageSize)
  ) {
    throw new RangeError("Invalid workspace pagination parameters.");
  }

  return { page, pageSize };
}

export function parseWorkspaceResponse(
  value: unknown,
  status: number,
): WorkspaceResponse {
  if (
    !isRecord(value) ||
    !isValidUuid(value.id) ||
    !isNonBlankText(value.name, 120) ||
    !isNonBlankText(value.timeZone, 64) ||
    !isWorkspaceRole(value.currentUserRole) ||
    typeof value.version !== "number" ||
    !Number.isSafeInteger(value.version) ||
    value.version < 1 ||
    !isUtcTimestamp(value.createdAtUtc)
  ) {
    throw new ApiError("Unexpected workspace response.", status);
  }

  return {
    id: value.id,
    name: value.name,
    timeZone: value.timeZone,
    currentUserRole: value.currentUserRole,
    version: value.version,
    createdAtUtc: value.createdAtUtc,
  };
}

export function parseWorkspaceListResponse(
  value: unknown,
  status: number,
): WorkspaceListResponse {
  if (
    !isRecord(value) ||
    !Array.isArray(value.items) ||
    !isIntegerInRange(value.page, 1, INT32_MAX) ||
    !isIntegerInRange(value.pageSize, 1, MAX_PAGE_SIZE) ||
    !isIntegerInRange(value.totalItems, 0, INT32_MAX) ||
    !isIntegerInRange(value.totalPages, 0, INT32_MAX) ||
    !hasValidOffset(value.page, value.pageSize)
  ) {
    throw new ApiError("Unexpected workspace listing response.", status);
  }

  const { page, pageSize, totalItems, totalPages } = value;
  const offset = (page - 1) * pageSize;

  if (
    totalPages !== Math.ceil(totalItems / pageSize) ||
    value.items.length > pageSize ||
    (offset >= totalItems && value.items.length !== 0)
  ) {
    throw new ApiError("Unexpected workspace listing response.", status);
  }

  const items = value.items.map((item: unknown) =>
    parseWorkspaceResponse(item, status),
  );

  const uniqueIds = new Set(items.map((item) => item.id.toLowerCase()));

  if (uniqueIds.size !== items.length) {
    throw new ApiError("Unexpected workspace listing response.", status);
  }

  return { items, page, pageSize, totalItems, totalPages };
}

export type ActiveWorkspaceResponse = {
  id: string;
  name: string;
  role: WorkspaceRole;
};

export type WorkspaceContextResponse = {
  contextVersion: number;
  activeWorkspace: ActiveWorkspaceResponse | null;
};

export type SelectWorkspaceRequest = {
  workspaceId: string;
};

export const WORKSPACE_CONTEXT_VERSION_HEADER = "X-Workspace-Context-Version";

export function isValidContextVersion(value: unknown): value is number {
  return typeof value === "number" && Number.isSafeInteger(value) && value >= 0;
}

export function validateWorkspaceContextMutation(
  expectedVersion: number,
  workspaceId?: string,
): void {
  if (!isValidContextVersion(expectedVersion)) {
    throw new RangeError("Invalid workspace context version.");
  }

  if (workspaceId !== undefined && !isValidUuid(workspaceId)) {
    throw new RangeError("Invalid workspace identifier.");
  }
}

export function parseWorkspaceContextResponse(
  value: unknown,
  status: number,
): WorkspaceContextResponse {
  if (!isRecord(value) || !isValidContextVersion(value.contextVersion)) {
    throw new ApiError("Unexpected workspace context response.", status);
  }

  const { contextVersion, activeWorkspace } = value;

  if (activeWorkspace === null) {
    return {
      contextVersion,
      activeWorkspace: null,
    };
  }

  if (
    contextVersion === 0 ||
    !isRecord(activeWorkspace) ||
    !isValidUuid(activeWorkspace.id) ||
    !isNonBlankText(activeWorkspace.name, 120) ||
    !isWorkspaceRole(activeWorkspace.role)
  ) {
    throw new ApiError("Unexpected active workspace response.", status);
  }

  return {
    contextVersion,
    activeWorkspace: {
      id: activeWorkspace.id,
      name: activeWorkspace.name,
      role: activeWorkspace.role,
    },
  };
}

export type UpdateWorkspaceRequest = {
  name?: string;
  timeZone?: string;
};

export const WORKSPACE_ID_HEADER = "X-Workspace-Id";

export function validateWorkspaceSettingsTarget(workspaceId: string): void {
  if (!isValidUuid(workspaceId)) {
    throw new RangeError("Invalid workspace identifier.");
  }
}
