import type { Metadata } from "next";
import Image from "next/image";

import logo from "../../../public/branding/socialflow-full-logo.png";

import ProtectedSessionGate from "@/components/Auth/ProtectedSessionGate";

import WorkspaceListing from "@/components/Workspaces/WorkspaceListing";

import { requireSession } from "@/lib/server/require-session";

export const dynamic = "force-dynamic";

export const metadata: Metadata = {
  title: "Workspaces | SocialFlow AI",
  description: "Browse your SocialFlow AI workspaces.",
};

export default async function WorkspacesPage() {
  const serverUserId = await requireSession();

  return (
    <ProtectedSessionGate serverUserId={serverUserId}>
      <div className="min-h-dvh bg-background">
        <header className="border-b border-border bg-card">
          <div className="mx-auto flex min-h-16 w-full max-w-6xl flex-wrap items-center justify-between gap-3 px-4 py-4 sm:px-6">
            <Image
              src={logo}
              alt="SocialFlow AI"
              className="h-8 w-auto max-w-full"
              priority
            />

            <span className="text-xs font-medium text-muted-foreground">
              Workspace management
            </span>
          </div>
        </header>

        <main className="px-4 py-8 sm:px-6 sm:py-10">
          <WorkspaceListing key={serverUserId} serverUserId={serverUserId} />
        </main>
      </div>
    </ProtectedSessionGate>
  );
}
