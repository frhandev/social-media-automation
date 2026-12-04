"use client";

import { useState, type FormEvent } from "react";
import Link from "next/link";
import { ArrowLeft, Mail } from "lucide-react";
import { Input } from "@/components/ui/input";
import { Label } from "@/components/ui/label";
import { forgotPassword, resendConfirmation } from "@/lib/api/auth";
import { validateEmail } from "@/lib/auth-validation";
import { useAuthSubmission } from "@/hooks/useAuthSubmission";
import {
  RecoveryFeedback,
  RecoverySubmit,
  RecoverySuccess,
} from "./RecoveryFeedback";

export default function RecoveryEmailForm({
  mode,
}: {
  mode: "forgot" | "resend";
}) {
  const isForgot = mode === "forgot";
  const submission = useAuthSubmission(mode);
  const [email, setEmail] = useState("");
  const [touched, setTouched] = useState(false);
  const [checked, setChecked] = useState(false);
  const error = validateEmail(email);
  const visibleError =
    (touched || checked ? error : "") || submission.failure?.fields.email || "";
  const id = `${mode}-email`;

  async function handleSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    if (submission.disabled) return;
    setChecked(true);
    submission.clearFailure();
    if (error) return;
    const action = isForgot ? forgotPassword : resendConfirmation;
    await submission.run(
      (signal) => action({ email: email.trim() }, signal),
      () => {
        setEmail("");
        setChecked(false);
        setTouched(false);
      },
    );
  }
  return (
    <section aria-labelledby={`${mode}-title`}>
      <div className="mb-7">
        <p className="eyebrow">
          {isForgot ? "ACCOUNT RECOVERY" : "EMAIL VERIFICATION"}
        </p>
        <h1
          id={`${mode}-title`}
          className="mt-3 font-display text-4xl font-bold tracking-tight sm:text-5xl"
        >
          {isForgot ? "Forgot your password?" : "Resend confirmation."}
        </h1>
        <p className="mt-3 text-sm leading-7 text-muted-foreground">
          {isForgot
            ? "Request a link to reset your password."
            : "Request a new email verification link."}
        </p>
      </div>
      <div className="mb-7 flex items-start gap-3 rounded-lg border border-border bg-secondary/40 p-4">
        <Mail
          size={18}
          aria-hidden="true"
          className="mt-0.5 shrink-0 text-brand-2"
        />
        <p className="text-xs leading-6 text-muted-foreground">
          {isForgot
            ? "Password recovery requires a verified email address. If you have not verified yours, request a confirmation link first."
            : "If your account is eligible, confirmation instructions will be sent. A request is not proof of delivery."}
        </p>
      </div>
      {submission.succeeded ? (
        <RecoverySuccess
          message={
            isForgot
              ? "If the account is eligible, password recovery instructions will be sent. Check your email. Delivery may be delayed or unavailable."
              : "If the account is eligible, email confirmation instructions will be sent. Check your email. Delivery may be delayed or unavailable."
          }
        />
      ) : (
        <form
          noValidate
          onSubmit={handleSubmit}
          className="space-y-5"
          aria-busy={submission.pending}
        >
          <fieldset disabled={submission.pending} className="min-w-0 space-y-2">
            <Label htmlFor={id}>Email address</Label>
            <Input
              id={id}
              name="email"
              type="email"
              inputMode="email"
              autoComplete="email"
              placeholder="name@example.com"
              value={email}
              aria-invalid={Boolean(visibleError)}
              aria-describedby={visibleError ? `${id}-error` : undefined}
              onChange={(event) => {
                setEmail(event.target.value);
                submission.clearFailure();
              }}
              onBlur={() => setTouched(true)}
            />
            {visibleError && (
              <p
                id={`${id}-error`}
                role="alert"
                className="text-xs text-destructive"
              >
                {visibleError}
              </p>
            )}
          </fieldset>
          <RecoveryFeedback
            failure={submission.failure}
            remaining={submission.remaining}
          />
          <RecoverySubmit
            pending={submission.pending}
            remaining={submission.remaining}
            disabled={submission.disabled}
            idleLabel={isForgot ? "Send reset link" : "Send confirmation link"}
            pendingLabel="Sending…"
          />
        </form>
      )}
      {isForgot && (
        <p className="mt-7 text-center text-sm text-muted-foreground">
          Need to verify your email?{" "}
          <Link
            href="/resend-confirmation"
            className="font-semibold text-foreground hover:text-brand-2 hover:underline"
          >
            Resend confirmation
          </Link>
        </p>
      )}
      <Link
        href="/login"
        className="mt-8 inline-flex items-center gap-2 text-sm font-semibold text-foreground hover:text-brand-2"
      >
        <ArrowLeft size={16} aria-hidden="true" />
        Back to sign in
      </Link>
    </section>
  );
}
