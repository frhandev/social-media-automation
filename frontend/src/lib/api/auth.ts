import { ApiError } from "./ApiError";
import { apiClient } from "./client";
import { getCsrfToken } from "./csrf";

import {
  parseAcknowledgment,
  parseUserResponse,
  type RegisterRequest,
  type LoginRequest,
  type UserResponse,
  type ForgotPasswordRequest,
  type ForgotPasswordResponse,
  type ResetPasswordRequest,
  type ConfirmEmailRequest,
  type ResendConfirmationRequest,
  type ResendConfirmationResponse,
} from "./auth-types";

export type {
  RegisterRequest,
  LoginRequest,
  UserResponse,
  ForgotPasswordRequest,
  ForgotPasswordResponse,
  ResetPasswordRequest,
  ConfirmEmailRequest,
  ResendConfirmationRequest,
  ResendConfirmationResponse,
} from "./auth-types";

async function postAuth<T>(
  endpoint: string,
  expectedStatus: number,
  body?: object,
  signal?: AbortSignal,
): Promise<T> {
  const csrfToken = await getCsrfToken(signal);

  signal?.throwIfAborted();

  const headers: Record<string, string> = {
    "X-CSRF-TOKEN": csrfToken,
  };

  if (body !== undefined) {
    headers["Content-Type"] = "application/json";
  }

  return apiClient<T>(
    endpoint,
    {
      method: "POST",
      headers,
      signal,
      body: body === undefined ? undefined : JSON.stringify(body),
    },
    expectedStatus,
  );
}

// Register

export async function register(
  request: RegisterRequest,
  signal?: AbortSignal,
): Promise<UserResponse> {
  const { fullName, email, password } = request;

  const response = await postAuth<unknown>(
    "/auth/register",
    201,
    { fullName, email, password },
    signal,
  );

  return parseUserResponse(response, 201);
}

// Login

export async function login(
  request: LoginRequest,
  signal?: AbortSignal,
): Promise<UserResponse> {
  const { email, password } = request;

  const response = await postAuth<unknown>(
    "/auth/login",
    200,
    { email, password },
    signal,
  );

  return parseUserResponse(response, 200);
}

// Current User

export async function getCurrentUser(
  signal?: AbortSignal,
): Promise<UserResponse | null> {
  try {
    const response = await apiClient<unknown>("/auth/me", { signal }, 200);

    return parseUserResponse(response, 200);
  } catch (error) {
    if (error instanceof ApiError && error.status === 401) {
      return null;
    }

    throw error;
  }
}

// Logout

export function logout(signal?: AbortSignal): Promise<void> {
  return postAuth<void>("/auth/logout", 204, undefined, signal);
}

// Forgot Password

export async function forgotPassword(
  request: ForgotPasswordRequest,
  signal?: AbortSignal,
): Promise<ForgotPasswordResponse> {
  const response = await postAuth<unknown>(
    "/auth/forgot-password",
    202,
    { email: request.email },
    signal,
  );

  return parseAcknowledgment(response);
}

// Reset Password

export function resetPassword(
  request: ResetPasswordRequest,
  signal?: AbortSignal,
): Promise<void> {
  const { email, resetToken, newPassword } = request;

  return postAuth<void>(
    "/auth/reset-password",
    204,
    { email, resetToken, newPassword },
    signal,
  );
}

// Confirm Email

export function confirmEmail(
  request: ConfirmEmailRequest,
  signal?: AbortSignal,
): Promise<void> {
  const { userId, confirmationToken } = request;

  return postAuth<void>(
    "/auth/confirm-email",
    204,
    { userId, confirmationToken },
    signal,
  );
}

// Resend Confirmation

export async function resendConfirmation(
  request: ResendConfirmationRequest,
  signal?: AbortSignal,
): Promise<ResendConfirmationResponse> {
  const response = await postAuth<unknown>(
    "/auth/resend-confirmation",
    202,
    { email: request.email },
    signal,
  );

  return parseAcknowledgment(response);
}
