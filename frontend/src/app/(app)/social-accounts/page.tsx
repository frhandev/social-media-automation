import { requireSession } from "@/lib/server/require-session";
import SocialAccountsPage from "@/components/SocialAccounts/SocialAccountsPage";

export default async function SocialAccounts() {
  await requireSession();
  return <SocialAccountsPage />;
}
