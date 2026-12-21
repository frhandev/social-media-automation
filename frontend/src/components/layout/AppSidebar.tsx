"use client";

import Image from "next/image";
import Link from "next/link";
import { usePathname } from "next/navigation";

import {
  BarChart3,
  Building2,
  CalendarDays,
  Images,
  LayoutDashboard,
  Send,
  Settings,
  Share2,
  SquarePen,
} from "lucide-react";

import logo from "../../../public/branding/socialflow-full-logo.png";

import { cn } from "@/lib/utils";

import WorkspaceSwitcher from "@/components/Workspaces/WorkspaceSwitcher";

import SessionAccount from "./SessionAccount";

const nav = [
  {
    label: "Dashboard",
    to: "/dashboard",
    icon: LayoutDashboard,
  },
  {
    label: "Workspaces",
    to: "/workspaces",
    icon: Building2,
  },
  {
    label: "Media",
    to: "/media",
    icon: Images,
  },
  {
    label: "Posts",
    to: "/posts",
    icon: SquarePen,
  },
  {
    label: "Calendar",
    to: "/calendar",
    icon: CalendarDays,
  },
  {
    label: "Social Accounts",
    to: "/social-accounts",
    icon: Share2,
  },
  {
    label: "Publishing",
    to: "/publishing",
    icon: Send,
  },
  {
    label: "Analytics",
    to: "/analytics",
    icon: BarChart3,
  },
] as const;

function isActiveRoute(pathname: string, href: string) {
  return pathname === href || pathname.startsWith(`${href}/`);
}

type SidebarNavProps = {
  onNavigate?: () => void;
};

export function SidebarNav({ onNavigate }: SidebarNavProps) {
  const pathname = usePathname();

  return (
    <div className="flex h-full flex-col bg-sidebar">
      <Link
        href="/dashboard"
        onClick={onNavigate}
        className="flex h-16 shrink-0 items-center border-b border-sidebar-border px-5"
      >
        <Image src={logo} alt="SocialFlow AI" priority />
      </Link>

      <div className="min-h-0 shrink-0 overflow-y-auto border-b border-sidebar-border px-4 py-4">
        <p className="eyebrow mb-2">Workspace</p>

        <WorkspaceSwitcher onNavigate={onNavigate} />
      </div>

      <nav
        aria-label="Application navigation"
        className="min-h-0 flex-1 overflow-y-auto px-3 py-4"
      >
        <ul className="space-y-1">
          {nav.map((link) => {
            const active = isActiveRoute(pathname, link.to);

            const Icon = link.icon;

            return (
              <li key={link.to}>
                <Link
                  href={link.to}
                  prefetch={link.to === "/workspaces" ? false : undefined}
                  onClick={onNavigate}
                  aria-current={active ? "page" : undefined}
                  className={cn(
                    "flex items-center gap-3 rounded-md border-2 px-3 py-2 text-sm font-medium transition-colors focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-ring",
                    active
                      ? "border-ink bg-brand text-ink shadow-brutal-xs"
                      : "border-transparent text-muted-foreground hover:bg-secondary hover:text-foreground",
                  )}
                >
                  <Icon className="size-4 shrink-0" aria-hidden="true" />

                  {link.label}
                </Link>
              </li>
            );
          })}
        </ul>
      </nav>

      <div className="shrink-0 border-t border-sidebar-border p-3">
        <Link
          href="/settings"
          onClick={onNavigate}
          aria-current={
            isActiveRoute(pathname, "/settings") ? "page" : undefined
          }
          className={cn(
            "flex items-center gap-3 rounded-md border-2 px-3 py-2 text-sm font-medium focus-visible:ring-2 focus-visible:ring-ring",
            isActiveRoute(pathname, "/settings")
              ? "border-ink bg-brand text-ink shadow-brutal-xs"
              : "border-transparent text-muted-foreground hover:bg-secondary hover:text-foreground",
          )}
        >
          <Settings className="size-4" aria-hidden="true" />
          Settings
        </Link>

        <SessionAccount onNavigate={onNavigate} />
      </div>
    </div>
  );
}

export function AppSidebar() {
  return (
    <aside className="hidden w-62.5 shrink-0 border-r border-sidebar-border lg:block">
      <div className="fixed inset-y-0 left-0 w-62.5 border-r border-sidebar-border">
        <SidebarNav />
      </div>
    </aside>
  );
}
