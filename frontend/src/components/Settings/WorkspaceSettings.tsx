"use client";

import { useEffect, useRef, useState, type FormEvent } from "react";

import { Building2, Loader2, RotateCcw, Save } from "lucide-react";

import { useAuth, useAuthStore } from "@/context/AuthContext";
import { useWorkspace } from "@/context/WorkspaceContext";

import { ApiError } from "@/lib/api/ApiError";

import {
  getWorkspaceSettings,
  updateWorkspaceSettings,
  type WorkspaceResponse,
} from "@/lib/api/workspaces";

import {
  validateWorkspaceSettings,
  getWorkspaceSettingsChanges,
  type WorkspaceSettingsDraft,
} from "@/lib/workspace-settings-form";

import { Badge } from "@/components/ui/badge";
import { Button } from "@/components/ui/button";
import { Input } from "@/components/ui/input";
import { Label } from "@/components/ui/label";

type FormState =
  | { status: "loading" }
  | { status: "error"; message: string }
  | {
      status: "ready";
      original: WorkspaceResponse;
      draft: WorkspaceSettingsDraft;
    };

function toDraft(workspace: WorkspaceResponse): WorkspaceSettingsDraft {
  return {
    name: workspace.name,
    timeZone: workspace.timeZone,
  };
}

function errorMessage(error: unknown): string {
  if (error instanceof ApiError) {
    switch (error.status) {
      case 400:
        return "Check the workspace settings and try again.";
      case 401:
        return "Your session is no longer available.";
      case 403:
        return "You do not have permission to edit this workspace.";
      case 404:
        return "This workspace is no longer available.";
      case 412:
        return "Settings changed elsewhere. Reload before saving.";
      case 428:
        return "Reload the settings before saving.";
    }
  }

  return "The operation could not be confirmed. Reload the settings.";
}

export default function WorkspaceSettings() {
  const { activeWorkspace, contextVersion, pending } = useWorkspace();

  const { session, action } = useAuth();

  if (
    !activeWorkspace ||
    contextVersion === null ||
    session.status !== "authenticated" ||
    action !== null
  ) {
    return <p role="status">Checking workspace...</p>;
  }

  return (
    <WorkspaceSettingsForm
      key={`${activeWorkspace.id}:${contextVersion}`}
      workspaceId={activeWorkspace.id}
      sessionKey={session}
      pending={pending}
    />
  );
}

function WorkspaceSettingsForm({
  workspaceId,
  sessionKey,
  pending,
}: {
  workspaceId: string;
  sessionKey: object;
  pending: boolean;
}) {
  const authStore = useAuthStore();
  const { refresh } = useWorkspace();

  const refreshRef = useRef(refresh);

  useEffect(() => {
    refreshRef.current = refresh;
  }, [refresh]);

  const [form, setForm] = useState<FormState>({
    status: "loading",
  });

  const [reload, setReload] = useState(0);
  const [saving, setSaving] = useState(false);
  const [message, setMessage] = useState("");
  const [success, setSuccess] = useState("");
  const [blocked, setBlocked] = useState(false);

  const requestRef = useRef<AbortController | null>(null);

  function reloadSettings() {
    requestRef.current?.abort();
    requestRef.current = null;

    setForm({ status: "loading" });
    setMessage("");
    setSuccess("");
    setBlocked(false);
    setSaving(false);
    setReload((value) => value + 1);
  }

  useEffect(() => {
    const controller = new AbortController();

    requestRef.current = controller;

    function isCurrent() {
      const current = authStore.getSnapshot();

      return (
        requestRef.current === controller &&
        !controller.signal.aborted &&
        current.session === sessionKey &&
        current.action === null
      );
    }

    const timer = setTimeout(() => controller.abort(), 15_000);

    async function load() {
      try {
        const workspace = await getWorkspaceSettings(
          workspaceId,
          controller.signal,
        );

        if (!isCurrent()) return;

        if (reload > 0) {
          await refreshRef.current();

          if (!isCurrent()) return;
        }

        setForm({
          status: "ready",
          original: workspace,
          draft: toDraft(workspace),
        });
      } catch (error) {
        const current = authStore.getSnapshot();

        if (
          requestRef.current !== controller ||
          current.session !== sessionKey ||
          current.action !== null
        ) {
          return;
        }

        setForm({
          status: "error",
          message: errorMessage(error),
        });
      } finally {
        clearTimeout(timer);

        if (requestRef.current === controller) {
          requestRef.current = null;
        }
      }
    }

    void load();

    return () => {
      clearTimeout(timer);

      const request = requestRef.current;

      requestRef.current = null;
      request?.abort();
    };
  }, [workspaceId, sessionKey, authStore, reload]);

  async function save(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();

    if (
      form.status !== "ready" ||
      form.original.currentUserRole !== "owner" ||
      pending ||
      saving ||
      blocked ||
      requestRef.current !== null
    ) {
      return;
    }

    const errors = validateWorkspaceSettings(form.draft);

    if (Object.keys(errors).length > 0) return;

    const changes = getWorkspaceSettingsChanges(
      toDraft(form.original),
      form.draft,
    );

    if (Object.keys(changes).length === 0) return;

    const currentSession = authStore.getSnapshot();

    if (
      currentSession.session !== sessionKey ||
      currentSession.action !== null
    ) {
      return;
    }

    const controller = new AbortController();

    requestRef.current = controller;

    setSaving(true);
    setMessage("");
    setSuccess("");

    const timer = setTimeout(() => controller.abort(), 20_000);

    function isCurrent() {
      const current = authStore.getSnapshot();

      return (
        requestRef.current === controller &&
        current.session === sessionKey &&
        current.action === null
      );
    }

    try {
      const updated = await updateWorkspaceSettings(
        workspaceId,
        changes,
        form.original.version,
        controller.signal,
      );

      if (!isCurrent()) return;

      controller.signal.throwIfAborted();

      setForm({
        status: "ready",
        original: updated,
        draft: toDraft(updated),
      });

      setSuccess("Workspace settings saved.");

      await refresh();
    } catch (error) {
      if (!isCurrent()) return;

      setMessage(errorMessage(error));

      // A failed or interrupted response does not prove
      // that the server did not commit the update.
      setBlocked(true);
    } finally {
      clearTimeout(timer);

      if (isCurrent()) {
        requestRef.current = null;
        setSaving(false);
      }
    }
  }

  if (form.status === "loading") {
    return (
      <p role="status" className="flex items-center gap-2 text-sm">
        <Loader2 className="size-4 animate-spin" />
        Loading workspace settings...
      </p>
    );
  }

  if (form.status === "error") {
    return (
      <div className="panel space-y-4">
        <p role="alert" className="text-destructive">
          {form.message}
        </p>

        <Button variant="outline" onClick={reloadSettings}>
          Try again
        </Button>
      </div>
    );
  }

  const { original, draft } = form;

  const canEdit = original.currentUserRole === "owner";

  const disabled = !canEdit || saving || pending || blocked;

  const errors = validateWorkspaceSettings(draft);

  const changes = getWorkspaceSettingsChanges(toDraft(original), draft);

  const hasChanges = Object.keys(changes).length > 0;

  return (
    <section aria-labelledby="workspace-heading" className="space-y-6">
      <div>
        <p className="eyebrow mb-2">WORKSPACE MANAGEMENT</p>

        <h2 id="workspace-heading" className="font-display text-2xl font-bold">
          Workspace settings
        </h2>

        <p className="mt-2 text-sm text-muted-foreground">
          Manage your active workspace.
        </p>
      </div>

      <form onSubmit={save} className="panel space-y-6">
        <div className="flex flex-wrap items-center justify-between gap-4 border-b border-border pb-6">
          <div className="flex min-w-0 items-center gap-3">
            <div className="flex size-11 shrink-0 items-center justify-center rounded-lg bg-brand">
              <Building2 size={21} className="text-ink" />
            </div>

            <div className="min-w-0">
              <p className="wrap-break-word font-display text-lg font-bold">
                {original.name}
              </p>

              <p className="mt-1 text-xs text-subtle">Current workspace</p>
            </div>
          </div>

          <Badge variant="outline">{original.currentUserRole}</Badge>
        </div>

        {!canEdit && (
          <p className="text-sm text-muted-foreground">
            Only workspace owners can edit settings.
          </p>
        )}

        <div className="space-y-2">
          <Label htmlFor="workspace-name">Workspace name</Label>

          <Input
            id="workspace-name"
            value={draft.name}
            maxLength={120}
            disabled={disabled}
            aria-invalid={!!errors.name}
            aria-describedby="workspace-name-error"
            onChange={(event) =>
              setForm({
                ...form,
                draft: {
                  ...draft,
                  name: event.target.value,
                },
              })
            }
          />

          <p id="workspace-name-error" className="text-xs text-destructive">
            {errors.name}
          </p>
        </div>

        <div className="space-y-2">
          <Label htmlFor="workspace-time-zone">Time zone</Label>

          <Input
            id="workspace-time-zone"
            value={draft.timeZone}
            maxLength={64}
            disabled={disabled}
            aria-invalid={!!errors.timeZone}
            aria-describedby="workspace-time-zone-error"
            placeholder="Europe/Istanbul"
            onChange={(event) =>
              setForm({
                ...form,
                draft: {
                  ...draft,
                  timeZone: event.target.value,
                },
              })
            }
          />

          <p
            id="workspace-time-zone-error"
            className="text-xs text-destructive"
          >
            {errors.timeZone}
          </p>

          <p className="text-xs text-muted-foreground">
            Use an IANA time zone, such as Europe/Istanbul or UTC.
          </p>
        </div>

        {message && (
          <p role="alert" className="text-sm text-destructive">
            {message}
          </p>
        )}

        {success && (
          <p role="status" className="text-sm text-brand-2">
            {success}
          </p>
        )}

        <div className="flex flex-wrap justify-end gap-3 border-t border-border pt-5">
          {blocked && (
            <Button type="button" variant="outline" onClick={reloadSettings}>
              Reload settings
            </Button>
          )}

          <Button
            type="button"
            variant="outline"
            disabled={disabled || !hasChanges}
            onClick={() => {
              setForm({
                ...form,
                draft: toDraft(original),
              });

              setMessage("");
              setSuccess("");
            }}
          >
            <RotateCcw size={15} />
            Reset
          </Button>

          <Button
            type="submit"
            variant="brutal"
            disabled={disabled || !hasChanges || Object.keys(errors).length > 0}
          >
            {saving ? (
              <Loader2 size={15} className="animate-spin" />
            ) : (
              <Save size={15} />
            )}

            {saving ? "Saving..." : "Save changes"}
          </Button>
        </div>
      </form>
    </section>
  );
}
