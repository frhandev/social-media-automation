import { requireSession } from "@/lib/server/require-session";
import CalendarPage from "@/components/Calendar/CalendarPage";
import { getIstanbulTodayKey } from "@/lib/calendar";

export const dynamic = "force-dynamic";

export default async function Calendar() {
  await requireSession();
  const initialTodayKey = getIstanbulTodayKey();

  return <CalendarPage initialTodayKey={initialTodayKey} />;
}
