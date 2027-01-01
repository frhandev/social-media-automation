"use client";

import { useEffect, useRef, useState } from "react";

import Link from "next/link";
import { useRouter } from "next/navigation";

import { ArrowLeft, ArrowRight, LoaderCircle, Save } from "lucide-react";

import { useWorkspace } from "@/context/WorkspaceContext";

import { ApiError } from "@/lib/api/ApiError";
import { createPost } from "@/lib/api/post-commands";

import type { MediaResponse } from "@/lib/api/media";
import type { Platform } from "@/types/platform/Platform";
import type { PlatformContent } from "@/types/platform/PlatformContent";
import type { Content } from "@/types/post/Content";
import type { CreatePostRequest } from "@/types/post/PostContracts";

import { PageHeader } from "@/components/layout/PageHeader";
import { Button } from "@/components/ui/button";

import { Page, EmptyState } from "@/components/shared";

import WizardStepper, { type WizardStep } from "./WizardStepper";

import MediaSelectionStep from "./MediaSelectionStep";
import PlatformSelectionStep from "./PlatformSelectionStep";
import ContentStep from "./ContentStep";
import ReviewStep from "./ReviewStep";
import PublishingStep from "./PublishingStep";

import { buildDraftRequest, EMPTY_CONTENT } from "./draft-validation";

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
        return "The workspace or selected media is unavailable.";

      case 429:
        return "Too many requests. Try again later.";
    }
  }

  return (
    "The save result could not be confirmed. " +
    "Check the posts list before trying again."
  );
}

export default function CreatePostWizard() {
  const { state, activeWorkspace, contextVersion, pending } = useWorkspace();

  return (
    <Page>
      <PageHeader
        eyebrow="Create content"
        title="Create post"
        description="One idea. Your voice. Every channel."
      />

      {state.status === "loading" || pending ? (
        <div
          role="status"
          className="flex items-center justify-center gap-2 py-12 text-muted-foreground"
        >
          <LoaderCircle size={18} className="animate-spin" />
          Loading workspace…
        </div>
      ) : !activeWorkspace || contextVersion === null ? (
        <EmptyState
          title="No active workspace."
          description="Select a workspace before creating a post."
        />
      ) : activeWorkspace.role !== "owner" ? (
        <div
          role="alert"
          className="space-y-4 rounded-lg border border-border p-6"
        >
          <h2 className="font-semibold">Draft creation is unavailable.</h2>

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
        <WorkspacePostWizard
          key={`${activeWorkspace.id}:${contextVersion}`}
          workspaceId={activeWorkspace.id}
        />
      )}
    </Page>
  );
}

function WorkspacePostWizard({ workspaceId }: { workspaceId: string }) {
  const router = useRouter();

  const [step, setStep] = useState<WizardStep>(1);

  const [media, setMedia] = useState<MediaResponse | null>(null);

  const [platforms, setPlatforms] = useState<Platform[]>([]);

  const [title, setTitle] = useState("");
  const [description, setDescription] = useState("");

  const [contents, setContents] = useState<PlatformContent>({});

  const [error, setError] = useState("");

  const [saving, setSaving] = useState(false);
  const [saved, setSaved] = useState(false);

  const [uncertain, setUncertain] = useState(false);

  const submitting = useRef(false);

  const requestRef = useRef<AbortController | null>(null);

  const locked = saving || saved || uncertain;

  useEffect(() => {
    return () => {
      requestRef.current?.abort();
    };
  }, []);

  function goToStep(target: WizardStep) {
    if (locked || submitting.current) {
      return;
    }

    setStep(target);
    setError("");
  }

  function selectMedia(selected: MediaResponse | null) {
    if (locked || submitting.current) {
      return;
    }

    if (
      selected &&
      selected.workspaceId.toLowerCase() !== workspaceId.toLowerCase()
    ) {
      setError("The selected media belongs to another workspace.");

      return;
    }

    setMedia(selected);
    setError("");
  }

  function togglePlatform(platform: Platform) {
    if (locked) return;

    setPlatforms((previous) =>
      previous.includes(platform)
        ? previous.filter((item) => item !== platform)
        : [...previous, platform],
    );

    setError("");
  }

  function updateContent(platform: Platform, fields: Partial<Content>) {
    if (locked) return;

    setContents((previous) => ({
      ...previous,
      [platform]: {
        ...EMPTY_CONTENT,
        ...previous[platform],
        ...fields,
      },
    }));

    setError("");
  }

  function getRequest(): CreatePostRequest {
    if (
      media &&
      media.workspaceId.toLowerCase() !== workspaceId.toLowerCase()
    ) {
      throw new Error("Invalid media workspace.");
    }

    return buildDraftRequest(
      title,
      description,
      media?.id ?? null,
      platforms,
      contents,
    );
  }

  function nextStep() {
    if (locked || submitting.current) {
      return;
    }

    if (step === 1) {
      goToStep(2);
      return;
    }

    if (step === 2) {
      goToStep(3);
      return;
    }

    if (step === 3 || step === 4) {
      try {
        getRequest();

        goToStep(step === 3 ? 4 : 5);
      } catch (validationError) {
        setError(
          validationError instanceof Error
            ? validationError.message
            : "Invalid draft information.",
        );
      }
    }
  }

  function previousStep() {
    if (step === 1 || locked) return;

    goToStep((step - 1) as WizardStep);
  }

  async function saveDraft() {
    if (submitting.current || locked || step !== 5) {
      return;
    }

    setError("");

    let request: CreatePostRequest;

    try {
      request = getRequest();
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
      const post = await createPost(workspaceId, request, controller.signal);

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
        [400, 401, 403, 404, 415, 429].includes(requestError.status);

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
    <>
      <WizardStepper
        step={step}
        disabled={locked}
        onStepChange={(target) => {
          if (target <= step) {
            goToStep(target);
          }
        }}
      />

      <p className="text-xs text-subtle">Step {step} of 5</p>

      <div aria-busy={saving}>
        {step === 1 && (
          <MediaSelectionStep
            workspaceId={workspaceId}
            selectedMedia={media}
            onSelect={selectMedia}
          />
        )}

        {step === 2 && (
          <PlatformSelectionStep
            platforms={platforms}
            onToggle={togglePlatform}
          />
        )}

        {step === 3 && (
          <ContentStep
            title={title}
            description={description}
            onTitleChange={(value) => {
              setTitle(value);
              setError("");
            }}
            onDescriptionChange={(value) => {
              setDescription(value);
              setError("");
            }}
            platforms={platforms}
            media={media}
            contents={contents}
            onContentChange={updateContent}
          />
        )}

        {step === 4 && (
          <ReviewStep
            title={title}
            description={description}
            media={media}
            platforms={platforms}
            contents={contents}
            onEditMedia={() => goToStep(1)}
            onEditPlatforms={() => goToStep(2)}
            onEditContent={() => goToStep(3)}
          />
        )}

        {step === 5 && (
          <PublishingStep title={title} media={media} platforms={platforms} />
        )}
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

      <footer className="wizard-footer">
        {uncertain || step === 1 ? (
          <Button variant="ghost" asChild>
            <Link href="/posts">
              <ArrowLeft size={15} />
              All posts
            </Link>
          </Button>
        ) : (
          <Button
            type="button"
            variant="ghost"
            disabled={locked}
            onClick={previousStep}
          >
            <ArrowLeft size={15} />
            Back
          </Button>
        )}

        {step === 5 ? (
          <Button
            type="button"
            variant="brutal"
            size="lg"
            disabled={locked}
            onClick={() => void saveDraft()}
          >
            {saving ? (
              <LoaderCircle size={16} className="animate-spin" />
            ) : (
              <Save size={16} />
            )}

            {saving ? "Saving…" : saved ? "Saved" : "Save draft"}
          </Button>
        ) : (
          <Button
            type="button"
            variant="brutal"
            size="lg"
            disabled={locked}
            onClick={nextStep}
          >
            {step === 1
              ? "Continue to platforms"
              : step === 2
                ? "Continue to content"
                : step === 3
                  ? "Continue to review"
                  : "Continue to publishing"}

            <ArrowRight size={16} />
          </Button>
        )}
      </footer>
    </>
  );
}
