"use client";

import { useEffect, useState, type ReactNode } from "react";

import { useRouter } from "next/navigation";
import Link from "next/link";

import { Loader2, TriangleAlert } from "lucide-react";

import { Button } from "@/components/ui/button";
import { useWorkspace } from "@/context/WorkspaceContext";

type Props = {
  children: ReactNode;
};

export default function WorkspaceGuard({ children }: Props) {
  const router = useRouter();

  const { state, activeWorkspace, pending, refresh } = useWorkspace();

  const currentWorkspaceId = activeWorkspace?.id.toLowerCase() ?? null;

  const [admittedWorkspaceId, setAdmittedWorkspaceId] = useState<string | null>(
    null,
  );

  // Reset the application subtree only after an
  // authoritative workspace context has been received.
  if (
    state.status === "ready" &&
    !pending &&
    admittedWorkspaceId !== currentWorkspaceId
  ) {
    setAdmittedWorkspaceId(currentWorkspaceId);
  }

  // An unavailable context must not retain application state.
  if (state.status === "error" && admittedWorkspaceId !== null) {
    setAdmittedWorkspaceId(null);
  }

  const requiresSelection =
    state.status === "ready" && currentWorkspaceId === null && !pending;

  useEffect(() => {
    if (requiresSelection) {
      router.replace("/workspaces");
    }
  }, [requiresSelection, router]);

  const allowed =
    state.status === "ready" &&
    !pending &&
    currentWorkspaceId !== null &&
    admittedWorkspaceId === currentWorkspaceId;

  const retainChildren =
    admittedWorkspaceId !== null &&
    (allowed || state.status === "loading" || pending);

  return (
    <>
      {retainChildren && (
        <div
          key={admittedWorkspaceId}
          hidden={!allowed}
          inert={!allowed}
          data-workspace-id={admittedWorkspaceId}
        >
          {children}
        </div>
      )}

      {!allowed && (
        <section
          className="flex min-h-screen items-center
            justify-center bg-background p-6"
        >
          <div
            className="w-full max-w-md space-y-5
              rounded-xl border border-border
              bg-card p-8 text-center"
          >
            {state.status === "error" ? (
              <>
                <TriangleAlert
                  className="mx-auto size-10
                    text-destructive"
                  aria-hidden="true"
                />

                <h1 className="text-xl font-bold">Workspace unavailable</h1>

                <p role="alert" className="text-sm text-muted-foreground">
                  Unable to verify your active workspace. Please try again.
                </p>

                <Button
                  type="button"
                  className="w-full"
                  disabled={pending}
                  onClick={() => void refresh()}
                >
                  Retry context
                </Button>

                <Button variant="outline" className="w-full" asChild>
                  <Link href="/workspaces" prefetch={false}>
                    View workspaces
                  </Link>
                </Button>
              </>
            ) : (
              <div role="status" className="space-y-4">
                <Loader2
                  className="mx-auto size-8 animate-spin"
                  aria-hidden="true"
                />

                <p className="text-sm text-muted-foreground">
                  {requiresSelection
                    ? "Redirecting to your workspaces..."
                    : pending
                      ? "Updating your workspace..."
                      : "Checking your workspace..."}
                </p>
              </div>
            )}
          </div>
        </section>
      )}
    </>
  );
}
