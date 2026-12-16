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
