import assert from "node:assert/strict";
import test from "node:test";

import listing from "../build/workspace-listing-ui-tests/workspace-listing.js";

const {
  WORKSPACE_PAGE_SIZES,
  WORKSPACE_ROLE_PRESENTATION,
  formatWorkspaceCreatedAt,
  getWorkspacePaginationState,
  getPreviousWorkspacePage,
  getWorkspaceEmptyState,
} = listing;

const workspace = {
  id: "550e8400-e29b-41d4-a716-446655440000",
  name: "Test Workspace",
  timeZone: "Europe/Istanbul",
  currentUserRole: "owner",
  version: 1,
  createdAtUtc: "2026-12-16T09:00:00Z",
};

function response(overrides = {}) {
  return {
    items: [workspace],
    page: 1,
    pageSize: 20,
    totalItems: 21,
    totalPages: 2,
    ...overrides,
  };
}

test("all workspace roles retain the existing badge variants", () => {
  assert.deepEqual(WORKSPACE_ROLE_PRESENTATION, {
    owner: { label: "Owner", variant: "ink" },
    admin: { label: "Admin", variant: "info" },
    member: { label: "Member", variant: "outline" },
  });
});

test("creation dates are formatted in UTC", () => {
  assert.equal(formatWorkspaceCreatedAt("2026-12-16T00:15:00Z"), "16 Dec 2026");

  assert.equal(
    formatWorkspaceCreatedAt("2026-12-15T23:45:00.1234567Z"),
    "15 Dec 2026",
  );
});

test("page size options retain the backend default and valid limits", () => {
  assert.deepEqual(WORKSPACE_PAGE_SIZES, [6, 12, 20, 50, 100]);

  assert.equal(new Set(WORKSPACE_PAGE_SIZES).size, WORKSPACE_PAGE_SIZES.length);
});

test("first page disables previous but enables next", () => {
  assert.deepEqual(getWorkspacePaginationState(response()), {
    canGoPrevious: false,
    canGoNext: true,
    pageLabel: "Page 1 of 2",
    summary: "1 shown · 21 total",
  });
});

test("last page enables previous but disables next", () => {
  assert.deepEqual(getWorkspacePaginationState(response({ page: 2 })), {
    canGoPrevious: true,
    canGoNext: false,
    pageLabel: "Page 2 of 2",
    summary: "1 shown · 21 total",
  });
});

test("empty first page disables both navigation controls", () => {
  assert.deepEqual(
    getWorkspacePaginationState(
      response({
        items: [],
        totalItems: 0,
        totalPages: 0,
      }),
    ),
    {
      canGoPrevious: false,
      canGoNext: false,
      pageLabel: "No pages",
      summary: "0 shown · 0 total",
    },
  );
});

test("out-of-range page reports its actual metadata", () => {
  assert.deepEqual(
    getWorkspacePaginationState(
      response({
        page: 5,
        items: [],
      }),
    ),
    {
      canGoPrevious: true,
      canGoNext: false,
      pageLabel: "Page 5 is out of range · 2 available",
      summary: "0 shown · 21 total",
    },
  );
});

test("previous page recovers safely when the server count shrinks", () => {
  assert.equal(getPreviousWorkspacePage(response({ page: 2 })), 1);

  assert.equal(
    getPreviousWorkspacePage(
      response({
        page: 5,
        items: [],
      }),
    ),
    2,
  );

  assert.equal(
    getPreviousWorkspacePage(
      response({
        page: 5,
        items: [],
        totalItems: 0,
        totalPages: 0,
      }),
    ),
    1,
  );

  assert.equal(getPreviousWorkspacePage(response()), 1);
});

test("summary uses returned item count and server totals independently", () => {
  assert.equal(
    getWorkspacePaginationState(response({ items: [] })).summary,
    "0 shown · 21 total",
  );
});

test("nonempty results are never classified as an empty state", () => {
  assert.equal(getWorkspaceEmptyState(response()), null);
});

test("empty first page with zero memberships offers creation", () => {
  assert.deepEqual(getWorkspaceEmptyState(response({
    items: [], totalItems: 0, totalPages: 0,
  })), { kind: "no-memberships" });
});

test("page beyond the available pages recovers to the last page", () => {
  assert.deepEqual(getWorkspaceEmptyState(response({
    items: [], page: 5,
  })), { kind: "out-of-range", targetPage: 2 });
});

test("later empty page with no remaining memberships recovers to page one", () => {
  assert.deepEqual(getWorkspaceEmptyState(response({
    items: [], page: 5, totalItems: 0, totalPages: 0,
  })), { kind: "out-of-range", targetPage: 1 });
});

test("empty first page with positive totals offers explicit refresh", () => {
  assert.deepEqual(getWorkspaceEmptyState(response({
    items: [],
  })), { kind: "empty-page", targetPage: 1 });
});

test("empty last page with positive totals offers explicit refresh", () => {
  assert.deepEqual(getWorkspaceEmptyState(response({
    items: [], page: 2,
  })), { kind: "empty-page", targetPage: 2 });
});

test("recovery remains based on server metadata for a different page size", () => {
  assert.deepEqual(getWorkspaceEmptyState(response({
    items: [], page: 4, pageSize: 12, totalItems: 13, totalPages: 2,
  })), { kind: "out-of-range", targetPage: 2 });
});
