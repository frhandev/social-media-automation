import type { Metadata } from "next";

import AuthLayout from "@/components/Auth/AuthLayout";

import ProtectedSessionGate from "@/components/Auth/ProtectedSessionGate";

import WorkspaceCreationForm from "@/components/Workspaces/WorkspaceCreationForm";

import { requireSession } from "@/lib/server/require-session";

export const dynamic = "force-dynamic";

export const metadata: Metadata = {
  title: "Create Workspace | SocialFlow AI",
  description: "Create your SocialFlow AI workspace.",
};

export default async function NewWorkspacePage() {
  const serverUserId = await requireSession();

  return (
    <ProtectedSessionGate serverUserId={serverUserId}>
      <AuthLayout>
        <WorkspaceCreationForm key={serverUserId} serverUserId={serverUserId} />
      </AuthLayout>
    </ProtectedSessionGate>
  );
}
