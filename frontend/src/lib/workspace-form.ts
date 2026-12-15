import { ApiError } from "./api/ApiError";
import type { CreateWorkspaceRequest } from "./api/workspace-types";

export const DEFAULT_WORKSPACE_TIME_ZONE = "Europe/Istanbul";
export const WORKSPACE_NAME_MAX_LENGTH = 120;
export const WORKSPACE_TIME_ZONE_MAX_LENGTH = 64;

export const WORKSPACE_TIME_ZONES = [
  { value: "Europe/Istanbul", label: "Istanbul" },
  { value: "Europe/Berlin", label: "Berlin" },
  { value: "Europe/London", label: "London" },
  { value: "Asia/Riyadh", label: "Riyadh" },
  { value: "Asia/Dubai", label: "Dubai" },
  { value: "America/New_York", label: "New York" },
  { value: "UTC", label: "UTC" },
] as const;

export type WorkspaceFormValues = {
  name: string;
  timeZone: string;
};

export type WorkspaceFieldErrors = Partial<
  Record<keyof WorkspaceFormValues, string>
>;

export type WorkspaceFormResult =
  | { valid: true; request: CreateWorkspaceRequest }
  | { valid: false; errors: WorkspaceFieldErrors };

export type WorkspaceFormFailure = {
  message: string;
  fields: WorkspaceFieldErrors;
  outcome: "rejected" | "unknown";
  retryAfterSeconds?: number;
};

export function createWorkspaceFormValues(): WorkspaceFormValues {
  return {
    name: "",
    timeZone: DEFAULT_WORKSPACE_TIME_ZONE,
  };
}

export function validateWorkspaceName(name: string): string {
  if (!name.trim()) {
    return "Workspace name is required.";
  }

  if (name.length > WORKSPACE_NAME_MAX_LENGTH) {
    return "Workspace name must be at most 120 characters.";
  }

  if (name.includes("\0")) {
    return "Workspace name contains invalid characters.";
  }

  return "";
}

export function validateWorkspaceTimeZone(timeZone: string): string {
  const value = timeZone.trim();

  if (!value) {
    return "Select a time zone.";
  }

  if (timeZone.length > WORKSPACE_TIME_ZONE_MAX_LENGTH) {
    return "Time zone must be at most 64 characters.";
  }

  if (!WORKSPACE_TIME_ZONES.some((option) => option.value === value)) {
    return "Select a supported time zone.";
  }

  return "";
}

export function validateWorkspaceForm(
  values: WorkspaceFormValues,
): WorkspaceFieldErrors {
  const errors: WorkspaceFieldErrors = {};

  const name = validateWorkspaceName(values.name);

  const timeZone = validateWorkspaceTimeZone(values.timeZone);

  if (name) errors.name = name;

  if (timeZone) errors.timeZone = timeZone;

  return errors;
}

export function prepareWorkspaceRequest(
  values: WorkspaceFormValues,
): WorkspaceFormResult {
  const errors = validateWorkspaceForm(values);

  if (Object.keys(errors).length > 0) {
    return {
      valid: false,
      errors,
    };
  }

  return {
    valid: true,
    request: {
      name: values.name.trim(),
      timeZone: values.timeZone.trim(),
    },
  };
}

export function describeWorkspaceFailure(error: unknown): WorkspaceFormFailure {
  const fields: WorkspaceFieldErrors = {};

  if (error instanceof ApiError) {
    switch (error.status) {
      case 400:
        for (const [field, messages] of Object.entries(error.fieldErrors)) {
          if (!messages.some((message) => message.trim())) continue;

          switch (field.toLowerCase()) {
            case "name":
              fields.name = "Check your workspace name.";
              break;

            case "timezone":
              fields.timeZone = "Select a supported time zone.";
              break;
          }
        }

        return {
          message:
            Object.keys(fields).length > 0
              ? "Please check the submitted information."
              : "The request was rejected. Refresh the page and check your information.",
          fields,
          outcome: "rejected",
        };

      case 401:
        return {
          message: "Your session is unavailable. Please sign in again.",
          fields,
          outcome: "rejected",
        };

      case 403:
        return {
          message: "You do not have permission to perform this action.",
          fields,
          outcome: "rejected",
        };

      case 429:
        return {
          message: "Too many requests. Please try again later.",
          fields,
          outcome: "rejected",
          retryAfterSeconds: error.retryAfterSeconds,
        };
    }
  }

  // A failed response does not prove that the mutation failed.
  return {
    message:
      "We could not confirm workspace creation. Check whether it was created before submitting again.",
    fields,
    outcome: "unknown",
  };
}
