"use client";

import { useEffect, useState } from "react";

import {
  consumeRecoveryLink,
  type RecoveryKind,
  type RecoveryLinkResult,
} from "@/lib/auth-recovery";

type Snapshot = {
  revision: number;
  result: RecoveryLinkResult;
};

export function useRecoveryLink(kind: RecoveryKind) {
  const [snapshot, setSnapshot] = useState<Snapshot>({
    revision: 0,
    result: { status: "loading" },
  });

  useEffect(() => {
    function readLink() {
      const result = consumeRecoveryLink(kind, window.location, window.history);

      setSnapshot((previous) => ({
        revision: previous.revision + 1,
        result,
      }));
    }

    const timer = window.setTimeout(readLink, 0);

    function onHashChange() {
      window.clearTimeout(timer);

      readLink();
    }

    window.addEventListener("hashchange", onHashChange);

    return () => {
      window.clearTimeout(timer);

      window.removeEventListener("hashchange", onHashChange);
    };
  }, [kind]);

  function forget(revision: number) {
    setSnapshot((previous) =>
      previous.revision === revision
        ? {
            ...previous,
            result: { status: "cleared" },
          }
        : previous,
    );
  }

  return {
    snapshot,
    forget,
  };
}
