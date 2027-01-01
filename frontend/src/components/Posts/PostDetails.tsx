"use client";

import { useState } from "react";

import Link from "next/link";

import { ArrowLeft, LoaderCircle, Pencil } from "lucide-react";

import { useAuth } from "@/context/AuthContext";

import { useWorkspace } from "@/context/WorkspaceContext";

import MediaDetails from "@/components/Media/MediaDetails";

import type { PostDetailsResponse } from "@/types/post/PostContracts";

import { PageHeader } from "../layout/PageHeader";
import { PlatformBadge } from "../layout/PlatformBadge";
import { StatusBadge } from "../layout/StatusBadge";

import { EmptyState, Page, SectionTitle } from "../shared";

import { Button } from "../ui/button";

import { usePostDetails } from "./usePostDetails";

import DeletePostDialog from "./DeletePostDialog";

function formatPostDate(value: string): string {
  return new Intl.DateTimeFormat("en-GB", {
    dateStyle: "medium",
    timeStyle: "short",
  }).format(new Date(value));
}

function BackToPosts() {
  return (
    <Link
      href="/posts"
      className="inline-flex items-center gap-2 text-xs text-muted-foreground"
    >
      <ArrowLeft size={14} />
      All posts
    </Link>
  );
}

function LoadingDetails() {
  return (
    <div
      role="status"
      aria-live="polite"
      className="flex items-center justify-center gap-2 py-12 text-muted-foreground"
    >
      <LoaderCircle size={18} className="animate-spin" />
      Loading post details…
    </div>
  );
}

export default function PostDetails({ id }: { id: string }) {
  const { session, action } = useAuth();

  const { state, activeWorkspace, contextVersion, pending } = useWorkspace();

  return (
    <Page>
      <BackToPosts />

      {session.status !== "authenticated" ||
      action !== null ||
      state.status === "loading" ||
      pending ? (
        <LoadingDetails />
      ) : !activeWorkspace || contextVersion === null ? (
        <EmptyState
          title="No active workspace."
          description="Select a workspace to view this post."
          action={
            <Button asChild variant="outline">
              <Link href="/posts">Back to posts</Link>
            </Button>
          }
        />
      ) : (
        <WorkspacePostDetails
          key={`${activeWorkspace.id}:${contextVersion}:${id}`}
          workspaceId={activeWorkspace.id}
          workspaceName={activeWorkspace.name}
          contextVersion={contextVersion}
          postId={id}
          sessionKey={session}
          canManage={activeWorkspace.role === "owner"}
        />
      )}
    </Page>
  );
}

function WorkspacePostDetails({
  workspaceId,
  workspaceName,
  contextVersion,
  postId,
  sessionKey,
  canManage,
}: {
  workspaceId: string;
  workspaceName: string;
  contextVersion: number;
  postId: string;
  sessionKey: object;
  canManage: boolean;
}) {
  const { state, reload } = usePostDetails(
    workspaceId,
    postId,
    contextVersion,
    sessionKey,
  );

  if (state.status === "loading") {
    return <LoadingDetails />;
  }

  if (state.status === "not-found") {
    return (
      <EmptyState
        title="Post not found."
        description="This post is not available in the current workspace."
        action={
          <Button asChild variant="outline">
            <Link href="/posts">Back to posts</Link>
          </Button>
        }
      />
    );
  }

  if (state.status === "error") {
    return (
      <div
        role="alert"
        className="space-y-4 rounded-lg border border-border p-6"
      >
        <div>
          <h2 className="font-semibold">Unable to load post details.</h2>

          <p className="mt-1 text-sm text-muted-foreground">{state.message}</p>
        </div>

        <Button variant="outline" onClick={reload}>
          Try again
        </Button>
      </div>
    );
  }

  return (
    <PostContent
      key={`${state.data.id}:${state.data.version}`}
      post={state.data}
      workspaceName={workspaceName}
      sessionKey={sessionKey}
      canManage={canManage && state.data.workflowStatus === "draft"}
      onReload={reload}
    />
  );
}

function PostContent({
  post,
  workspaceName,
  sessionKey,
  canManage,
  onReload,
}: {
  post: PostDetailsResponse;
  workspaceName: string;
  sessionKey: object;
  canManage: boolean;
  onReload: () => void;
}) {
  return (
    <>
      <PageHeader
        eyebrow="Post details"
        title={post.title}
        description={
          <>
            Created {formatPostDate(post.createdAtUtc)}
            {" · "}
            {workspaceName}
          </>
        }
        action={
          <div className="flex flex-wrap items-center gap-3">
            <StatusBadge status={post.workflowStatus} />

            {canManage && (
              <>
                <Button variant="outline" asChild>
                  <Link href={`/posts/${post.id}/edit`}>
                    <Pencil size={15} />
                    Edit post
                  </Link>
                </Button>

                <DeletePostDialog
                  post={post}
                  sessionKey={sessionKey}
                  onReload={onReload}
                />
              </>
            )}
          </div>
        }
      />

      <div className="editor-layout">
        <div className="min-w-0 space-y-8">
          <section className="panel">
            <SectionTitle>Post information</SectionTitle>

            <p className="whitespace-pre-wrap wrap-break-word text-sm leading-7 text-muted-foreground">
              {post.description || "No description provided."}
            </p>

            <div className="mt-6 border-t border-border pt-5">
              <h3 className="mb-3 text-xs font-semibold">Target platforms</h3>

              <div className="flex flex-wrap gap-2">
                {post.platformContents.length > 0 ? (
                  post.platformContents.map((content) => (
                    <PlatformBadge
                      key={content.platform}
                      platform={content.platform}
                    />
                  ))
                ) : (
                  <p className="text-xs text-subtle">No platforms selected.</p>
                )}
              </div>
            </div>
          </section>

          <section className="space-y-4">
            <SectionTitle>Platform content</SectionTitle>

            {post.platformContents.length === 0 ? (
              <EmptyState
                title="No platform content."
                description="This post does not have platform-specific content yet."
              />
            ) : (
              post.platformContents.map((content) => (
                <article
                  key={content.platform}
                  className="panel min-w-0 space-y-5"
                >
                  <PlatformBadge platform={content.platform} />

                  <div className="space-y-2">
                    <h3 className="text-xs font-semibold text-muted-foreground">
                      Title
                    </h3>

                    <p className="wrap-break-word text-sm font-semibold">
                      {content.title || "No title provided."}
                    </p>
                  </div>

                  <div className="space-y-2">
                    <h3 className="text-xs font-semibold text-muted-foreground">
                      Content
                    </h3>

                    <p className="whitespace-pre-wrap wrap-break-word text-sm leading-7">
                      {content.body || "No content provided."}
                    </p>
                  </div>

                  <div className="space-y-2">
                    <h3 className="text-xs font-semibold text-muted-foreground">
                      Tags
                    </h3>

                    {content.tags.length > 0 ? (
                      <div className="flex flex-wrap gap-2">
                        {content.tags.map((tag, index) => (
                          <span
                            key={`${tag}:${index}`}
                            className="max-w-full break-all rounded-md border border-border bg-muted px-2 py-1 text-xs"
                          >
                            {tag.startsWith("#") ? tag : `#${tag}`}
                          </span>
                        ))}
                      </div>
                    ) : (
                      <p className="text-xs text-subtle">No tags.</p>
                    )}
                  </div>

                  <div className="space-y-2">
                    <h3 className="text-xs font-semibold text-muted-foreground">
                      Call to action
                    </h3>

                    <p className="whitespace-pre-wrap wrap-break-word text-sm">
                      {content.callToAction || "No call to action."}
                    </p>
                  </div>
                </article>
              ))
            )}
          </section>

          <section className="space-y-4">
            <SectionTitle>Media</SectionTitle>

            {post.mediaAssetId ? (
              <PostMedia
                key={`${post.workspaceId}:${post.mediaAssetId}`}
                workspaceId={post.workspaceId}
                mediaId={post.mediaAssetId}
                sessionKey={sessionKey}
              />
            ) : (
              <EmptyState
                title="No media attached."
                description="This post does not have an attached media file."
              />
            )}
          </section>
        </div>

        <aside className="min-w-0 space-y-7">
          <section className="panel">
            <SectionTitle>Details</SectionTitle>

            <dl className="facts">
              <div>
                <dt>Post ID</dt>

                <dd className="break-all">{post.id}</dd>
              </div>

              <div>
                <dt>Workspace</dt>

                <dd className="wrap-break-word">{workspaceName}</dd>
              </div>

              <div>
                <dt>Created</dt>

                <dd>{formatPostDate(post.createdAtUtc)}</dd>
              </div>

              <div>
                <dt>Last updated</dt>

                <dd>{formatPostDate(post.updatedAtUtc)}</dd>
              </div>

              <div>
                <dt>Status</dt>

                <dd>
                  <StatusBadge status={post.workflowStatus} />
                </dd>
              </div>

              <div>
                <dt>Version</dt>

                <dd>{post.version}</dd>
              </div>
            </dl>

            <p className="mt-4 text-xs text-subtle">
              Times shown in your local timezone.
            </p>
          </section>
        </aside>
      </div>
    </>
  );
}

function PostMedia({
  workspaceId,
  mediaId,
  sessionKey,
}: {
  workspaceId: string;
  mediaId: string;
  sessionKey: object;
}) {
  const [expanded, setExpanded] = useState(true);

  if (!expanded) {
    return (
      <Button variant="outline" onClick={() => setExpanded(true)}>
        Show media details
      </Button>
    );
  }

  return (
    <div className="panel">
      <MediaDetails
        workspaceId={workspaceId}
        mediaId={mediaId}
        sessionKey={sessionKey}
        canDelete={false}
        busy={false}
        onDelete={() => {}}
        onClose={() => setExpanded(false)}
      />
    </div>
  );
}
