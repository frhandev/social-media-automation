"use client";

import { ImageIcon, Video } from "lucide-react";

import { mediaContentUrl, type MediaResponse } from "@/lib/api/media";

type Props = {
  media: MediaResponse | null;
  playback?: boolean;
};

export default function WizardMediaPreview({ media, playback = false }: Props) {
  if (!media) {
    return (
      <div className="flex aspect-video items-center justify-center bg-muted text-muted-foreground">
        <ImageIcon size={30} />
      </div>
    );
  }

  const src = mediaContentUrl(media.workspaceId, media.id);

  if (media.mediaType === "video") {
    if (playback) {
      return (
        <video
          key={src}
          src={src}
          controls
          preload="metadata"
          className="aspect-video w-full bg-black object-contain"
        />
      );
    }

    return (
      <div className="flex aspect-video items-center justify-center bg-muted text-muted-foreground">
        <Video size={30} />
      </div>
    );
  }

  return (
    // Protected same-origin media endpoint.
    // eslint-disable-next-line @next/next/no-img-element
    <img
      key={src}
      src={src}
      alt={media.originalFileName}
      loading="lazy"
      decoding="async"
      className="aspect-video w-full object-cover"
    />
  );
}
