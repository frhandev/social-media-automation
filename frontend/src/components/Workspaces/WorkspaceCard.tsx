import {
  ArrowRight,
  Building2,
  CalendarDays,
  CheckCircle2,
  Globe2,
  Loader2,
} from "lucide-react";

import { Badge } from "@/components/ui/badge";
import { Button } from "@/components/ui/button";

import { Card, CardContent, CardHeader, CardTitle } from "@/components/ui/card";

import type { WorkspaceResponse } from "@/lib/api/workspaces";

import {
  formatWorkspaceCreatedAt,
  WORKSPACE_ROLE_PRESENTATION,
} from "@/lib/workspace-listing";

type Props = {
  workspace: WorkspaceResponse;
  active: boolean;
  pending: boolean;
  disabled: boolean;
  onSelect: (workspaceId: string) => void;
};

export default function WorkspaceCard({
  workspace,
  active,
  pending,
  disabled,
  onSelect,
}: Props) {
  const role = WORKSPACE_ROLE_PRESENTATION[workspace.currentUserRole];

  return (
    <Card className={`h-full min-w-0 ${active ? "border-brand" : ""}`}>
      <CardHeader className="gap-4">
        <div className="flex flex-wrap items-start justify-between gap-3">
          <div className="flex size-12 shrink-0 items-center justify-center rounded-md border border-border bg-secondary">
            <Building2 className="size-6 text-foreground" aria-hidden="true" />
          </div>

          <div className="flex flex-wrap gap-2">
            {active && (
              <Badge variant="outline">
                <CheckCircle2 className="size-3" aria-hidden="true" />
                Active
              </Badge>
            )}

            <Badge variant={role.variant}>{role.label}</Badge>
          </div>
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

        <div className="mt-6 border-t border-border pt-4">
          <Button
            type="button"
            variant={active ? "outline" : "brutal"}
            className="w-full"
            disabled={disabled || pending}
            aria-busy={pending}
            aria-label={`${active ? "Open" : "Select"} ${workspace.name}`}
            onClick={() => onSelect(workspace.id)}
          >
            {pending ? (
              <Loader2
                className="size-4 animate-spin motion-reduce:animate-none"
                aria-hidden="true"
              />
            ) : (
              <ArrowRight className="size-4" aria-hidden="true" />
            )}

            {pending
              ? "Selecting workspace..."
              : active
                ? "Open workspace"
                : "Select workspace"}
          </Button>
        </div>
      </CardContent>
    </Card>
  );
}
