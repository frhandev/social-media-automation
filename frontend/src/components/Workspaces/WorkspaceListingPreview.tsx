"use client";

import { useState } from "react";

import {
  PREVIEW_WORKSPACES,
  paginateWorkspacePreview,
} from "@/lib/workspace-listing-preview";

import WorkspaceListingView from "./WorkspaceListingView";

export default function WorkspaceListingPreview() {
  const [pagination, setPagination] = useState({
    page: 1,
    pageSize: 6,
  });

  const response = paginateWorkspacePreview(PREVIEW_WORKSPACES, pagination);

  function handlePageChange(page: number) {
    if (page < 1 || page > response.totalPages) {
      return;
    }

    setPagination((previous) => ({
      ...previous,
      page,
    }));
  }

  function handlePageSizeChange(pageSize: number) {
    setPagination({
      page: 1,
      pageSize,
    });
  }

  return (
    <WorkspaceListingView
      response={response}
      onPageChange={handlePageChange}
      onPageSizeChange={handlePageSizeChange}
      preview
    />
  );
}
