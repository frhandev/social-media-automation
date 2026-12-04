import { requireSession } from "@/lib/server/require-session";
import MediaLibrary from "@/components/Media/media-library";
export default async function Media() {
  await requireSession();
  return <MediaLibrary />;
}
