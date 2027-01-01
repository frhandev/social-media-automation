import { requireSession } from "@/lib/server/require-session";

import CreatePostWizard from "@/components/Posts/create/CreatePostWizard";

export default async function CreatePostPage() {
  await requireSession();

  return <CreatePostWizard />;
}
