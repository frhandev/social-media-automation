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

  if (!values.name) {
    errors.name = "Workspace name is required.";
  } else if (values.name.length > 120 || values.name.includes("\0")) {
    errors.name = "Enter a valid workspace name.";
  }

  if (
    !values.timeZone ||
    values.timeZone.length > 64 ||
    values.timeZone.includes("\0")
  ) {
    errors.timeZone = "Enter a valid time zone.";
  } else {
    try {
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
