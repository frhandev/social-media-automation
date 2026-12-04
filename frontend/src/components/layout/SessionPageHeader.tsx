"use client";
import type { ReactNode } from "react";
import { useAuth } from "@/context/AuthContext";
import { PageHeader } from "./PageHeader";

export default function SessionPageHeader({ action }: { action?: ReactNode }) {
  const { session } = useAuth();
  const title =
    session.status === "authenticated"
      ? `Welcome, ${session.user.fullName}.`
      : "Welcome.";
  return (
    <PageHeader
      eyebrow="Overview"
      title={title}
      description="Explore your content and sample publishing activity."
      action={action}
    />
  );
}
