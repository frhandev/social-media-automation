import type { Metadata } from "next";
import RecoveryEmailForm from "@/components/Auth/RecoveryEmailForm";

export const metadata: Metadata = {
  title: "Resend Confirmation | SocialFlow AI",
  description: "Request new email confirmation instructions.",
  robots: { index: false, follow: false },
};

export default function ResendConfirmationPage() {
  return <RecoveryEmailForm mode="resend" />;
}
