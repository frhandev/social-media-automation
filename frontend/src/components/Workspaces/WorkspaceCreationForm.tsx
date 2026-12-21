"use client";

import { useEffect, useId, useRef, useState, type FormEvent } from "react";
import Link from "next/link";
import { useSessionOperation } from "@/hooks/useSessionOperation";
import { useRouter } from "next/navigation";
import { useWorkspace } from "@/context/WorkspaceContext";

import {
  ArrowRight,
  Building2,
  CheckCircle2,
  Loader2,
  ShieldCheck,
} from "lucide-react";

import { Button } from "@/components/ui/button";
import { Input } from "@/components/ui/input";
import { Label } from "@/components/ui/label";

import { useAuth, useAuthStore } from "@/context/AuthContext";

import type { WorkspaceResponse } from "@/lib/api/workspaces";

import {
  createWorkspaceFormValues,
  validateWorkspaceForm,
  prepareWorkspaceRequest,
  WORKSPACE_TIME_ZONES,
  WORKSPACE_NAME_MAX_LENGTH,
  type WorkspaceFormValues,
  type WorkspaceFormFailure,
} from "@/lib/workspace-form";

import { WorkspaceSubmission } from "@/lib/workspace-submission";

import { remainingSeconds } from "@/lib/auth-form";

type Props = {
  serverUserId: string;
};

export default function WorkspaceCreationForm({ serverUserId }: Props) {
  const { session, action } = useAuth();

  const { begin } = useSessionOperation();

  const authStore = useAuthStore();

  const router = useRouter();

  const {
    state: contextState,
    pending: contextPending,
    error: contextError,
    select,
    refresh,
  } = useWorkspace();

  const selectionLock = useRef(false);

  const [selecting, setSelecting] = useState(false);

  const [selectionError, setSelectionError] = useState<string | null>(null);

  const id = useId();

  const [submission] = useState(() => new WorkspaceSubmission());

  const [values, setValues] = useState(createWorkspaceFormValues);

  const [touched, setTouched] = useState({
    name: false,
    timeZone: false,
  });

  const [checked, setChecked] = useState(false);

  const [pending, setPending] = useState(false);

  const [failure, setFailure] = useState<WorkspaceFormFailure | null>(null);

  const [created, setCreated] = useState<WorkspaceResponse | null>(null);

  const [deadline, setDeadline] = useState(0);

  const [remaining, setRemaining] = useState(0);

  const errors = validateWorkspaceForm(values);

  const unknownOutcome = failure?.outcome === "unknown";

  const sessionReady =
    session.status === "authenticated" &&
    session.user.id === serverUserId &&
    action === null;

  const fieldsDisabled = pending || unknownOutcome || !sessionReady;

  const submitDisabled = fieldsDisabled || remaining > 0 || created !== null;

  useEffect(() => {
    return () => submission.cancel();
  }, [submission]);

  useEffect(() => {
    if (deadline === 0) return;

    const timer = window.setInterval(() => {
      const seconds = remainingSeconds(deadline);

      setRemaining(seconds);

      if (seconds === 0) {
        window.clearInterval(timer);
      }
    }, 250);

    return () => window.clearInterval(timer);
  }, [deadline]);

  function visibleError(field: keyof WorkspaceFormValues): string {
    return (
      (checked || touched[field] ? errors[field] : "") ||
      failure?.fields[field] ||
      ""
    );
  }

  const nameError = visibleError("name");

  const timeZoneError = visibleError("timeZone");

  function update(field: keyof WorkspaceFormValues, value: string) {
    if (fieldsDisabled) return;

    setValues((previous) => ({
      ...previous,
      [field]: value,
    }));

    setFailure(null);
  }

  async function handleSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();

    if (submitDisabled) return;

    setChecked(true);

    const prepared = prepareWorkspaceRequest(values);

    if (!prepared.valid) return;

    const task = submission.start(prepared.request);

    if (!task) return;

    setPending(true);
    setFailure(null);

    const result = await task;

    if (result.kind === "cancelled") return;

    setPending(false);

    if (result.kind === "success") {
      setCreated(result.workspace);
      return;
    }

    setFailure(result.failure);

    setDeadline(result.retryAt);

    setRemaining(remainingSeconds(result.retryAt));
  }

  async function handleContinueToDashboard() {
    if (
      !created ||
      !sessionReady ||
      contextState.status !== "ready" ||
      contextPending ||
      selectionLock.current
    ) {
      return;
    }

    const isCurrent = begin();

    if (!isCurrent) {
      return;
    }

    selectionLock.current = true;
    setSelecting(true);
    setSelectionError(null);

    try {
      const selected = await select(created.id);

      if (!isCurrent()) {
        return;
      }

      if (!selected) {
        setSelectionError(
          "Your workspace was created, but it could not be selected. Please try again.",
        );

        return;
      }

      router.replace("/dashboard");
    } finally {
      selectionLock.current = false;
      setSelecting(false);
    }
  }

  // Successful creation state.
  if (created) {
    return (
      <section aria-labelledby={`${id}-success`} className="space-y-6">
        <div className="flex size-14 items-center justify-center rounded-md border border-border bg-secondary">
          <CheckCircle2 className="size-7 text-success" aria-hidden="true" />
        </div>

        <div>
          <p className="eyebrow">WORKSPACE CREATED</p>

          <h1
            id={`${id}-success`}
            className="mt-3 font-display text-4xl font-bold tracking-tight"
          >
            You&apos;re all set.
          </h1>

          <p
            role="status"
            className="mt-3 text-sm leading-7 text-muted-foreground"
          >
            Your workspace has been successfully created.
          </p>
        </div>

        <dl className="divide-y divide-border rounded-lg border border-border bg-card">
          <div className="p-4">
            <dt className="eyebrow">Workspace</dt>

            <dd className="mt-2 wrap-break-word text-lg font-semibold">
              {created.name}
            </dd>
          </div>

          <div className="p-4">
            <dt className="eyebrow">Time zone</dt>

            <dd className="mt-2 wrap-break-word text-sm">{created.timeZone}</dd>
          </div>

          <div className="p-4">
            <dt className="eyebrow">Your role</dt>

            <dd className="mt-2 text-sm font-semibold capitalize">
              {created.currentUserRole}
            </dd>
          </div>
        </dl>

        {contextState.status === "loading" && !selecting && (
          <p role="status" className="text-xs text-muted-foreground">
            Checking workspace context...
          </p>
        )}

        {(selectionError ||
          contextError ||
          contextState.status === "error") && (
          <div
            role="alert"
            className="space-y-3 rounded-md border border-destructive/30 p-3 text-xs leading-6 text-destructive"
          >
            {selectionError && <p>{selectionError}</p>}

            {contextError && <p>{contextError}</p>}

            {contextState.status === "error" && (
              <Button
                type="button"
                variant="outline"
                disabled={!sessionReady || contextPending || selecting}
                onClick={() => void refresh()}
              >
                Retry context
              </Button>
            )}
          </div>
        )}

        <Button
          type="button"
          variant="brutal"
          size="lg"
          className="w-full"
          disabled={
            !sessionReady ||
            selecting ||
            contextPending ||
            contextState.status !== "ready"
          }
          aria-busy={selecting}
          onClick={() => void handleContinueToDashboard()}
        >
          {selecting ? (
            <>
              <Loader2
                className="size-4 animate-spin motion-reduce:animate-none"
                aria-hidden="true"
              />
              Selecting workspace...
            </>
          ) : (
            <>
              {selectionError
                ? "Retry workspace selection"
                : "Continue to dashboard"}
              <ArrowRight aria-hidden="true" />
            </>
          )}
        </Button>

        {sessionReady && (
          <Button variant="outline" size="lg" className="w-full" asChild>
            <Link href="/workspaces" prefetch={false}>
              View workspaces
            </Link>
          </Button>
        )}

        <p className="text-xs leading-6 text-muted-foreground">
          Workspace creation is connected to the backend. Dashboard business
          data remains a demo until workspace integration is completed.
        </p>
      </section>
    );
  }

  // Workspace creation state.
  return (
    <section aria-labelledby={`${id}-title`}>
      <div className="mb-7">
        <div className="mb-5 flex size-12 items-center justify-center rounded-md border-2 border-ink bg-brand text-ink shadow-brutal-xs">
          <Building2 className="size-6" aria-hidden="true" />
        </div>

        <p className="eyebrow">WORKSPACE SETUP</p>

        <h1
          id={`${id}-title`}
          className="mt-3 font-display text-4xl font-bold tracking-tight sm:text-5xl"
        >
          Create your workspace.
        </h1>

        <p className="mt-3 text-sm leading-7 text-muted-foreground">
          Give your creative space a name and set its time zone.
        </p>
      </div>

      <form
        noValidate
        onSubmit={handleSubmit}
        aria-busy={pending}
        className="space-y-5"
      >
        <fieldset disabled={fieldsDisabled} className="min-w-0 space-y-5">
          {/* Workspace name */}

          <div className="space-y-2">
            <Label htmlFor={`${id}-name`}>Workspace name</Label>

            <Input
              id={`${id}-name`}
              name="name"
              type="text"
              required
              autoComplete="off"
              placeholder="e.g. KodnaSoft Studio"
              maxLength={WORKSPACE_NAME_MAX_LENGTH}
              value={values.name}
              aria-invalid={Boolean(nameError)}
              aria-describedby={
                nameError
                  ? `${id}-name-help ${id}-name-error`
                  : `${id}-name-help`
              }
              onChange={(event) => update("name", event.target.value)}
              onBlur={() =>
                setTouched((previous) => ({
                  ...previous,
                  name: true,
                }))
              }
            />

            <p
              id={`${id}-name-help`}
              className="text-right text-xs text-muted-foreground"
            >
              {values.name.length}/{WORKSPACE_NAME_MAX_LENGTH}
            </p>

            {nameError && (
              <p
                id={`${id}-name-error`}
                role="alert"
                className="text-xs text-destructive"
              >
                {nameError}
              </p>
            )}
          </div>

          {/* Workspace time zone */}

          <div className="space-y-2">
            <Label htmlFor={`${id}-timezone`}>Time zone</Label>

            <select
              id={`${id}-timezone`}
              name="timeZone"
              required
              value={values.timeZone}
              aria-invalid={Boolean(timeZoneError)}
              aria-describedby={
                timeZoneError
                  ? `${id}-timezone-help ${id}-timezone-error`
                  : `${id}-timezone-help`
              }
              onChange={(event) => update("timeZone", event.target.value)}
              onBlur={() =>
                setTouched((previous) => ({
                  ...previous,
                  timeZone: true,
                }))
              }
              className="form-control h-11 aria-invalid:border-destructive disabled:opacity-50"
            >
              {WORKSPACE_TIME_ZONES.map((zone) => (
                <option key={zone.value} value={zone.value}>
                  {zone.label} — {zone.value}
                </option>
              ))}
            </select>

            <p
              id={`${id}-timezone-help`}
              className="text-xs leading-6 text-muted-foreground"
            >
              Used for your workspace scheduling preferences.
            </p>

            {timeZoneError && (
              <p
                id={`${id}-timezone-error`}
                role="alert"
                className="text-xs text-destructive"
              >
                {timeZoneError}
              </p>
            )}
          </div>
        </fieldset>

        {/* Ownership information */}

        <div className="flex items-start gap-3 rounded-lg border border-border bg-secondary/40 p-4">
          <ShieldCheck
            className="mt-0.5 size-5 shrink-0 text-brand-2"
            aria-hidden="true"
          />

          <p className="text-xs leading-6 text-muted-foreground">
            You will be assigned as the owner of this workspace automatically.
          </p>
        </div>

        {/* Server and network errors */}

        {failure && (
          <div
            role="alert"
            className="rounded-md border border-destructive/30 p-3 text-xs leading-6 text-destructive"
          >
            <p>{failure.message}</p>

            {unknownOutcome && (
              <p className="mt-2">
                Your workspace may have been created. Check your existing
                workspaces before attempting to create another one. If the
                outcome remains uncertain, contact an administrator.
              </p>
            )}
          </div>
        )}

        {remaining > 0 && (
          <p role="status" className="text-xs text-muted-foreground">
            Please wait {remaining}s before trying again.
          </p>
        )}

        {pending && (
          <p role="status" className="text-xs text-muted-foreground">
            Creating your workspace. Please keep this page open.
          </p>
        )}

        {/* Submit button */}

        <div className="space-y-3 border-t border-border pt-6">
          <Button
            type="submit"
            variant="brutal"
            size="lg"
            disabled={submitDisabled}
            className="w-full"
          >
            {pending && (
              <Loader2
                className="size-4 animate-spin motion-reduce:animate-none"
                aria-hidden="true"
              />
            )}

            {pending
              ? "Creating workspace…"
              : unknownOutcome
                ? "Verification required"
                : remaining > 0
                  ? `Try again in ${remaining}s`
                  : "Create workspace"}

            {!pending && !unknownOutcome && remaining === 0 && (
              <ArrowRight aria-hidden="true" />
            )}
          </Button>

          {!pending && sessionReady && (
            <Button variant="outline" className="w-full" asChild>
              <Link href="/workspaces" prefetch={false}>
                {unknownOutcome
                  ? "Check existing workspaces"
                  : "Back to workspaces"}
              </Link>
            </Button>
          )}
        </div>
      </form>
    </section>
  );
}
