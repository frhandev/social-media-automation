"use client";

import { useEffect, useRef, useState } from "react";

import Link from "next/link";
import { useRouter } from "next/navigation";

import {
  Building2,
  Check,
  ChevronsUpDown,
  Loader2,
  Plus,
  Settings,
  TriangleAlert,
} from "lucide-react";

import { Button } from "@/components/ui/button";

import { useWorkspace } from "@/context/WorkspaceContext";

import {
  getWorkspaces,
  type WorkspaceListResponse,
} from "@/lib/api/workspaces";

type Props = {
  onNavigate?: () => void;
};

type ListState =
  | { status: "idle" }
  | { status: "loading" }
  | {
      status: "ready";
      data: WorkspaceListResponse;
    }
  | { status: "error" };

export default function WorkspaceSwitcher({ onNavigate }: Props) {
  const router = useRouter();

  const { state, activeWorkspace, pending, error, select, refresh } =
    useWorkspace();

  const [open, setOpen] = useState(false);

  const [list, setList] = useState<ListState>({
    status: "idle",
  });

  const [selectingId, setSelectingId] = useState<string | null>(null);

  const requestRef = useRef<AbortController | null>(null);

  const selectionLock = useRef(false);

  const selectionDisabled =
    state.status !== "ready" || pending || selectingId !== null;

  useEffect(() => {
    return () => {
      const request = requestRef.current;

      requestRef.current = null;

      request?.abort();
    };
  }, []);

  async function loadWorkspaces() {
    requestRef.current?.abort();

    const controller = new AbortController();

    requestRef.current = controller;

    setList({ status: "loading" });

    const timer = setTimeout(() => controller.abort(), 15_000);

    try {
      const data = await getWorkspaces(
        {
          page: 1,
          pageSize: 20,
        },
        controller.signal,
      );

      if (requestRef.current !== controller) {
        return;
      }

      setList({
        status: "ready",
        data,
      });
    } catch {
      if (requestRef.current !== controller) {
        return;
      }

      setList({ status: "error" });
    } finally {
      clearTimeout(timer);

      if (requestRef.current === controller) {
        requestRef.current = null;
      }
    }
  }

  function toggleMenu() {
    if (pending || selectionLock.current) {
      return;
    }

    if (open) {
      const request = requestRef.current;

      requestRef.current = null;

      request?.abort();

      setOpen(false);

      return;
    }

    setOpen(true);

    void loadWorkspaces();
  }

  async function handleSelect(workspaceId: string) {
    if (selectionDisabled || selectionLock.current) {
      return;
    }

    if (activeWorkspace?.id.toLowerCase() === workspaceId.toLowerCase()) {
      setOpen(false);

      onNavigate?.();

      return;
    }

    selectionLock.current = true;

    setSelectingId(workspaceId);

    try {
      const selected = await select(workspaceId);

      if (!selected) {
        return;
      }

      setOpen(false);

      onNavigate?.();

      router.refresh();
    } finally {
      selectionLock.current = false;

      setSelectingId(null);
    }
  }

  const workspaceName =
    state.status === "loading"
      ? "Checking workspace..."
      : state.status === "error"
        ? "Workspace unavailable"
        : (activeWorkspace?.name ?? "Select workspace");

  return (
    <div className="space-y-3">
      <Button
        type="button"
        variant="outline"
        className="h-auto w-full justify-between px-3 py-3"
        aria-expanded={open}
        disabled={pending || selectingId !== null}
        onClick={toggleMenu}
      >
        <span className="flex min-w-0 items-center gap-2">
          {pending ? (
            <Loader2
              className="size-4 shrink-0 animate-spin motion-reduce:animate-none"
              aria-hidden="true"
            />
          ) : (
            <Building2 className="size-4 shrink-0" aria-hidden="true" />
          )}

          <span className="min-w-0 truncate">{workspaceName}</span>
        </span>

        <ChevronsUpDown
          className="size-4 shrink-0 text-muted-foreground"
          aria-hidden="true"
        />
      </Button>

      {activeWorkspace && (
        <p className="px-1 text-[11px] capitalize text-muted-foreground">
          {activeWorkspace.role}
        </p>
      )}

      {error && (
        <div
          role="alert"
          className="space-y-2 rounded-md border border-destructive p-3"
        >
          <p className="flex items-start gap-2 text-xs">
            <TriangleAlert
              className="size-4 shrink-0 text-destructive"
              aria-hidden="true"
            />

            <span className="wrap-anywhere">{error}</span>
          </p>

          {state.status === "error" && (
            <Button
              type="button"
              variant="outline"
              className="w-full"
              disabled={pending}
              onClick={() => void refresh()}
            >
              Retry context
            </Button>
          )}
        </div>
      )}

      {open && (
        <section
          aria-label="Switch workspace"
          className="space-y-3 rounded-md border border-border bg-card p-2"
        >
          <p className="px-2 py-1 text-xs font-medium text-muted-foreground">
            Switch workspace
          </p>

          {list.status === "loading" && (
            <p
              role="status"
              className="flex items-center gap-2 px-2 py-3 text-xs"
            >
              <Loader2
                className="size-4 animate-spin motion-reduce:animate-none"
                aria-hidden="true"
              />
              Loading workspaces...
            </p>
          )}

          {list.status === "error" && (
            <div className="space-y-2 p-2">
              <p role="alert" className="text-xs text-destructive">
                Unable to load workspaces.
              </p>

              <Button
                type="button"
                variant="outline"
                className="w-full"
                onClick={() => void loadWorkspaces()}
              >
                Try again
              </Button>
            </div>
          )}

          {list.status === "ready" && (
            <>
              {list.data.items.length === 0 && (
                <p className="p-2 text-xs text-muted-foreground">
                  No workspaces available.
                </p>
              )}

              <ul className="max-h-60 space-y-1 overflow-y-auto">
                {list.data.items.map((workspace) => {
                  const active =
                    activeWorkspace?.id.toLowerCase() ===
                    workspace.id.toLowerCase();

                  const selecting = selectingId === workspace.id;

                  return (
                    <li key={workspace.id}>
                      <Button
                        type="button"
                        variant={active ? "outline" : "ghost"}
                        className="w-full justify-start gap-2"
                        disabled={selectionDisabled}
                        aria-current={active ? "true" : undefined}
                        aria-label={`Switch to ${workspace.name}`}
                        onClick={() => {
                          void handleSelect(workspace.id);
                        }}
                      >
                        {selecting ? (
                          <Loader2
                            className="size-4 shrink-0 animate-spin motion-reduce:animate-none"
                            aria-hidden="true"
                          />
                        ) : active ? (
                          <Check
                            className="size-4 shrink-0"
                            aria-hidden="true"
                          />
                        ) : (
                          <Building2
                            className="size-4 shrink-0"
                            aria-hidden="true"
                          />
                        )}

                        <span className="min-w-0 truncate">
                          {workspace.name}
                        </span>
                      </Button>
                    </li>
                  );
                })}
              </ul>

              {list.data.totalPages > 1 && (
                <p className="px-2 text-xs text-muted-foreground">
                  Showing {list.data.items.length} of {list.data.totalItems}{" "}
                  workspaces. View all in workspace management.
                </p>
              )}
            </>
          )}

          <div className="space-y-1 border-t border-border pt-2">
            <Button variant="ghost" className="w-full justify-start" asChild>
              <Link href="/workspaces" prefetch={false} onClick={onNavigate}>
                <Settings className="size-4" aria-hidden="true" />
                Manage workspaces
              </Link>
            </Button>

            <Button variant="ghost" className="w-full justify-start" asChild>
              <Link
                href="/workspaces/new"
                prefetch={false}
                onClick={onNavigate}
              >
                <Plus className="size-4" aria-hidden="true" />
                Create workspace
              </Link>
            </Button>
          </div>
        </section>
      )}
    </div>
  );
}
