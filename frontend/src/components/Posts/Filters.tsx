"use client";

import { Search } from "lucide-react";
import useFilters from "./useFilters";
import { Select } from "../shared";
import { PLATFORMS } from "../layout/PlatformBadge";
import { Button } from "../ui/button";

const statuses = [
  "draft",
  "ready",
  "scheduled",
  "queued",
  "publishing",
  "processing",
  "published",
  "failed",
  "cancelled",
  "partial",
];

function Filters({
  f,
  publishing = false,
  postManagement = false,
}: {
  f: ReturnType<typeof useFilters>;
  publishing?: boolean;
  postManagement?: boolean;
}) {
  const availableStatuses = postManagement
    ? ["draft", "ready"]
    : statuses.filter(
        (status) => !publishing || !["draft", "partial"].includes(status),
      );

  return (
    <div className="flex flex-wrap items-center gap-3">
      <div className="search-field mr-auto">
        <Search size={16} />

        <input
          aria-label="Search posts"
          placeholder="Search your posts…"
          value={f.search}
          maxLength={postManagement ? 255 : undefined}
          onChange={(e) => f.setSearch(e.target.value)}
        />
      </div>

      <Select
        label="Filter by status"
        value={f.status}
        onChange={f.setStatus}
        options={[
          {
            value: "all",
            label: "All statuses",
          },
          ...availableStatuses.map((status) => ({
            value: status,
            label:
              status === "partial"
                ? "Mixed results"
                : status.charAt(0).toUpperCase() + status.slice(1),
          })),
        ]}
      />

      <Select
        label="Filter by platform"
        value={f.platform}
        onChange={f.setPlatform}
        options={[
          {
            value: "all",
            label: "All platforms",
          },
          ...(["youtube", "tiktok", "instagram"] as const).map((platform) => ({
            value: platform,
            label: PLATFORMS[platform].label,
          })),
        ]}
      />

      {!postManagement && (
        <input
          type="date"
          className="form-control max-w-40"
          aria-label={
            publishing ? "Filter by scheduled date" : "Filter by created date"
          }
          value={f.date}
          onChange={(e) => f.setDate(e.target.value)}
        />
      )}

      {(f.search ||
        f.status !== "all" ||
        f.platform !== "all" ||
        (!postManagement && f.date)) && (
        <Button
          size="sm"
          variant="ghost"
          onClick={() => {
            f.setSearch("");
            f.setStatus("all");
            f.setPlatform("all");
            f.setDate("");
          }}
        >
          Clear
        </Button>
      )}
    </div>
  );
}

export default Filters;
