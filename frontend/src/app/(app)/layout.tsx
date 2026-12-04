import { requireSession } from "@/lib/server/require-session";
import ProtectedSessionGate from "@/components/Auth/ProtectedSessionGate";
import { AppSidebar } from "@/components/layout/AppSidebar";
import { Topbar } from "@/components/layout/Topbar";

export const dynamic = "force-dynamic";

async function DashboardLayout({ children }: { children: React.ReactNode }) {
  const serverUserId = await requireSession();
  return (
    <ProtectedSessionGate serverUserId={serverUserId}>
      <div className="flex min-h-screen w-full bg-background">
        <AppSidebar />
        <div className="flex min-w-0 flex-1 flex-col">
          <Topbar />
          <main className="flex-1 px-4 py-6 sm:px-6 sm:py-8">
            {children}
          </main>
        </div>
      </div>
    </ProtectedSessionGate>
  );
}

export default DashboardLayout;
