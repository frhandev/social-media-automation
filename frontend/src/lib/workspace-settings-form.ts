import {
  validateWorkspaceName,
  WORKSPACE_TIME_ZONE_MAX_LENGTH,
} from "./workspace-form";

export type WorkspaceSettingsDraft = {
  name: string;
  timeZone: string;
};

export type WorkspaceSettingsErrors = {
  name?: string;
  timeZone?: string;
};

export function normalizeWorkspaceSettings(
  draft: WorkspaceSettingsDraft,
): WorkspaceSettingsDraft {
  return {
    name: draft.name.trim(),
    timeZone: draft.timeZone.trim(),
  };
}

export function validateWorkspaceSettings(
  draft: WorkspaceSettingsDraft,
): WorkspaceSettingsErrors {
  const values = normalizeWorkspaceSettings(draft);

  const errors: WorkspaceSettingsErrors = {};

  const nameError = validateWorkspaceName(draft.name);

  if (nameError) {
    errors.name = nameError;
  }

  if (
    !values.timeZone ||
    draft.timeZone.length > WORKSPACE_TIME_ZONE_MAX_LENGTH ||
    draft.timeZone.includes("\0")
  ) {
    errors.timeZone = "Enter a valid time zone.";
  } else {
    try {
      if (/^[+-]/.test(values.timeZone)) {
        throw new RangeError("Invalid IANA time zone.");
      }

      new Intl.DateTimeFormat("en", {
        timeZone: values.timeZone,
      });
    } catch {
      errors.timeZone = "Enter a valid IANA time zone.";
    }
  }

  return errors;
}

export function getWorkspaceSettingsChanges(
  original: WorkspaceSettingsDraft,
  draft: WorkspaceSettingsDraft,
): Partial<WorkspaceSettingsDraft> {
  const values = normalizeWorkspaceSettings(draft);

  const changes: Partial<WorkspaceSettingsDraft> = {};

  if (values.name !== original.name) {
    changes.name = values.name;
  }

  if (values.timeZone !== original.timeZone) {
    changes.timeZone = values.timeZone;
  }

  return changes;
}
