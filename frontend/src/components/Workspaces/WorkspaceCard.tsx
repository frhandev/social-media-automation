import { Building2, CalendarDays, Globe2 } from "lucide-react";

import { Badge } from "@/components/ui/badge";

import { Card, CardContent, CardHeader, CardTitle } from "@/components/ui/card";

import type { WorkspaceResponse } from "@/lib/api/workspaces";

import {
  formatWorkspaceCreatedAt,
  WORKSPACE_ROLE_PRESENTATION,
} from "@/lib/workspace-listing";

type Props = {
  workspace: WorkspaceResponse;
};

export default function WorkspaceCard({ workspace }: Props) {
  const role = WORKSPACE_ROLE_PRESENTATION[workspace.currentUserRole];

  return (
    <Card className="h-full min-w-0">
      <CardHeader className="gap-4">
        <div className="flex flex-wrap items-start justify-between gap-3">
          <div className="flex size-12 shrink-0 items-center justify-center rounded-md border border-border bg-secondary">
            <Building2 className="size-6 text-foreground" aria-hidden="true" />
          </div>

          <Badge variant={role.variant}>{role.label}</Badge>
        </div>

        <CardTitle className="wrap-anywhere text-lg leading-snug">
          {workspace.name}
        </CardTitle>
      </CardHeader>

      <CardContent>
        <dl className="space-y-4 border-t border-border pt-4">
          <div className="flex min-w-0 items-start gap-3">
            <Globe2
              className="mt-0.5 size-4 shrink-0 text-muted-foreground"
              aria-hidden="true"
            />

            <div className="min-w-0">
              <dt className="text-xs text-muted-foreground">Time zone</dt>

              <dd className="mt-1 wrap-anywhere text-sm font-medium">
                {workspace.timeZone}
              </dd>
            </div>
          </div>

          <div className="flex min-w-0 items-start gap-3">
            <CalendarDays
              className="mt-0.5 size-4 shrink-0 text-muted-foreground"
              aria-hidden="true"
            />

            <div className="min-w-0">
              <dt className="text-xs text-muted-foreground">Created (UTC)</dt>

              <dd className="mt-1 text-sm font-medium">
                <time dateTime={workspace.createdAtUtc}>
                  {formatWorkspaceCreatedAt(workspace.createdAtUtc)}
                </time>
              </dd>
            </div>
          </div>
        </dl>
      </CardContent>
    </Card>
  );
}
