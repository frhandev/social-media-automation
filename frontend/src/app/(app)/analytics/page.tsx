import { requireSession } from "@/lib/server/require-session";
import AnalyticsPage from "@/components/Analytics/AnalyticsPage";
import { getIstanbulTodayKey } from "@/lib/calendar";

export const dynamic = "force-dynamic";

export default async function Analytics() {
  await requireSession();
  const todayKey = getIstanbulTodayKey();

  return <AnalyticsPage todayKey={todayKey} />;
}
