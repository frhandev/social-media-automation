import { requireSession } from "@/lib/server/require-session";
import { requireWorkspace } from "@/lib/server/require-workspace";

import ProtectedSessionGate from "@/components/Auth/ProtectedSessionGate";

import { AppSidebar } from "@/components/layout/AppSidebar";
import { Topbar } from "@/components/layout/Topbar";

export const dynamic = "force-dynamic";

async function DashboardLayout({ children }: { children: React.ReactNode }) {
  // 1. Verify authentication.
  const serverUserId = await requireSession();

  // 2. Verify active workspace membership.
  await requireWorkspace();

  // 3. Render the existing application layout.
  return (
    <ProtectedSessionGate serverUserId={serverUserId}>
      <div className="flex min-h-screen w-full bg-background">
        <AppSidebar />

        <div className="flex min-w-0 flex-1 flex-col">
          <Topbar />

          <main className="flex-1 px-4 py-6 sm:px-6 sm:py-8">{children}</main>
        </div>
      </div>
    </ProtectedSessionGate>
  );
}

export default DashboardLayout;
