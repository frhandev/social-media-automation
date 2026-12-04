import { requireSession } from "@/lib/server/require-session";
import PublishingPage from "@/components/Publishing/PublishingPage";

export default async function Publishing() {
  await requireSession();
  return <PublishingPage />;
}
