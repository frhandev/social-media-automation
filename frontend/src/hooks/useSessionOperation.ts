"use client";

import { useEffect, useRef } from "react";
import { useAuthStore } from "@/context/AuthContext";

export function useSessionOperation() {
  const authStore = useAuthStore();

  const mounted = useRef(false);

  useEffect(() => {
    mounted.current = true;

    return () => {
      mounted.current = false;
    };
  }, []);

  function begin() {
    const initial = authStore.getSnapshot();

    if (
      !mounted.current ||
      initial.session.status !== "authenticated" ||
      initial.action !== null
    ) {
      return null;
    }

    return function isCurrent() {
      const current = authStore.getSnapshot();

      return (
        mounted.current &&
        current.session === initial.session &&
        current.action === null
      );
    };
  }

  return { begin };
}
