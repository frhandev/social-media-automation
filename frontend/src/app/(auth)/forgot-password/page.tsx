import type { Metadata } from "next";
import ForgotPasswordForm from "@/components/Auth/ForgotPasswordForm";

export const metadata: Metadata = {
  title: "Forgot Password | SocialFlow AI",
  description: "Request password recovery instructions.",
  robots: { index: false, follow: false },
};

export default function ForgotPasswordPage() {
  return <ForgotPasswordForm />;
}
