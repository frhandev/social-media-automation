import { ApiError } from "./ApiError";
import { isRecord } from "./types";

export type RegisterRequest = {
  fullName: string;
  email: string;
  password: string;
};

export type LoginRequest = {
  email: string;
  password: string;
};

export type UserResponse = {
  id: string;
  fullName: string;
  email: string;
  emailConfirmed: boolean;
};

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

export type ConfirmEmailRequest = {
  userId: string;
  confirmationToken: string;
};

export type ResendConfirmationRequest = {
  email: string;
};

export type ResendConfirmationResponse = {
  message: string;
};

export function parseUserResponse(
  value: unknown,
  status: number,
): UserResponse {
  if (
    !isRecord(value) ||
    typeof value.id !== "string" ||
    !/^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/i.test(
      value.id,
    ) ||
    typeof value.fullName !== "string" ||
    typeof value.email !== "string" ||
    typeof value.emailConfirmed !== "boolean"
  ) {
    throw new ApiError("Unexpected user response.", status);
  }

  return {
    id: value.id,
    fullName: value.fullName,
    email: value.email,
    emailConfirmed: value.emailConfirmed,
  };
}

export function parseAcknowledgment(value: unknown): { message: string } {
  if (
    !isRecord(value) ||
    typeof value.message !== "string" ||
    !value.message.trim()
  ) {
    throw new ApiError("Unexpected acknowledgment response.", 202);
  }

  return {
    message: value.message,
  };
}
