import type { Metadata } from "next";
import Link from "next/link";
import { LockKeyhole } from "lucide-react";

import { Button } from "@/components/ui/button";

export const metadata: Metadata = {
  title: "Access Unavailable | SocialFlow AI",
  robots: { index: false, follow: false },
};

export default function SessionUnavailablePage() {
  return (
    <main className="flex min-h-dvh items-center justify-center bg-background px-5 py-10">
      <section
        className="w-full max-w-md rounded-lg border border-border bg-card p-6 sm:p-8"
        aria-labelledby="unavailable-title"
      >
        <LockKeyhole className="mb-4 size-6 text-brand-2" aria-hidden="true" />

        <p className="eyebrow">ACCOUNT ACCESS</p>

        <h1
          id="unavailable-title"
          className="mt-3 font-display text-3xl font-bold"
        >
          Access unavailable.
        </h1>

        <p
          role="alert"
          className="mt-3 text-sm leading-7 text-muted-foreground"
        >
          We could not verify your session or workspace access. Check your
          connection and try again.
        </p>

        <div className="mt-6 space-y-3">
          <form action="/dashboard" method="get">
            <Button type="submit" variant="brutal" className="w-full">
              Retry workspace access
            </Button>
          </form>

          <Button asChild variant="outline" className="w-full">
            <Link href="/login">Go to sign in</Link>
          </Button>
        </div>
      </section>
    </main>
  );
}
