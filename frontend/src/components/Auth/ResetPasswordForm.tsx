"use client";

import { useState, type FormEvent } from "react";
import Link from "next/link";
import { LockKeyhole } from "lucide-react";
import { resetPassword } from "@/lib/api/auth";
import {
  validateResetPassword,
  type RecoveryLinkResult,
} from "@/lib/auth-recovery";
import { useRecoveryLink } from "@/hooks/useRecoveryLink";
import { useAuthSubmission } from "@/hooks/useAuthSubmission";
import PasswordInput from "./PasswordInput";
import {
  RecoveryFeedback,
  RecoveryLinkProblem,
  RecoverySubmit,
  RecoverySuccess,
} from "./RecoveryFeedback";
import { useAuth } from "@/context/AuthContext";

function ResetContent({
  result,
  forget,
}: {
  result: RecoveryLinkResult;
  forget: () => void;
}) {
  const { notifySessionChanged } = useAuth();
  const submission = useAuthSubmission("reset");
  const [password, setPassword] = useState("");
  const [confirmation, setConfirmation] = useState("");
  const [checked, setChecked] = useState(false);
  const [touched, setTouched] = useState({
    password: false,
    confirmPassword: false,
  });
  const errors = validateResetPassword(password, confirmation);
  const link =
    result.status === "ready" && result.link.kind === "reset"
      ? result.link
      : null;
  function visibleError(field: keyof typeof errors) {
    return (
      (checked || touched[field] ? errors[field] : "") ||
      submission.failure?.fields[field] ||
      ""
    );
  }
  async function handleSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    if (!link || submission.disabled) return;
    setChecked(true);
    submission.clearFailure();
    if (Object.values(errors).some(Boolean)) return;
    await submission.run(
      (signal) =>
        resetPassword(
          {
            email: link.email,
            resetToken: link.resetToken,
            newPassword: password,
          },
          signal,
        ),
      () => {
        setPassword("");
        setConfirmation("");
        forget();
        notifySessionChanged();
      },
    );
  }
  if (submission.succeeded)
    return (
      <RecoverySuccess message="Your password has been updated. Sign in with your new password." />
    );
  if (!link)
    return (
      <RecoveryLinkProblem result={result} requestPath="/forgot-password" />
    );
  return (
    <form
      noValidate
      onSubmit={handleSubmit}
      className="space-y-5"
      aria-busy={submission.pending}
    >
      <fieldset disabled={submission.pending} className="min-w-0 space-y-5">
        <PasswordInput
          id="reset-password"
          label="New password"
          value={password}
          autoComplete="new-password"
          onChange={(value) => {
            setPassword(value);
            submission.clearFailure();
          }}
          onBlur={() => setTouched((old) => ({ ...old, password: true }))}
          error={visibleError("password")}
          hint="12–128 characters, with uppercase, lowercase, digit and non-alphanumeric character."
        />
        <PasswordInput
          id="reset-confirm-password"
          label="Confirm new password"
          value={confirmation}
          autoComplete="new-password"
          onChange={(value) => {
            setConfirmation(value);
            submission.clearFailure();
          }}
          onBlur={() =>
            setTouched((old) => ({ ...old, confirmPassword: true }))
          }
          error={visibleError("confirmPassword")}
        />
      </fieldset>
      <RecoveryFeedback
        failure={submission.failure}
        remaining={submission.remaining}
      />
      <RecoverySubmit
        pending={submission.pending}
        remaining={submission.remaining}
        disabled={submission.disabled}
        idleLabel="Reset password"
        pendingLabel="Updating password…"
      />
      <Link
        href="/forgot-password"
        className="text-xs font-semibold text-brand-2 hover:underline"
      >
        Request a new reset link
      </Link>
    </form>
  );
}

export default function ResetPasswordForm() {
  const { snapshot, forget } = useRecoveryLink("reset");
  return (
    <section aria-labelledby="reset-title">
      <div className="mb-7">
        <p className="eyebrow">ACCOUNT RECOVERY</p>
        <h1
          id="reset-title"
          className="mt-3 font-display text-4xl font-bold tracking-tight sm:text-5xl"
        >
          Set a new password.
        </h1>
        <p className="mt-3 text-sm leading-7 text-muted-foreground">
          Choose a new password for your account.
        </p>
      </div>
      <div className="mb-7 flex items-start gap-3 rounded-lg border border-border bg-secondary/40 p-4">
        <LockKeyhole
          size={18}
          aria-hidden="true"
          className="mt-0.5 shrink-0 text-brand-2"
        />
        <p className="text-xs leading-6 text-muted-foreground">
          Reset links expire 30 minutes after generation. If you reload this
          page, reopen the original email link.
        </p>
      </div>
      <ResetContent
        key={snapshot.revision}
        result={snapshot.result}
        forget={() => forget(snapshot.revision)}
      />
      <p className="mt-7 text-center text-sm text-muted-foreground">
        <Link
          href="/login"
          className="font-semibold text-foreground hover:text-brand-2 hover:underline"
        >
          Back to sign in
        </Link>
      </p>
    </section>
  );
}
