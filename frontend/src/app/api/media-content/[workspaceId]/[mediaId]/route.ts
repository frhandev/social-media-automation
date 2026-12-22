import type { NextRequest } from "next/server";

import { proxyMediaContent } from "@/lib/server/media-content";

export const dynamic = "force-dynamic";

export const runtime = "nodejs";

export async function GET(
  request: NextRequest,
  context: {
    params: Promise<{
      workspaceId: string;
      mediaId: string;
    }>;
  },
) {
  const { workspaceId, mediaId } = await context.params;

  return proxyMediaContent({
    workspaceId,
    mediaId,
    cookies: request.cookies.getAll(),
    origin: process.env.BACKEND_ORIGIN ?? "http://127.0.0.1:5233",
    range: request.headers.get("Range"),
    signal: request.signal,
  });
}
