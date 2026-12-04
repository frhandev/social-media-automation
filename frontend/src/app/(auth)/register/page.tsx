import type { Metadata } from "next";

import RegisterForm from "@/components/Auth/RegisterForm";

export const metadata: Metadata = {
  title: "Sign Up | SocialFlow AI",
  description: "Create your SocialFlow AI account.",
  robots: {
    index: false,
    follow: false,
  },
};

export default function RegisterPage() {
  return <RegisterForm />;
}
