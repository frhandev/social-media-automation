"use client";

import { useState, type FormEvent } from "react";
import Link from "next/link";
import { useRouter } from "next/navigation";
import { ArrowRight, LockKeyhole } from "lucide-react";
import { Button } from "@/components/ui/button";
import { Input } from "@/components/ui/input";
import { Label } from "@/components/ui/label";
import { hasValidationErrors, validateLogin } from "@/lib/auth-validation";
import { useAuth } from "@/context/AuthContext";
import { useAuthSubmission } from "@/hooks/useAuthSubmission";
import PasswordInput from "./PasswordInput";
import type { LoginValues } from "@/types/auth/LoginValues";

export default function LoginForm() {
  const router = useRouter();

  const { signIn } = useAuth();

  const submission = useAuthSubmission("login");
  const [values, setValues] = useState<LoginValues>({
    email: "",
    password: "",
  });
  const [touched, setTouched] = useState({ email: false, password: false });
  const [checked, setChecked] = useState(false);
  const errors = validateLogin(values);

  function visibleError(field: keyof LoginValues) {
    return (
      (checked || touched[field] ? errors[field] : "") ||
      submission.failure?.fields[field] ||
      ""
    );
  }
  const emailError = visibleError("email");
  const passwordError = visibleError("password");

  function update(field: keyof LoginValues, value: string) {
    setValues((previous) => ({ ...previous, [field]: value }));
    submission.clearFailure();
  }

  async function handleSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();

    if (submission.disabled) return;

    setChecked(true);

    submission.clearFailure();

    if (hasValidationErrors(errors)) return;

    await submission.run(
      (signal) =>
        signIn(
          {
            email: values.email.trim(),
            password: values.password,
          },
          signal,
        ),

      () => {
        setValues({
          email: "",
          password: "",
        });

        setChecked(false);

        setTouched({
          email: false,
          password: false,
        });

        router.replace("/dashboard");
      },
    );
  }

  return (
    <section aria-labelledby="login-title">
      <div className="mb-7">
        <p className="eyebrow">ACCOUNT ACCESS</p>
        <h1
          id="login-title"
          className="mt-3 font-display text-4xl font-bold tracking-tight sm:text-5xl"
        >
          Welcome back.
        </h1>
        <p className="mt-3 text-sm leading-7 text-muted-foreground">
          Sign in to your creative workspace.
        </p>
      </div>
      <div className="mb-7 flex items-start gap-3 rounded-lg border border-border bg-secondary/40 p-4">
        <LockKeyhole
          size={18}
          aria-hidden="true"
          className="mt-0.5 shrink-0 text-brand-2"
        />
        <p className="text-xs leading-6 text-muted-foreground">
          Use your account email and password. The workspace currently contains
          demo business data.
        </p>
      </div>
      <form
        noValidate
        onSubmit={handleSubmit}
        className="space-y-5"
        aria-busy={submission.pending}
      >
        <fieldset
          disabled={submission.pending || submission.succeeded}
          className="min-w-0 space-y-5"
        >
          <div className="space-y-2">
            <Label htmlFor="login-email">Email address</Label>
            <Input
              id="login-email"
              name="email"
              type="email"
              inputMode="email"
              autoComplete="email"
              placeholder="name@example.com"
              value={values.email}
              aria-invalid={Boolean(emailError)}
              aria-describedby={emailError ? "login-email-error" : undefined}
              onChange={(event) => update("email", event.target.value)}
              onBlur={() =>
                setTouched((previous) => ({ ...previous, email: true }))
              }
            />
            {emailError && (
              <p
                id="login-email-error"
                role="alert"
                className="text-xs text-destructive"
              >
                {emailError}
              </p>
            )}
          </div>
          <div className="space-y-2">
            <div className="flex justify-end">
              <Link
                href="/forgot-password"
                className="text-xs font-semibold text-brand-2 hover:underline"
              >
                Forgot password?
              </Link>
            </div>
            <PasswordInput
              id="login-password"
              label="Password"
              value={values.password}
              onChange={(value) => update("password", value)}
              onBlur={() =>
                setTouched((previous) => ({ ...previous, password: true }))
              }
              error={passwordError}
              autoComplete="current-password"
            />
          </div>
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
        {submission.succeeded && (
          <p role="status" className="text-xs text-success">
            Signed in. Opening your workspace…{" "}
            <Link href="/dashboard" className="underline">
              Continue
            </Link>
          </p>
        )}
        <div className="space-y-3 border-t border-border pt-6">
          <Button
            type="submit"
            variant="brutal"
            disabled={submission.disabled}
            className="w-full"
          >
            {submission.succeeded
              ? "Signed in"
              : submission.pending
                ? "Signing in…"
                : submission.remaining > 0
                  ? `Try again in ${submission.remaining}s`
                  : "Sign in"}
          </Button>
        </div>
      </form>
      <p className="mt-7 text-center text-sm text-muted-foreground">
        Don&apos;t have an account?{" "}
        <Link
          href="/register"
          className="font-semibold text-foreground hover:text-brand-2 hover:underline"
        >
          Sign up
        </Link>
      </p>
      <p className="mt-7 text-center text-sm text-muted-foreground">
        Need a new verification link?{" "}
        <Link
          href="/resend-confirmation"
          className="font-semibold text-foreground hover:text-brand-2 hover:underline"
        >
          Resend confirmation
        </Link>
      </p>
      <div className="mt-7 border-t border-border pt-6">
        <Link
          href="/dashboard"
          className="inline-flex w-full items-center justify-center gap-2 rounded-md border border-border bg-card px-4 py-3 text-sm font-semibold transition-colors hover:bg-secondary"
        >
          Explore demo without signing in{" "}
          <ArrowRight size={16} aria-hidden="true" />
        </Link>
      </div>
    </section>
  );
}
