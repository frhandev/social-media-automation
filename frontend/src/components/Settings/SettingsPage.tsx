"use client";

import { useState } from "react";
import { Info } from "lucide-react";

import { PageHeader } from "@/components/layout/PageHeader";
import { Page } from "@/components/shared";

import SettingsNavigation, { type SettingsSection } from "./SettingsNavigation";

import ProfileSettings from "./ProfileSettings";
import WorkspaceSettings from "./WorkspaceSettings";
import MembersSettings from "./MembersSettings";
import PreferencesSettings from "./PreferencesSettings";

const SECTION_LABELS: Record<SettingsSection, string> = {
  profile: "Profile",
  workspace: "Workspace",
  members: "Members",
  preferences: "Preferences",
};

export default function SettingsPage() {
  const [activeSection, setActiveSection] =
    useState<SettingsSection>("profile");

  return (
    <Page className="space-y-8">
      <PageHeader
        eyebrow="Workspace management"
        title="Settings"
        description="Manage your profile, workspace, team members, and preferences."
      />

      <div className="flex items-start gap-3 rounded-lg border border-border bg-secondary/40 p-4">
        <Info
          size={18}
          className="mt-0.5 shrink-0 text-brand-2"
          aria-hidden="true"
        />

        <div>
          <p className="text-sm font-semibold">Settings availability</p>

          <p className="mt-1 text-xs leading-6 text-muted-foreground">
            Workspace settings are connected to the backend. Only workspace
            owners can save changes. Profile information is read-only. Members
            and preferences remain previews.
          </p>
        </div>
      </div>

      <div className="settings-layout min-w-0">
        <SettingsNavigation value={activeSection} onChange={setActiveSection} />

        <div
          id="settings-content"
          role="region"
          aria-label={`${SECTION_LABELS[activeSection]} settings`}
          className="min-w-0"
        >
          {activeSection === "profile" && <ProfileSettings />}

          {activeSection === "workspace" && <WorkspaceSettings />}

          {activeSection === "members" && <MembersSettings />}

          {activeSection === "preferences" && <PreferencesSettings />}
        </div>
      </div>

      <div className="border-t border-border pt-5 text-xs text-subtle">
        SocialFlow AI · Workspace settings
      </div>
    </Page>
  );
}
