import { requireSession } from "@/lib/server/require-session";
import SettingsPage from "@/components/Settings/SettingsPage";

export default async function Settings() {
  await requireSession();
  return <SettingsPage />;
}