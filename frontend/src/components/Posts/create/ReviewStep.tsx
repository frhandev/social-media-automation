import { ArrowUpRight } from "lucide-react";

import { PlatformBadge } from "@/components/layout/PlatformBadge";

import { SectionTitle, sizeLabel } from "@/components/shared";

import { Button } from "@/components/ui/button";

import type { MediaResponse } from "@/lib/api/media";
import type { Platform } from "@/types/platform/Platform";
import type { PlatformContent } from "@/types/platform/PlatformContent";

import WizardMediaPreview from "./WizardMediaPreview";

import { EMPTY_CONTENT } from "./draft-validation";

type Props = {
  title: string;
  description: string;
  media: MediaResponse | null;
  platforms: Platform[];
  contents: PlatformContent;

  onEditMedia: () => void;
  onEditPlatforms: () => void;
  onEditContent: () => void;
};

function EditButton({ onClick }: { onClick: () => void }) {
  return (
    <Button type="button" variant="ghost" size="sm" onClick={onClick}>
      Edit
      <ArrowUpRight size={14} />
    </Button>
  );
}

export default function ReviewStep({
  title,
  description,
  media,
  platforms,
  contents,
  onEditMedia,
  onEditPlatforms,
  onEditContent,
}: Props) {
  return (
    <section className="min-w-0 space-y-6">
      <div>
        <SectionTitle>Review your post</SectionTitle>

        <p className="text-sm text-muted-foreground">
          Make sure everything looks right before saving your draft.
        </p>
      </div>

      <div className="review-row">
        <p className="eyebrow">General information</p>

        <div className="min-w-0 space-y-2">
          <h3 className="wrap-break-word font-display text-lg font-semibold">
            {title}
          </h3>

          <p className="whitespace-pre-wrap wrap-break-word text-sm text-muted-foreground">
            {description || "No description provided."}
          </p>
        </div>

        <EditButton onClick={onEditContent} />
      </div>

      <div className="review-row">
        <p className="eyebrow">Media</p>

        <div className="flex min-w-0 flex-wrap items-center gap-5">
          <div className="w-28 shrink-0 overflow-hidden rounded-lg border border-border">
            <WizardMediaPreview media={media} />
          </div>

          <div className="min-w-0 space-y-2">
            {media ? (
              <>
                <p className="break-all text-sm font-semibold">
                  {media.originalFileName}
                </p>

                <p className="text-xs text-subtle">
                  {media.mimeType}
                  {" · "}
                  {sizeLabel(media.sizeBytes)}
                </p>
              </>
            ) : (
              <p className="text-sm text-muted-foreground">
                No media selected.
              </p>
            )}
          </div>
        </div>

        <EditButton onClick={onEditMedia} />
      </div>

      <div className="review-row">
        <p className="eyebrow">Platforms</p>

        <div className="flex min-w-0 flex-wrap gap-2">
          {platforms.length > 0 ? (
            platforms.map((platform) => (
              <PlatformBadge key={platform} platform={platform} />
            ))
          ) : (
            <p className="text-sm text-muted-foreground">
              No platforms selected.
            </p>
          )}
        </div>

        <EditButton onClick={onEditPlatforms} />
      </div>

      <div className="review-row">
        <p className="eyebrow">Platform content</p>

        <div className="min-w-0 space-y-7">
          {platforms.length === 0 && (
            <p className="text-sm text-muted-foreground">
              No platform-specific content.
            </p>
          )}

          {platforms.map((platform) => {
            const content = contents[platform] ?? EMPTY_CONTENT;

            return (
              <article
                key={platform}
                className="min-w-0 space-y-4 border-b border-border pb-6 last:border-0 last:pb-0"
              >
                <PlatformBadge platform={platform} />

                {content.title.trim() && (
                  <h3 className="wrap-break-word font-display text-lg font-semibold">
                    {content.title}
                  </h3>
                )}

                <p className="whitespace-pre-wrap wrap-break-word text-sm leading-7 text-muted-foreground">
                  {content.body || "No content provided."}
                </p>

                {content.tags.trim() && (
                  <p className="wrap-break-word text-sm text-brand-2">
                    {content.tags}
                  </p>
                )}

                {content.cta.trim() && (
                  <p className="wrap-break-word text-sm font-medium">
                    {content.cta}
                  </p>
                )}
              </article>
            );
          })}
        </div>

        <EditButton onClick={onEditContent} />
      </div>

      <p className="text-xs leading-6 text-subtle">
        No content has been published or scheduled.
      </p>
    </section>
  );
}
