import "server-only";

import { cookies } from "next/headers";
import { redirect } from "next/navigation";

import {
  checkServerWorkspaceStatus,
  workspaceRedirect,
} from "./workspace-status";

export async function requireWorkspace(): Promise<void> {
  const jar = await cookies();

  const status = await checkServerWorkspaceStatus(
    jar.getAll(),
    process.env.BACKEND_ORIGIN ?? "http://127.0.0.1:5233",
  );

  const destination = workspaceRedirect(status);

  if (destination !== null) {
    redirect(destination);
  }
}
