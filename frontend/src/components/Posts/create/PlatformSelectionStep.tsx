import { Check } from "lucide-react";

import { PlatformBadge, PLATFORMS } from "@/components/layout/PlatformBadge";

import { SectionTitle } from "@/components/shared";
import { cn } from "@/lib/utils";

import type { Platform } from "@/types/platform/Platform";

type Props = {
  platforms: Platform[];
  onToggle: (platform: Platform) => void;
};

const AVAILABLE_PLATFORMS: Platform[] = ["youtube", "instagram", "tiktok"];

export default function PlatformSelectionStep({ platforms, onToggle }: Props) {
  return (
    <section>
      <SectionTitle>Where should this go?</SectionTitle>

      <p className="mb-6 text-sm text-muted-foreground">
        Choose platforms for your draft. Connected accounts are not required
        yet.
      </p>

      <div className="grid gap-5 md:grid-cols-3">
        {AVAILABLE_PLATFORMS.map((platform) => {
          const selected = platforms.includes(platform);

          return (
            <button
              key={platform}
              type="button"
              aria-pressed={selected}
              onClick={() => onToggle(platform)}
              className={cn("choice min-w-0", selected && "selected")}
            >
              <div className="mb-4">
                <PlatformBadge platform={platform} />
              </div>

              <h3 className="mb-2 font-display text-xl font-bold">
                {PLATFORMS[platform].label}
              </h3>

              <p className="mb-5 text-xs text-subtle">
                Platform-specific content
              </p>

              <p className="text-xs font-semibold">
                {selected ? "Selected for draft" : "Available for drafts"}
              </p>

              <span className="choice-check" aria-hidden="true">
                {selected && <Check size={13} />}
              </span>
            </button>
          );
        })}
      </div>

      <p className="mt-5 text-xs text-muted-foreground">
        You can continue without selecting platforms.
      </p>
    </section>
  );
}
