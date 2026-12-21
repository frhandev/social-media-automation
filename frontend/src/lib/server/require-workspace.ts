import "server-only";

import { cookies } from "next/headers";
import { redirect } from "next/navigation";

import {
  checkServerWorkspaceStatus,
  workspaceRedirect,
} from "./workspace-status";

import { checkServerWorkspaceContext } from "./workspace-context-status";

export async function requireWorkspace(): Promise<void> {
  const jar = await cookies();

  const sessionCookies = jar.getAll();

  const backendOrigin = process.env.BACKEND_ORIGIN ?? "http://127.0.0.1:5233";

  // 1. Verify the active workspace context.
  const contextStatus = await checkServerWorkspaceContext(
    sessionCookies,
    backendOrigin,
  );

  // 2. A valid active workspace allows access.
  if (contextStatus === "ready") {
    return;
  }

  // 3. Reject invalid authentication.
  if (contextStatus === "anonymous") {
    redirect("/login");
  }

  // 4. Fail closed when verification is unavailable.
  if (contextStatus === "unavailable") {
    redirect("/session-unavailable");
  }

  // 5. No active workspace: check existing memberships.
  const membershipStatus = await checkServerWorkspaceStatus(
    sessionCookies,
    backendOrigin,
  );

  // 6. Existing memberships require explicit selection.
  if (membershipStatus === "ready") {
    redirect("/workspaces");
  }

  // 7. Preserve existing onboarding and error handling.
  const destination = workspaceRedirect(membershipStatus);

  redirect(destination ?? "/session-unavailable");
}
