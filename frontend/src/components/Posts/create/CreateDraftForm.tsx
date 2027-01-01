
"use client";

import {
  useEffect,
  useRef,
  useState,
  type FormEvent,
} from "react";

import Link from "next/link";
import { useRouter } from "next/navigation";

import {
  ArrowLeft,
  ImageIcon,
  LoaderCircle,
  Save,
} from "lucide-react";

import { useWorkspace } from "@/context/WorkspaceContext";
import { ApiError } from "@/lib/api/ApiError";
import { createPost } from "@/lib/api/post-commands";

import type { Platform } from "@/types/platform/Platform";

import type {
  CreatePostRequest,
  PostPlatformContentRequest,
} from "@/types/post/PostContracts";

import { Page, EmptyState } from "@/components/shared";
import { PageHeader } from "@/components/layout/PageHeader";
import { Button } from "@/components/ui/button";

import DraftPlatformFields, {
  EMPTY_PLATFORM_CONTENT,
  PLATFORM_LABELS,
  type DraftPlatformContent,
} from "./DraftPlatformFields";

const PLATFORMS: Platform[] = [
  "youtube",
  "instagram",
  "tiktok",
];

const FIELD_CLASS =
  "w-full rounded-md border border-input bg-background px-3 py-2 text-sm outline-none focus-visible:ring-2 focus-visible:ring-ring disabled:opacity-60";

function optionalText(value: string): string | null {
  return value.trim() || null;
}

function normalizeTags(value: string): string[] {
  const rawTags = value
    .split(",")
    .map((tag) => tag.trim())
    .filter(Boolean);

  if (rawTags.length > 30) {
    throw new Error(
      "A maximum of 30 tags is allowed per platform.",
    );
  }

  const tags: string[] = [];
  const unique = new Set<string>();

  for (const rawTag of rawTags) {
    if (
      rawTag.length > 100 ||
      rawTag.includes("\0")
    ) {
      throw new Error(
        "Each tag must contain at most 100 characters.",
      );
    }

    const tag = rawTag
      .replace(/^#+/, "")
      .trim();

    if (!tag) {
      throw new Error("Empty tags are not allowed.");
    }

    const key = tag.toLowerCase();

    if (unique.has(key)) {
      throw new Error(
        "Duplicate tags are not allowed.",
      );
    }

    unique.add(key);
    tags.push(tag);
  }

  return tags;
}

function buildRequest(
  title: string,
  description: string,
  platforms: Platform[],
  contents: Partial<
    Record<Platform, DraftPlatformContent>
  >,
): CreatePostRequest {
  const normalizedTitle = title.trim();

  if (
    !normalizedTitle ||
    title.length > 200 ||
    title.includes("\0")
  ) {
    throw new Error(
      "Enter a valid post title (1–200 characters).",
    );
  }

  if (
    description.length > 5000 ||
    description.includes("\0")
  ) {
    throw new Error("Invalid post description.");
  }

  const platformContents: PostPlatformContentRequest[] =
    platforms.map((platform) => {
      const content =
        contents[platform] ?? EMPTY_PLATFORM_CONTENT;

      if (
        content.title.length > 200 ||
        content.body.length > 5000 ||
        content.callToAction.length > 500 ||
        [
          content.title,
          content.body,
          content.callToAction,
        ].some((value) => value.includes("\0"))
      ) {
        throw new Error(
          `Invalid ${PLATFORM_LABELS[platform]} content.`,
        );
      }

      return {
        platform,
        title: optionalText(content.title),
        body: content.body.trim(),
        tags: normalizeTags(content.tags),
        callToAction: optionalText(
          content.callToAction,
        ),
      };
    });

  return {
    title: normalizedTitle,
    description: optionalText(description),
    mediaAssetId: null,
    platformContents,
  };
}

function getErrorMessage(error: unknown): string {
  if (error instanceof ApiError) {
    switch (error.status) {
      case 400:
        return "Please check the submitted information.";

      case 401:
        return "Your session has expired. Sign in again.";

      case 403:
        return "Only workspace owners can create drafts.";

      case 404:
        return "The workspace or selected resource is unavailable.";

      case 429:
        return "Too many requests. Please try again later.";

      default:
        return (
          "The save result could not be confirmed. " +
          "Check the posts list before trying again."
        );
    }
  }

  return (
    "The save result could not be confirmed. " +
    "Check the posts list before trying again."
  );
}

export default function CreateDraftForm() {
  const {
    state,
    activeWorkspace,
    contextVersion,
    pending,
  } = useWorkspace();

  return (
    <Page>
      <PageHeader
        eyebrow="Create content"
        title="Create post"
        description="Create and save a draft in your workspace."
      />

      {state.status === "loading" || pending ? (
        <div
          role="status"
          className="flex items-center justify-center gap-2 py-12 text-muted-foreground"
        >
          <LoaderCircle
            size={18}
            className="animate-spin"
          />
          Loading workspace…
        </div>
      ) : !activeWorkspace ||
        contextVersion === null ? (
        <EmptyState
          title="No active workspace."
          description="Select a workspace before creating a post."
        />
      ) : activeWorkspace.role !== "owner" ? (
        <div
          role="alert"
          className="space-y-4 rounded-lg border border-border p-6"
        >
          <h2 className="font-semibold">
            Draft creation is unavailable.
          </h2>

          <p className="text-sm text-muted-foreground">
            Only workspace owners can create posts.
          </p>

          <Button variant="outline" asChild>
            <Link href="/posts">
              <ArrowLeft size={16} />
              All posts
            </Link>
          </Button>
        </div>
      ) : (
        <WorkspaceDraftForm
          key={`${activeWorkspace.id}:${contextVersion}`}
          workspaceId={activeWorkspace.id}
        />
      )}
    </Page>
  );
}

function WorkspaceDraftForm({
  workspaceId,
}: {
  workspaceId: string;
}) {
  const router = useRouter();

  const [title, setTitle] = useState("");
  const [description, setDescription] = useState("");

  const [platforms, setPlatforms] = useState<Platform[]>(
    [],
  );

  const [contents, setContents] = useState<
    Partial<Record<Platform, DraftPlatformContent>>
  >({});

  const [saving, setSaving] = useState(false);
  const [saved, setSaved] = useState(false);
  const [uncertain, setUncertain] = useState(false);
  const [error, setError] = useState("");

  const submitting = useRef(false);
  const requestRef = useRef<AbortController | null>(null);

  useEffect(() => {
    return () => {
      requestRef.current?.abort();
    };
  }, []);

  const disabled = saving || saved || uncertain;

  function togglePlatform(platform: Platform) {
    setPlatforms((previous) =>
      previous.includes(platform)
        ? previous.filter((item) => item !== platform)
        : [...previous, platform],
    );

    setError("");
  }

  function updateContent(
    platform: Platform,
    fields: Partial<DraftPlatformContent>,
  ) {
    setContents((previous) => ({
      ...previous,
      [platform]: {
        ...EMPTY_PLATFORM_CONTENT,
        ...previous[platform],
        ...fields,
      },
    }));

    setError("");
  }

  async function handleSubmit(
    event: FormEvent<HTMLFormElement>,
  ) {
    event.preventDefault();

    if (submitting.current || saved || uncertain) {
      return;
    }

    setError("");

    let request: CreatePostRequest;

    try {
      request = buildRequest(
        title,
        description,
        platforms,
        contents,
      );
    } catch (validationError) {
      setError(
        validationError instanceof Error
          ? validationError.message
          : "Invalid draft information.",
      );

      return;
    }

    submitting.current = true;
    setSaving(true);

    const controller = new AbortController();

    requestRef.current = controller;

    try {
      const post = await createPost(
        workspaceId,
        request,
        controller.signal,
      );

      if (controller.signal.aborted) {
        return;
      }

      setSaved(true);

      router.replace(`/posts/${post.id}`);
    } catch (requestError) {
      if (controller.signal.aborted) {
        return;
      }

      const definitiveFailure =
        requestError instanceof ApiError &&
        [400, 401, 403, 404, 415, 429].includes(
          requestError.status,
        );

      if (!definitiveFailure) {
        setUncertain(true);
      }

      setError(getErrorMessage(requestError));
    } finally {
      if (requestRef.current === controller) {
        requestRef.current = null;
      }

      submitting.current = false;

      if (!controller.signal.aborted) {
        setSaving(false);
      }
    }
  }

  return (
    <form
      onSubmit={handleSubmit}
      className="max-w-3xl space-y-6"
      aria-busy={saving}
    >
      <fieldset
        disabled={disabled}
        className="space-y-4 rounded-lg border border-border p-5"
      >
        <legend className="px-2 font-semibold">
          General information
        </legend>

        <div className="space-y-2">
          <label
            htmlFor="post-title"
            className="text-sm font-medium"
          >
            Post title *
          </label>

          <input
            id="post-title"
            className={FIELD_CLASS}
            value={title}
            required
            maxLength={200}
            onChange={(event) => {
              setTitle(event.target.value);
              setError("");
            }}
            placeholder="Enter a post title"
          />

          <p className="text-xs text-muted-foreground">
            {title.length}/200
          </p>
        </div>

        <div className="space-y-2">
          <label
            htmlFor="post-description"
            className="text-sm font-medium"
          >
            Description
          </label>

          <textarea
            id="post-description"
            className={FIELD_CLASS}
            rows={4}
            value={description}
            maxLength={5000}
            onChange={(event) => {
              setDescription(event.target.value);
              setError("");
            }}
            placeholder="Optional description"
          />

          <p className="text-xs text-muted-foreground">
            {description.length}/5000
          </p>
        </div>
      </fieldset>

      <fieldset
        disabled={disabled}
        className="space-y-4 rounded-lg border border-border p-5"
      >
        <legend className="px-2 font-semibold">
          Platforms
        </legend>

        <p className="text-sm text-muted-foreground">
          Select platforms for this draft. Connected
          social accounts are not required.
        </p>

        <div className="flex flex-wrap gap-3">
          {PLATFORMS.map((platform) => (
            <label
              key={platform}
              className="flex cursor-pointer items-center gap-2 rounded-md border border-border px-4 py-3 text-sm"
            >
              <input
                type="checkbox"
                checked={platforms.includes(platform)}
                onChange={() =>
                  togglePlatform(platform)
                }
                className="size-4 accent-primary"
              />

              {PLATFORM_LABELS[platform]}
            </label>
          ))}
        </div>

        {platforms.length === 0 && (
          <p className="text-xs text-muted-foreground">
            You can save a draft without selecting
            platforms.
          </p>
        )}
      </fieldset>

      {platforms.map((platform) => (
        <DraftPlatformFields
          key={platform}
          platform={platform}
          content={
            contents[platform] ??
            EMPTY_PLATFORM_CONTENT
          }
          disabled={disabled}
          onChange={(fields) =>
            updateContent(platform, fields)
          }
        />
      ))}

      <div className="flex items-center gap-3 rounded-lg border border-dashed border-border p-5">
        <ImageIcon
          size={24}
          className="text-muted-foreground"
          aria-hidden="true"
        />

        <div>
          <h2 className="text-sm font-semibold">
            Media attachment
          </h2>

          <p className="text-sm text-muted-foreground">
            Media selection will be available in a
            later update.
          </p>
        </div>
      </div>

      {error && (
        <p role="alert" className="error-note">
          {error}
        </p>
      )}

      {saved && (
        <p role="status" className="text-sm">
          Draft saved. Opening post details…
        </p>
      )}

      <footer className="flex flex-wrap items-center justify-between gap-3 border-t border-border pt-5">
        {saving ? (
          <Button
            type="button"
            variant="ghost"
            disabled
          >
            <ArrowLeft size={16} />
            All posts
          </Button>
        ) : (
          <Button variant="ghost" asChild>
            <Link href="/posts">
              <ArrowLeft size={16} />
              All posts
            </Link>
          </Button>
        )}

        <Button
          type="submit"
          variant="brutal"
          size="lg"
          disabled={disabled}
        >
          {saving ? (
            <LoaderCircle
              size={16}
              className="animate-spin"
            />
          ) : (
            <Save size={16} />
          )}

          {saving
            ? "Saving…"
            : saved
              ? "Saved"
              : "Save draft"}
        </Button>
      </footer>
    </form>
  );
}
