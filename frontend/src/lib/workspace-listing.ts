import type {
  WorkspaceListResponse,
  WorkspaceRole,
} from "./api/workspace-types";

export const WORKSPACE_PAGE_SIZES = [6, 12, 20, 50, 100] as const;

export const WORKSPACE_ROLE_PRESENTATION = {
  owner: {
    label: "Owner",
    variant: "ink",
  },
  admin: {
    label: "Admin",
    variant: "info",
  },
  member: {
    label: "Member",
    variant: "outline",
  },
} as const satisfies Record<
  WorkspaceRole,
  {
    label: string;
    variant: "ink" | "info" | "outline";
  }
>;

const createdAtFormatter = new Intl.DateTimeFormat("en-GB", {
  day: "numeric",
  month: "short",
  year: "numeric",
  timeZone: "UTC",
});

export function formatWorkspaceCreatedAt(value: string): string {
  return createdAtFormatter.format(new Date(value));
}

export function getWorkspacePaginationState(response: WorkspaceListResponse) {
  const { items, page, totalItems, totalPages } = response;

  return {
    canGoPrevious: page > 1,

    canGoNext: page < totalPages,

    pageLabel:
      totalPages === 0
        ? "No pages"
        : page > totalPages
          ? `Page ${page} is out of range · ${totalPages} available`
          : `Page ${page} of ${totalPages}`,

    summary: `${items.length} shown · ${totalItems} total`,
  };
}

export function getPreviousWorkspacePage(
  response: WorkspaceListResponse,
): number {
  return Math.max(1, Math.min(response.page - 1, response.totalPages));
}

export type WorkspaceEmptyState =
  | { kind: "no-memberships" }
  | { kind: "out-of-range"; targetPage: number }
  | { kind: "empty-page"; targetPage: number };

export function getWorkspaceEmptyState(
  response: WorkspaceListResponse,
): WorkspaceEmptyState | null {
  if (response.items.length > 0) return null;

  if (response.page > Math.max(1, response.totalPages)) {
    return {
      kind: "out-of-range",
      targetPage: Math.max(1, response.totalPages),
    };
  }

  if (response.totalItems === 0) {
    return { kind: "no-memberships" };
  }

  return { kind: "empty-page", targetPage: response.page };
}
