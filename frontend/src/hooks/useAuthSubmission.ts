"use client";

import { useEffect, useRef, useState } from "react";

import {
  AuthSubmissionGate,
  cooldownDeadline,
  describeAuthFailure,
  remainingSeconds,
  type AuthMode,
  type AuthFormFailure,
} from "@/lib/auth-form";

export function useAuthSubmission(mode: AuthMode) {
  const gate = useRef(new AuthSubmissionGate());

  const [pending, setPending] = useState(false);

  const [succeeded, setSucceeded] = useState(false);

  const [failure, setFailure] = useState<AuthFormFailure | null>(null);

  const [deadline, setDeadline] = useState(0);

  const [remaining, setRemaining] = useState(0);

  useEffect(() => {
    const current = gate.current;

    return () => current.cancel();
  }, []);

  useEffect(() => {
    if (deadline === 0) return;

    const timer = window.setInterval(() => {
      const seconds = remainingSeconds(deadline);

      setRemaining(seconds);

      if (seconds === 0) {
        window.clearInterval(timer);
      }
    }, 250);

    return () => window.clearInterval(timer);
  }, [deadline]);

  function clearFailure() {
    setFailure(null);
  }

  async function run<T>(
    action: (signal: AbortSignal) => Promise<T>,
    onSuccess: (result: T) => void,
  ) {
    const controller = gate.current.start();

    if (!controller) return;

    setPending(true);
    setFailure(null);

    let result: T;

    try {
      result = await action(controller.signal);
    } catch (error) {
      const nextFailure = describeAuthFailure(error, mode);

      const until =
        nextFailure.retryAfterSeconds === undefined
          ? 0
          : cooldownDeadline(nextFailure.retryAfterSeconds);

      if (!gate.current.finish(controller, false, until)) {
        return;
      }

      setFailure(nextFailure);
      setDeadline(until);
      setRemaining(remainingSeconds(until));
      setPending(false);

      return;
    }

    if (!gate.current.finish(controller, true)) {
      return;
    }

    setSucceeded(true);
    setPending(false);

    onSuccess(result);
  }

  return {
    pending,
    succeeded,
    failure,
    remaining,
    disabled: pending || succeeded || remaining > 0,

    clearFailure,
    run,
  };
}
