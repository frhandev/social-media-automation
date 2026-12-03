import { apiClient } from "./client";
import { getCsrfToken } from "./csrf";

export type ForgotPasswordRequest = {
  email: string;
};

export type ForgotPasswordResponse = {
  message: string;
};

export type ResetPasswordRequest = {
  email: string;
  resetToken: string;
  newPassword: string;
};

export async function logout(): Promise<void> {
  const csrfToken = await getCsrfToken();

  await apiClient<void>("/auth/logout", {
    method: "POST",
    headers: {
      "X-CSRF-TOKEN": csrfToken,
    },
  });
}

export async function forgotPassword(
  request: ForgotPasswordRequest,
): Promise<ForgotPasswordResponse> {
  const csrfToken = await getCsrfToken();

  return apiClient<ForgotPasswordResponse>("/auth/forgot-password", {
    method: "POST",
    headers: {
      "Content-Type": "application/json",
      "X-CSRF-TOKEN": csrfToken,
    },
    body: JSON.stringify(request),
  });
}

export async function resetPassword(
  request: ResetPasswordRequest,
): Promise<void> {
  const csrfToken = await getCsrfToken();

  await apiClient<void>("/auth/reset-password", {
    method: "POST",
    headers: {
      "Content-Type": "application/json",
      "X-CSRF-TOKEN": csrfToken,
    },
    body: JSON.stringify(request),
  });
}
