import Link from "next/link";
import { CheckCircle2 } from "lucide-react";
import { Button } from "@/components/ui/button";
import type { AuthFormFailure } from "@/lib/auth-form";
import type { RecoveryLinkResult } from "@/lib/auth-recovery";

export function RecoveryFeedback({
  failure,
  remaining,
}: {
  failure: AuthFormFailure | null;
  remaining: number;
}) {
  return (
    <>
      {failure && (
        <p
          role="alert"
          className="rounded-md border border-destructive/30 p-3 text-xs leading-6 text-destructive"
        >
          {failure.message}
        </p>
      )}
      {remaining > 0 && (
        <p role="status" className="text-xs text-muted-foreground">
          Please wait {remaining}s before trying again.
        </p>
      )}
    </>
  );
}

export function RecoverySubmit({
  pending,
  remaining,
  disabled,
  idleLabel,
  pendingLabel,
}: {
  pending: boolean;
  remaining: number;
  disabled: boolean;
  idleLabel: string;
  pendingLabel: string;
}) {
  return (
    <div className="space-y-3 border-t border-border pt-6">
      <Button
        type="submit"
        variant="brutal"
        disabled={disabled}
        className="w-full"
      >
        {pending
          ? pendingLabel
          : remaining > 0
            ? `Try again in ${remaining}s`
            : idleLabel}
      </Button>
    </div>
  );
}

export function RecoverySuccess({ message }: { message: string }) {
  return (
    <div className="space-y-5">
      <div
        role="status"
        className="flex items-start gap-2 rounded-md border border-success/30 bg-success/10 p-3 text-xs leading-6"
      >
        <CheckCircle2
          size={16}
          aria-hidden="true"
          className="mt-0.5 shrink-0 text-success"
        />
        <p>{message}</p>
      </div>
      <Button asChild variant="brutal" className="w-full">
        <Link href="/login">Continue to sign in</Link>
      </Button>
    </div>
  );
}

export function RecoveryLinkProblem({
  result,
  requestPath,
}: {
  result: RecoveryLinkResult;
  requestPath: string;
}) {
  if (result.status === "loading")
    return (
      <p role="status" className="text-sm text-muted-foreground">
        Checking your link…
      </p>
    );
  return (
    <div className="space-y-5">
      <p
        role="alert"
        className="rounded-md border border-destructive/30 p-3 text-xs leading-6 text-destructive"
      >
        {result.status === "cleanup-failed"
          ? "We could not safely clean the link from the address bar. Close this page and open a new link."
          : "This link is missing or malformed. Open the original email link or request a new one."}
      </p>
      <Button asChild variant="brutal" className="w-full">
        <Link href={requestPath}>Request a new link</Link>
      </Button>
    </div>
  );
}
