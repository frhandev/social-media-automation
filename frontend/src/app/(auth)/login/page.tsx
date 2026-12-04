import type { Metadata } from "next";

import LoginForm from "@/components/Auth/LoginForm";

export const metadata: Metadata = {
  title: "Sign In | SocialFlow AI",
  description: "Sign in to your SocialFlow AI account.",
  robots: {
    index: false,
    follow: false,
  },
};

export default function LoginPage() {
  return <LoginForm />;
}
