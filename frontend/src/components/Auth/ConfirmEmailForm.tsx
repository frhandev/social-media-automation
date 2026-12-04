"use client";

import type { FormEvent } from "react";
import Link from "next/link";
import { Mail } from "lucide-react";
import { confirmEmail } from "@/lib/api/auth";
import type { RecoveryLinkResult } from "@/lib/auth-recovery";
import { useRecoveryLink } from "@/hooks/useRecoveryLink";
import { useAuthSubmission } from "@/hooks/useAuthSubmission";
import {
  RecoveryFeedback,
  RecoveryLinkProblem,
  RecoverySubmit,
  RecoverySuccess,
} from "./RecoveryFeedback";
import { useAuth } from "@/context/AuthContext";

function ConfirmationContent({
  result,
  forget,
}: {
  result: RecoveryLinkResult;
  forget: () => void;
}) {
  const { notifySessionChanged } = useAuth();
  const submission = useAuthSubmission("confirm");
  const link =
    result.status === "ready" && result.link.kind === "confirm"
      ? result.link
      : null;
  async function handleSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    if (!link || submission.disabled) return;
    await submission.run(
      (signal) =>
        confirmEmail(
          { userId: link.userId, confirmationToken: link.confirmationToken },
          signal,
        ),
      () => {
        forget();
        notifySessionChanged();
      },
    );
  }
  if (submission.succeeded)
    return (
      <RecoverySuccess message="Your email address has been confirmed. Sign in to your account when you are ready." />
    );
  if (!link)
    return (
      <RecoveryLinkProblem result={result} requestPath="/resend-confirmation" />
    );
  return (
    <form
      onSubmit={handleSubmit}
      className="space-y-5"
      aria-busy={submission.pending}
    >
      <p className="text-sm leading-7 text-muted-foreground">
        Only confirm if you created this account. Opening the link does not
        confirm your email automatically.
      </p>
      <RecoveryFeedback
        failure={submission.failure}
        remaining={submission.remaining}
      />
      <RecoverySubmit
        pending={submission.pending}
        remaining={submission.remaining}
        disabled={submission.disabled}
        idleLabel="Confirm email"
        pendingLabel="Confirming…"
      />
      <Link
        href="/resend-confirmation"
        className="text-xs font-semibold text-brand-2 hover:underline"
      >
        Request a new confirmation link
      </Link>
    </form>
  );
}

export default function ConfirmEmailForm() {
  const { snapshot, forget } = useRecoveryLink("confirm");
  return (
    <section aria-labelledby="confirm-title">
      <div className="mb-7">
        <p className="eyebrow">EMAIL VERIFICATION</p>
        <h1
          id="confirm-title"
          className="mt-3 font-display text-4xl font-bold tracking-tight sm:text-5xl"
        >
          Confirm your email.
        </h1>
        <p className="mt-3 text-sm leading-7 text-muted-foreground">
          Verify ownership of your email address.
        </p>
      </div>
      <div className="mb-7 flex items-start gap-3 rounded-lg border border-border bg-secondary/40 p-4">
        <Mail
          size={18}
          aria-hidden="true"
          className="mt-0.5 shrink-0 text-brand-2"
        />
        <p className="text-xs leading-6 text-muted-foreground">
          Confirmation links expire 24 hours after generation. Do not confirm an
          account you did not create.
        </p>
      </div>
      <ConfirmationContent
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
