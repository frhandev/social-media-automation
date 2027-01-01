"use client";

import { useState } from "react";

import { PLATFORMS } from "@/components/layout/PlatformBadge";

import { Field, SectionTitle, Tabs } from "@/components/shared";

import type { MediaResponse } from "@/lib/api/media";
import type { Platform } from "@/types/platform/Platform";
import type { PlatformContent } from "@/types/platform/PlatformContent";
import type { Content } from "@/types/post/Content";

import PlatformContentPreview from "./PlatformContentPreview";

import { EMPTY_CONTENT } from "./draft-validation";

type Props = {
  title: string;
  description: string;

  onTitleChange: (value: string) => void;
  onDescriptionChange: (value: string) => void;

  platforms: Platform[];
  media: MediaResponse | null;
  contents: PlatformContent;

  onContentChange: (platform: Platform, fields: Partial<Content>) => void;
};

export default function ContentStep({
  title,
  description,
  onTitleChange,
  onDescriptionChange,
  platforms,
  media,
  contents,
  onContentChange,
}: Props) {
  const [selectedTab, setSelectedTab] = useState<Platform>("youtube");

  const activePlatform = platforms.includes(selectedTab)
    ? selectedTab
    : platforms[0];

  const content = activePlatform
    ? (contents[activePlatform] ?? EMPTY_CONTENT)
    : EMPTY_CONTENT;

  function updateField(fields: Partial<Content>) {
    if (activePlatform) {
      onContentChange(activePlatform, fields);
    }
  }

  return (
    <div className="space-y-8">
      <div>
        <SectionTitle>Customize your content</SectionTitle>

        <p className="text-sm text-muted-foreground">
          Give your draft a title and customize content for each selected
          platform.
        </p>
      </div>

      <section className="panel space-y-5">
        <h2 className="font-display text-xl font-bold">General information</h2>

        <Field label="Post title *" hint={`${title.length}/200`}>
          <input
            className="form-control"
            aria-label="Post title"
            value={title}
            maxLength={200}
            required
            placeholder="Enter a post title"
            onChange={(event) => onTitleChange(event.target.value)}
          />
        </Field>

        <Field label="Description" hint={`${description.length}/5000`}>
          <textarea
            className="form-control min-h-24"
            aria-label="Post description"
            value={description}
            maxLength={5000}
            placeholder="Optional description"
            onChange={(event) => onDescriptionChange(event.target.value)}
          />
        </Field>
      </section>

      {!activePlatform ? (
        <p className="text-sm text-muted-foreground">
          No platforms selected. You can save this as a general draft.
        </p>
      ) : (
        <>
          <Tabs
            label="Platform content"
            items={platforms.map((platform) => PLATFORMS[platform].label)}
            value={PLATFORMS[activePlatform].label}
            onChange={(label) => {
              const platform = platforms.find(
                (item) => PLATFORMS[item].label === label,
              );

              if (platform) {
                setSelectedTab(platform);
              }
            }}
          />

          <div className="editor-layout">
            <section className="min-w-0 space-y-6">
              <div>
                <h2 className="font-display text-xl font-bold">
                  {PLATFORMS[activePlatform].label} Content
                </h2>

                <p className="mt-1 text-xs text-subtle">
                  All platform fields are optional for drafts.
                </p>
              </div>

              <Field
                label={activePlatform === "tiktok" ? "Hook" : "Title"}
                hint={`${content.title.length}/200`}
              >
                <input
                  className="form-control"
                  value={content.title}
                  maxLength={200}
                  placeholder="Optional title"
                  onChange={(event) =>
                    updateField({
                      title: event.target.value,
                    })
                  }
                />
              </Field>

              <Field
                label={activePlatform === "youtube" ? "Description" : "Caption"}
                hint={`${content.body.length}/5000`}
              >
                <textarea
                  className="form-control min-h-48"
                  value={content.body}
                  maxLength={5000}
                  placeholder="Write your content..."
                  onChange={(event) =>
                    updateField({
                      body: event.target.value,
                    })
                  }
                />
              </Field>

              <Field
                label={activePlatform === "youtube" ? "Tags" : "Hashtags"}
                hint="Comma-separated · Maximum 30"
              >
                <input
                  className="form-control"
                  value={content.tags}
                  maxLength={4000}
                  placeholder="#SocialFlow, #Content"
                  onChange={(event) =>
                    updateField({
                      tags: event.target.value,
                    })
                  }
                />
              </Field>

              <Field label="Call to action" hint={`${content.cta.length}/500`}>
                <input
                  className="form-control"
                  value={content.cta}
                  maxLength={500}
                  placeholder="Learn more"
                  onChange={(event) =>
                    updateField({
                      cta: event.target.value,
                    })
                  }
                />
              </Field>
            </section>

            <PlatformContentPreview
              platform={activePlatform}
              content={content}
              media={media}
            />
          </div>
        </>
      )}
    </div>
  );
}
