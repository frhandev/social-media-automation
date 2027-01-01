"use client";

import type { Platform } from "@/types/platform/Platform";

export type DraftPlatformContent = {
  title: string;
  body: string;
  tags: string;
  callToAction: string;
};

export const EMPTY_PLATFORM_CONTENT: DraftPlatformContent = {
  title: "",
  body: "",
  tags: "",
  callToAction: "",
};

export const PLATFORM_LABELS: Record<Platform, string> = {
  youtube: "YouTube",
  instagram: "Instagram",
  tiktok: "TikTok",
};

const FIELD_CLASS =
  "w-full rounded-md border border-input bg-background px-3 py-2 text-sm outline-none focus-visible:ring-2 focus-visible:ring-ring disabled:opacity-60";

type Props = {
  platform: Platform;
  content: DraftPlatformContent;
  disabled: boolean;
  onChange: (fields: Partial<DraftPlatformContent>) => void;
};

export default function DraftPlatformFields({
  platform,
  content,
  disabled,
  onChange,
}: Props) {
  return (
    <fieldset
      disabled={disabled}
      className="space-y-4 rounded-lg border border-border p-4"
    >
      <legend className="px-2 font-semibold">
        {PLATFORM_LABELS[platform]} content
      </legend>

      <div className="space-y-2">
        <label htmlFor={`${platform}-title`} className="text-sm font-medium">
          Title
        </label>

        <input
          id={`${platform}-title`}
          className={FIELD_CLASS}
          value={content.title}
          maxLength={200}
          onChange={(event) => onChange({ title: event.target.value })}
          placeholder="Optional platform title"
        />
      </div>

      <div className="space-y-2">
        <label htmlFor={`${platform}-body`} className="text-sm font-medium">
          Body
        </label>

        <textarea
          id={`${platform}-body`}
          className={FIELD_CLASS}
          rows={5}
          value={content.body}
          maxLength={5000}
          onChange={(event) => onChange({ body: event.target.value })}
          placeholder="Write your content..."
        />

        <p className="text-xs text-muted-foreground">
          {content.body.length}/5000
        </p>
      </div>

      <div className="space-y-2">
        <label htmlFor={`${platform}-tags`} className="text-sm font-medium">
          Tags
        </label>

        <input
          id={`${platform}-tags`}
          className={FIELD_CLASS}
          value={content.tags}
          maxLength={4000}
          onChange={(event) => onChange({ tags: event.target.value })}
          placeholder="Product, Launch, SocialFlow"
        />

        <p className="text-xs text-muted-foreground">
          Separate tags with commas. Maximum 30 tags, 100 characters each.
        </p>
      </div>

      <div className="space-y-2">
        <label htmlFor={`${platform}-cta`} className="text-sm font-medium">
          Call to action
        </label>

        <input
          id={`${platform}-cta`}
          className={FIELD_CLASS}
          value={content.callToAction}
          maxLength={500}
          onChange={(event) =>
            onChange({
              callToAction: event.target.value,
            })
          }
          placeholder="Learn more"
        />
      </div>
    </fieldset>
  );
}
