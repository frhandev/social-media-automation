import assert from "node:assert/strict";
import test from "node:test";

import listing from "../build/workspace-listing-ui-tests/workspace-listing.js";

import preview from "../build/workspace-listing-ui-tests/workspace-listing-preview.js";

const {
  WORKSPACE_PAGE_SIZES,
  WORKSPACE_ROLE_PRESENTATION,
  formatWorkspaceCreatedAt,
  getWorkspacePaginationState,
} = listing;

const { PREVIEW_WORKSPACES, paginateWorkspacePreview } = preview;

const getPage = (page = 1, pageSize = 6) =>
  paginateWorkspacePreview(PREVIEW_WORKSPACES, {
    page,
    pageSize,
  });

// 01 — Preview fixture integrity.

test("preview fixture contains eight unique workspaces in descending date order", () => {
  assert.equal(PREVIEW_WORKSPACES.length, 8);

  assert.equal(new Set(PREVIEW_WORKSPACES.map((w) => w.id)).size, 8);

  const dates = PREVIEW_WORKSPACES.map((w) => w.createdAtUtc);

  assert.deepEqual(dates, [...dates].sort().reverse());

  assert.deepEqual(
    new Set(PREVIEW_WORKSPACES.map((w) => w.currentUserRole)),
    new Set(["owner", "admin", "member"]),
  );
});

// 02 — Preserve backend defaults.

test("preview helper preserves API defaults", () => {
  const response = paginateWorkspacePreview(PREVIEW_WORKSPACES);

  assert.equal(response.page, 1);
  assert.equal(response.pageSize, 20);
  assert.equal(response.totalPages, 1);
  assert.deepEqual(response.items, PREVIEW_WORKSPACES);
});

// 03 — First page.

test("first preview page contains six workspaces", () => {
  const response = getPage();

  assert.deepEqual(response, {
    items: PREVIEW_WORKSPACES.slice(0, 6),
    page: 1,
    pageSize: 6,
    totalItems: 8,
    totalPages: 2,
  });
});

// 04 — Final page.

test("final preview page contains remaining workspaces without duplicates", () => {
  const first = getPage(1);
  const last = getPage(2);

  assert.equal(last.page, 2);
  assert.equal(last.totalPages, 2);

  assert.deepEqual(last.items, PREVIEW_WORKSPACES.slice(6));

  assert.deepEqual([...first.items, ...last.items], PREVIEW_WORKSPACES);
});

// 05 — Page sizes.

test("page-size changes produce correct totals", () => {
  for (const pageSize of WORKSPACE_PAGE_SIZES) {
    const response = getPage(1, pageSize);

    assert.equal(response.pageSize, pageSize);

    assert.equal(response.totalPages, Math.ceil(8 / pageSize));

    assert.equal(response.items.length, Math.min(8, pageSize));
  }
});

// 06 — Empty fixture.

test("empty preview has zero total pages", () => {
  assert.deepEqual(
    paginateWorkspacePreview([], {
      page: 1,
      pageSize: 6,
    }),
    {
      items: [],
      page: 1,
      pageSize: 6,
      totalItems: 0,
      totalPages: 0,
    },
  );
});

// 07 — Out-of-range page.

test("out-of-range preview page is preserved and empty", () => {
  const response = getPage(3);

  assert.equal(response.page, 3);
  assert.equal(response.totalItems, 8);
  assert.equal(response.totalPages, 2);
  assert.deepEqual(response.items, []);
});

// 08 — Invalid pagination.

test("invalid pagination is rejected", () => {
  for (const request of [
    { page: 0 },
    { pageSize: 101 },
    { page: 2.5 },
    { page: 2_147_483_647, pageSize: 100 },
  ]) {
    assert.throws(
      () => paginateWorkspacePreview(PREVIEW_WORKSPACES, request),
      RangeError,
    );
  }
});

// 09 — Preserve original order and fixture.

test("pagination does not mutate or reorder the fixture", () => {
  const source = [...PREVIEW_WORKSPACES];
  const snapshot = structuredClone(source);

  const result = paginateWorkspacePreview(source, {
    page: 1,
    pageSize: 6,
  });

  result.items.reverse();

  assert.deepEqual(source, snapshot);
});

// 10 — Workspace role presentation.

test("all workspace roles have distinct display labels and existing badge variants", () => {
  assert.deepEqual(WORKSPACE_ROLE_PRESENTATION, {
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
  });
});

// 11 — UTC date formatting.

test("creation date is formatted in UTC", () => {
  assert.equal(formatWorkspaceCreatedAt("2026-12-16T00:15:00Z"), "16 Dec 2026");

  assert.equal(
    formatWorkspaceCreatedAt("2026-12-15T23:45:00.1234567Z"),
    "15 Dec 2026",
  );
});

// 12 — First-page controls.

test("first page disables previous but enables next", () => {
  assert.deepEqual(getWorkspacePaginationState(getPage(1)), {
    canGoPrevious: false,
    canGoNext: true,
    pageLabel: "Page 1 of 2",
    summary: "6 shown · 8 total",
  });
});

// 13 — Last-page controls.

test("last page enables previous but disables next", () => {
  assert.deepEqual(getWorkspacePaginationState(getPage(2)), {
    canGoPrevious: true,
    canGoNext: false,
    pageLabel: "Page 2 of 2",
    summary: "2 shown · 8 total",
  });
});

// 14 — Empty-page controls.

test("empty first page disables both navigation controls", () => {
  const response = paginateWorkspacePreview([], {
    page: 1,
    pageSize: 6,
  });

  assert.deepEqual(getWorkspacePaginationState(response), {
    canGoPrevious: false,
    canGoNext: false,
    pageLabel: "No pages",
    summary: "0 shown · 0 total",
  });
});

// 15 — Out-of-range navigation.

test("out-of-range page allows backward recovery", () => {
  const state = getWorkspacePaginationState(getPage(3));

  assert.equal(state.canGoPrevious, true);
  assert.equal(state.canGoNext, false);
});

// 16 — Concurrent count and item differences.

test("summary uses actual item count and backend metadata independently", () => {
  const response = {
    ...getPage(1),
    items: [],
    totalItems: 8,
  };

  assert.equal(
    getWorkspacePaginationState(response).summary,
    "0 shown · 8 total",
  );
});
