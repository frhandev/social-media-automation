import { requireSession } from "@/lib/server/require-session";

import CreateDraftForm from "@/components/Posts/create/CreateDraftForm";

export default async function CreatePostPage() {
  await requireSession();

  return <CreateDraftForm />;
}
