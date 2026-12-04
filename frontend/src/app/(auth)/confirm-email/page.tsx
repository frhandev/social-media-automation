import type { Metadata } from "next";
import ConfirmEmailForm from "@/components/Auth/ConfirmEmailForm";

export const metadata: Metadata = {
  title: "Confirm Email | SocialFlow AI",
  description: "Confirm your SocialFlow AI email address.",
  referrer: "no-referrer",
  robots: { index: false, follow: false },
};

export default function ConfirmEmailPage() {
  return <ConfirmEmailForm />;
}
