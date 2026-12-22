"use client";

import { cn } from "@/lib/utils";

import { ArrowUpRight, Upload } from "lucide-react";

import { useRef, useState } from "react";

import { Button } from "../ui/button";

type Props = {
  onFile: (file: File) => void;
  disabled?: boolean;
  compact?: boolean;
};

export default function UploadArea({
  onFile,
  disabled = false,
  compact = false,
}: Props) {
  const input = useRef<HTMLInputElement>(null);

  const [dragging, setDragging] = useState(false);

  const [error, setError] = useState("");

  function accept(files: File[]) {
    if (disabled || files.length === 0) return;

    setError("");

    if (files.length !== 1) {
      setError("Please select one file at a time.");

      return;
    }

    onFile(files[0]);
  }

  return (
    <div
      className={cn(
        "drop-zone",
        compact && "drop-compact",
        dragging && !disabled && "dragging",
      )}
      onDragOver={(event) => {
        event.preventDefault();

        if (!disabled) setDragging(true);
      }}
      onDragLeave={() => setDragging(false)}
      onDrop={(event) => {
        event.preventDefault();

        setDragging(false);

        accept(Array.from(event.dataTransfer.files));
      }}
    >
      <Upload size={compact ? 22 : 30} strokeWidth={1.4} />

      <div>
        <p className="font-display text-lg font-bold">DROP MEDIA HERE</p>

        <p className="mt-1 text-xs text-muted-foreground">
          JPEG, PNG, WebP or MP4
        </p>

        <p className="mt-1 text-xs text-muted-foreground">
          Images up to 10 MiB · Videos up to 100 MiB
        </p>
      </div>

      <Button
        type="button"
        variant="outline"
        disabled={disabled}
        onClick={() => input.current?.click()}
      >
        {disabled ? "Uploading..." : "Browse files"}

        <ArrowUpRight size={14} />
      </Button>

      <input
        ref={input}
        type="file"
        accept=".jpg,.jpeg,.png,.webp,.mp4"
        disabled={disabled}
        className="sr-only"
        aria-label="Upload media files"
        onChange={(event) => {
          accept(Array.from(event.target.files ?? []));

          event.target.value = "";
        }}
      />

      {error && (
        <p role="alert" className="text-sm text-destructive">
          {error}
        </p>
      )}
    </div>
  );
}
