import { requireSession } from "@/lib/server/require-session";
import { PostsPage } from "@/components/Posts/PostsPage";
export default async function PostsRoute() {
  await requireSession();
  return <PostsPage />;
}
