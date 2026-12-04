"use client";

import { useState, type FormEvent } from "react";
import Link from "next/link";
import { CheckCircle2, UserRoundPlus } from "lucide-react";
import { Button } from "@/components/ui/button";
import { Input } from "@/components/ui/input";
import { Label } from "@/components/ui/label";
import { hasValidationErrors, validateRegister } from "@/lib/auth-validation";
import { register } from "@/lib/api/auth";
import { useAuthSubmission } from "@/hooks/useAuthSubmission";
import PasswordInput from "./PasswordInput";
import type { RegisterValues } from "@/types/auth/RegisterValues";

type FieldName = keyof RegisterValues;
const INITIAL_VALUES: RegisterValues = {
  fullName: "",
  email: "",
  password: "",
  confirmPassword: "",
};

export default function RegisterForm() {
  const submission = useAuthSubmission("register");
  const [values, setValues] = useState<RegisterValues>(INITIAL_VALUES);
  const [touched, setTouched] = useState<Record<FieldName, boolean>>({
    fullName: false,
    email: false,
    password: false,
    confirmPassword: false,
  });
  const [checked, setChecked] = useState(false);
  const errors = validateRegister(values);

  function update(field: FieldName, value: string) {
    setValues((previous) => ({ ...previous, [field]: value }));
    submission.clearFailure();
  }
  function touch(field: FieldName) {
    setTouched((previous) => ({ ...previous, [field]: true }));
  }
  function visibleError(field: FieldName) {
    return (
      (checked || touched[field] ? errors[field] : "") ||
      submission.failure?.fields[field] ||
      ""
    );
  }
  const fullNameError = visibleError("fullName");
  const emailError = visibleError("email");

  async function handleSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    if (submission.disabled) return;
    setChecked(true);
    submission.clearFailure();
    if (hasValidationErrors(errors)) return;
    await submission.run(
      (signal) =>
        register(
          {
            fullName: values.fullName.trim(),
            email: values.email.trim(),
            password: values.password,
          },
          signal,
        ),
      () => {
        setValues(INITIAL_VALUES);
        setTouched({
          fullName: false,
          email: false,
          password: false,
          confirmPassword: false,
        });
        setChecked(false);
      },
    );
  }

  return (
    <section aria-labelledby="register-title">
      <div className="mb-7">
        <p className="eyebrow">CREATE YOUR ACCOUNT</p>
        <h1
          id="register-title"
          className="mt-3 font-display text-4xl font-bold tracking-tight sm:text-5xl"
        >
          Join the flow.
        </h1>
        <p className="mt-3 text-sm leading-7 text-muted-foreground">
          Create your SocialFlow AI account.
        </p>
      </div>
      <div className="mb-7 flex items-start gap-3 rounded-lg border border-border bg-secondary/40 p-4">
        <UserRoundPlus
          size={18}
          aria-hidden="true"
          className="mt-0.5 shrink-0 text-brand-2"
        />
        <p className="text-xs leading-6 text-muted-foreground">
          After account creation, check your email for confirmation
          instructions. Sign in separately to access your account.
        </p>
      </div>
      {submission.succeeded ? (
        <div role="status" className="space-y-5">
          <div className="flex items-start gap-2 rounded-md border border-success/30 bg-success/10 p-3 text-xs leading-6">
            <CheckCircle2
              size={16}
              aria-hidden="true"
              className="mt-0.5 shrink-0 text-success"
            />
            <p>
              Account created. Check your email for confirmation instructions.
              Delivery may be delayed or unavailable. You can now sign in; email
              verification is still required for password recovery.
            </p>
          </div>
          <Button asChild variant="brutal" className="w-full">
            <Link href="/login">Continue to sign in</Link>
          </Button>
        </div>
      ) : (
        <form
          noValidate
          onSubmit={handleSubmit}
          className="space-y-5"
          aria-busy={submission.pending}
        >
          <fieldset disabled={submission.pending} className="min-w-0 space-y-5">
            <div className="space-y-2">
              <Label htmlFor="register-name">Full name</Label>
              <Input
                id="register-name"
                name="fullName"
                type="text"
                autoComplete="name"
                placeholder="Alex Morgan"
                value={values.fullName}
                aria-invalid={Boolean(fullNameError)}
                aria-describedby={
                  fullNameError ? "register-name-error" : undefined
                }
                onChange={(event) => update("fullName", event.target.value)}
                onBlur={() => touch("fullName")}
              />
              {fullNameError && (
                <p
                  id="register-name-error"
                  role="alert"
                  className="text-xs text-destructive"
                >
                  {fullNameError}
                </p>
              )}
            </div>
            <div className="space-y-2">
              <Label htmlFor="register-email">Email address</Label>
              <Input
                id="register-email"
                name="email"
                type="email"
                inputMode="email"
                autoComplete="email"
                placeholder="name@example.com"
                value={values.email}
                aria-invalid={Boolean(emailError)}
                aria-describedby={
                  emailError ? "register-email-error" : undefined
                }
                onChange={(event) => update("email", event.target.value)}
                onBlur={() => touch("email")}
              />
              {emailError && (
                <p
                  id="register-email-error"
                  role="alert"
                  className="text-xs text-destructive"
                >
                  {emailError}
                </p>
              )}
            </div>
            <PasswordInput
              id="register-password"
              label="Password"
              value={values.password}
              onChange={(value) => update("password", value)}
              onBlur={() => touch("password")}
              error={visibleError("password")}
              autoComplete="new-password"
              hint="12–128 characters, with uppercase, lowercase, digit and non-alphanumeric character."
            />
            <PasswordInput
              id="register-confirm-password"
              label="Confirm password"
              value={values.confirmPassword}
              onChange={(value) => update("confirmPassword", value)}
              onBlur={() => touch("confirmPassword")}
              error={visibleError("confirmPassword")}
              autoComplete="new-password"
            />
          </fieldset>
          {submission.failure && (
            <p
              role="alert"
              className="rounded-md border border-destructive/30 p-3 text-xs leading-6 text-destructive"
            >
              {submission.failure.message}
            </p>
          )}
          {submission.remaining > 0 && (
            <p role="status" className="text-xs text-muted-foreground">
              Please wait {submission.remaining}s before trying again.
            </p>
          )}
          <div className="space-y-3 border-t border-border pt-6">
            <Button
              type="submit"
              variant="brutal"
              disabled={submission.disabled}
              className="w-full"
            >
              {submission.pending
                ? "Creating account…"
                : submission.remaining > 0
                  ? `Try again in ${submission.remaining}s`
                  : "Create account"}
            </Button>
          </div>
        </form>
      )}
      <p className="mt-7 text-center text-sm text-muted-foreground">
        Need a new verification link?{" "}
        <Link
          href="/resend-confirmation"
          className="font-semibold text-foreground hover:text-brand-2 hover:underline"
        >
          Resend confirmation
        </Link>
      </p>
      <p className="mt-7 text-center text-sm text-muted-foreground">
        Already have an account?{" "}
        <Link
          href="/login"
          className="font-semibold text-foreground hover:text-brand-2 hover:underline"
        >
          Sign in
        </Link>
      </p>
    </section>
  );
}
