import type { Platform } from "@/types/platform/Platform";
import type { PlatformContent } from "@/types/platform/PlatformContent";
import type { Content } from "@/types/post/Content";

import type {
  CreatePostRequest,
  PostDetailsResponse,
} from "@/types/post/PostContracts";

export const EMPTY_CONTENT: Content = {
  title: "",
  body: "",
  tags: "",
  cta: "",
};

function parseTagInput(value: string): string[] {
  const tags: string[] = [];

  let current = "";
  let quoted = false;
  let closedQuote = false;

  function appendTag() {
    const tag = current.trim();

    if (tag) {
      tags.push(tag);
    }

    current = "";
    closedQuote = false;
  }

  for (let index = 0; index < value.length; index++) {
    const character = value[index];

    if (quoted) {
      if (character === '"') {
        if (value[index + 1] === '"') {
          current += '"';
          index++;
        } else {
          quoted = false;
          closedQuote = true;
        }
      } else {
        current += character;
      }

      continue;
    }

    if (character === ",") {
      appendTag();
      continue;
    }

    if (closedQuote) {
      if (!/\s/.test(character)) {
        throw new Error("Invalid quoted tag.");
      }

      continue;
    }

    if (character === '"') {
      if (current.trim()) {
        throw new Error("Invalid quoted tag.");
      }

      current = "";
      quoted = true;
      continue;
    }

    current += character;
  }

  if (quoted) {
    throw new Error("An opening tag quote is not closed.");
  }

  appendTag();

  return tags;
}

export function formatDraftTags(tags: readonly string[]): string {
  return tags
    .map((tag) => {
      if (/[",\r\n]/.test(tag)) {
        return `"${tag.replace(/"/g, '""')}"`;
      }

      return tag;
    })
    .join(", ");
}

export function normalizeDraftTags(value: string): string[] {
  const rawTags = parseTagInput(value);

  if (rawTags.length > 30) {
    throw new Error("A maximum of 30 tags is allowed per platform.");
  }

  const unique = new Set<string>();

  return rawTags.map((rawTag) => {
    if (rawTag.length > 100 || rawTag.includes("\0")) {
      throw new Error("Each tag must contain at most 100 characters.");
    }

    const tag = rawTag.replace(/^#+/, "").trim();

    if (!tag) {
      throw new Error("Empty tags are not allowed.");
    }

    const key = tag.toLowerCase();

    if (unique.has(key)) {
      throw new Error("Duplicate tags are not allowed.");
    }

    unique.add(key);

    return tag;
  });
}

export function buildDraftRequest(
  title: string,
  description: string,
  mediaAssetId: string | null,
  platforms: Platform[],
  contents: PlatformContent,
): CreatePostRequest {
  if (!title.trim() || title.length > 200 || title.includes("\0")) {
    throw new Error("Enter a valid post title (1–200 characters).");
  }

  if (description.length > 5000 || description.includes("\0")) {
    throw new Error("Invalid post description.");
  }

  if (platforms.length > 3 || new Set(platforms).size !== platforms.length) {
    throw new Error("Invalid platform selection.");
  }

  return {
    title: title.trim(),
    description: description.trim() || null,
    mediaAssetId,

    platformContents: platforms.map((platform) => {
      const content = contents[platform] ?? EMPTY_CONTENT;

      if (
        content.title.length > 200 ||
        content.body.length > 5000 ||
        content.cta.length > 500 ||
        [content.title, content.body, content.cta].some((value) =>
          value.includes("\0"),
        )
      ) {
        throw new Error(`Invalid ${platform} content.`);
      }

      return {
        platform,
        title: content.title.trim() || null,
        body: content.body.trim(),
        tags: normalizeDraftTags(content.tags),
        callToAction: content.cta.trim() || null,
      };
    }),
  };
}

export function getDraftInitialValues(post?: PostDetailsResponse) {
  const contents: PlatformContent = {};

  const platforms: Platform[] = [];

  for (const content of post?.platformContents ?? []) {
    platforms.push(content.platform);

    contents[content.platform] = {
      title: content.title ?? "",
      body: content.body,
      tags: formatDraftTags(content.tags),
      cta: content.callToAction ?? "",
    };
  }

  return {
    title: post?.title ?? "",
    description: post?.description ?? "",
    platforms,
    contents,
  };
}
