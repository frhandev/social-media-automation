import { ApiError } from "./api/ApiError";

import {
  createWorkspace,
  type CreateWorkspaceRequest,
  type WorkspaceResponse,
} from "./api/workspaces";

import { AuthSubmissionGate, cooldownDeadline } from "./auth-form";

import {
  describeWorkspaceFailure,
  type WorkspaceFormFailure,
} from "./workspace-form";

type WorkspaceSender = (
  request: CreateWorkspaceRequest,
  signal: AbortSignal,
) => Promise<WorkspaceResponse>;

export type WorkspaceSubmissionResult =
  | {
      kind: "success";
      workspace: WorkspaceResponse;
    }
  | {
      kind: "failure";
      failure: WorkspaceFormFailure;
      retryAt: number;
    }
  | {
      kind: "cancelled";
    };

export class WorkspaceSubmission {
  private readonly gate = new AuthSubmissionGate();

  start(
    request: CreateWorkspaceRequest,
    send: WorkspaceSender = createWorkspace,
  ): Promise<WorkspaceSubmissionResult> | null {
    const controller = this.gate.start();

    if (!controller) return null;

    return this.execute(controller, request, send);
  }

  private async execute(
    controller: AbortController,
    request: CreateWorkspaceRequest,
    send: WorkspaceSender,
  ): Promise<WorkspaceSubmissionResult> {
    const timeoutController = new AbortController();

    const timeout = setTimeout(() => {
      timeoutController.abort();
    }, 20_000);

    const signal = AbortSignal.any([
      controller.signal,
      timeoutController.signal,
    ]);

    try {
      const workspace = await send(request, signal);

      if (!this.gate.finish(controller, true)) {
        return { kind: "cancelled" };
      }

      return {
        kind: "success",
        workspace,
      };
    } catch (error) {
      const failure = describeWorkspaceFailure(error);

      const retryAfter =
        error instanceof ApiError && error.status === 429
          ? (failure.retryAfterSeconds ?? 30)
          : 0;

      const retryAt = retryAfter > 0 ? cooldownDeadline(retryAfter) : 0;

      // Unknown outcomes must not permit immediate resubmission.
      const locked = failure.outcome === "unknown";

      if (!this.gate.finish(controller, locked, retryAt)) {
        return { kind: "cancelled" };
      }

      return {
        kind: "failure",
        failure,
        retryAt,
      };
    } finally {
      clearTimeout(timeout);
    }
  }

  cancel(): void {
    this.gate.cancel();
  }
}
