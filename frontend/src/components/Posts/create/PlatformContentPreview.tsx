import { PlatformBadge, PLATFORMS } from "@/components/layout/PlatformBadge";

import { SectionTitle } from "@/components/shared";

import type { MediaResponse } from "@/lib/api/media";
import type { Platform } from "@/types/platform/Platform";
import type { Content } from "@/types/post/Content";

import WizardMediaPreview from "./WizardMediaPreview";

type Props = {
  platform: Platform;
  content: Content;
  media: MediaResponse | null;
};

export default function PlatformContentPreview({
  platform,
  content,
  media,
}: Props) {
  return (
    <aside className="min-w-0">
      <SectionTitle>
        Live Preview
        <span className="ml-2 text-[10px] font-normal text-subtle">
          APPROXIMATE
        </span>
      </SectionTitle>

      <div className="overflow-hidden rounded-lg border border-border bg-card">
        <div className="flex items-center justify-between p-4">
          <PlatformBadge platform={platform} />

          <span className="text-[10px] text-subtle">PREVIEW</span>
        </div>

        <WizardMediaPreview media={media} />

        <div className="space-y-4 p-5">
          {(platform !== "instagram" || content.title.trim()) && (
            <h3 className="wrap-break-word font-display text-lg font-semibold">
              {content.title.trim() || "Your post title"}
            </h3>
          )}

          <p className="whitespace-pre-wrap wrap-break-word text-sm leading-6 text-muted-foreground">
            {content.body.trim() || "Your content will appear here."}
          </p>

          {content.tags.trim() && (
            <p className="wrap-break-word text-xs text-brand-2">
              {content.tags}
            </p>
          )}

          {content.cta.trim() && (
            <p className="text-sm font-semibold">{content.cta}</p>
          )}
        </div>
      </div>

      <p className="mt-4 text-center text-[11px] text-subtle">
        Preview for {PLATFORMS[platform].label}. Actual platform layouts may
        vary.
      </p>
    </aside>
  );
}
