import { requireSession } from "@/lib/server/require-session";

import CreatePostWizard from "@/components/Posts/create/CreatePostWizard";

export default async function EditPostPage({
  params,
}: {
  params: Promise<{ id: string }>;
}) {
  await requireSession();

  const { id } = await params;

  return <CreatePostWizard postId={id} />;
}
