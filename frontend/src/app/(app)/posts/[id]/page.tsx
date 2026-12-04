import { requireSession } from "@/lib/server/require-session";
import PostDetails from "@/components/Posts/PostDetails";

export default async function Post({
  params,
}: {
  params: Promise<{ id: string }>;
}) {
  await requireSession();
  const { id } = await params;
  return <PostDetails id={id} />;
}