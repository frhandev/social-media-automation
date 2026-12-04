import "server-only";

import { cache } from "react";
import { cookies } from "next/headers";
import { redirect } from "next/navigation";
import { checkServerSession } from "./session-check";
import { sessionRedirect } from "../route-guard";

// React cache is scoped to a server rendering request, not shared across users.
const verifySession = cache(async () => {
  const jar = await cookies();
  return checkServerSession(
    jar.getAll(),
    process.env.BACKEND_ORIGIN ?? "http://127.0.0.1:5233",
  );
});

export async function requireSession(): Promise<string> {
  const result = await verifySession();
  if (result.status === "authenticated") return result.userId;
  redirect(sessionRedirect(result.status));
}
