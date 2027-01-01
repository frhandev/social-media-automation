import { CalendarClock, Check, Clock3, FileText, Lock } from "lucide-react";

import { PlatformBadge } from "@/components/layout/PlatformBadge";
import { SectionTitle } from "@/components/shared";

import type { MediaResponse } from "@/lib/api/media";
import type { Platform } from "@/types/platform/Platform";

import WizardMediaPreview from "./WizardMediaPreview";

type Props = {
  title: string;
  media: MediaResponse | null;
  platforms: Platform[];
};

export default function PublishingStep({ title, media, platforms }: Props) {
  return (
    <div className="space-y-8">
      <div>
        <SectionTitle>Choose how to finish</SectionTitle>

        <p className="text-sm text-muted-foreground">
          Save your content as a draft. Publishing and scheduling will become
          available later.
        </p>
      </div>

      <div className="editor-layout">
        <section className="min-w-0 space-y-6">
          <div
            role="group"
            aria-label="Publishing method"
            className="grid gap-4 sm:grid-cols-2"
          >
            <button
              type="button"
              aria-pressed="true"
              className="choice selected flex min-h-48 flex-col items-start sm:col-span-2"
            >
              <FileText size={25} />

              <span className="choice-check">
                <Check size={13} />
              </span>

              <h3 className="mt-6 font-display text-lg font-bold">
                SAVE DRAFT
              </h3>

              <p className="mt-2 text-left text-xs leading-6 text-muted-foreground">
                Save your content in your workspace without publishing.
              </p>
            </button>

            <button
              type="button"
              disabled
              className="choice flex min-h-48 cursor-not-allowed flex-col items-start opacity-50"
            >
              <Clock3 size={25} />

              <span className="choice-check">
                <Lock size={13} />
              </span>

              <h3 className="mt-6 font-display text-lg font-bold">
                PUBLISH NOW
              </h3>

              <p className="mt-2 text-left text-xs leading-6">
                Publishing is not available yet.
              </p>
            </button>

            <button
              type="button"
              disabled
              className="choice flex min-h-48 cursor-not-allowed flex-col items-start opacity-50"
            >
              <CalendarClock size={25} />

              <span className="choice-check">
                <Lock size={13} />
              </span>

              <h3 className="mt-6 font-display text-lg font-bold">SCHEDULE</h3>

              <p className="mt-2 text-left text-xs leading-6">
                Scheduling is not available yet.
              </p>
            </button>
          </div>
        </section>

        <aside className="min-w-0 self-start">
          <section className="panel space-y-5">
            <p className="eyebrow">YOUR POST, AT A GLANCE</p>

            <div className="overflow-hidden rounded-lg border border-border">
              <WizardMediaPreview media={media} />
            </div>

            <h3 className="wrap-break-word font-display text-lg font-bold">
              {title}
            </h3>

            <p className="break-all text-xs text-subtle">
              {media?.originalFileName || "No media selected"}
            </p>

            <div className="border-t border-border pt-4">
              <p className="eyebrow mb-3">SELECTED PLATFORMS</p>

              <div className="flex flex-wrap gap-2">
                {platforms.map((platform) => (
                  <PlatformBadge key={platform} platform={platform} />
                ))}

                {platforms.length === 0 && (
                  <p className="text-xs text-subtle">No platforms selected.</p>
                )}
              </div>
            </div>

            <div className="border-t border-border pt-4">
              <p className="eyebrow mb-3">PUBLISHING METHOD</p>

              <p className="text-sm font-semibold">Save as draft</p>
            </div>

            <div className="border-t border-border pt-4">
              <p className="text-xs leading-6 text-muted-foreground">
                Nothing will be published or scheduled.
              </p>
            </div>
          </section>
        </aside>
      </div>
    </div>
  );
}
