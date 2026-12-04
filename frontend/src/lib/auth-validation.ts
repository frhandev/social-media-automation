import type { LoginValues } from "../types/auth/LoginValues";
import type { RegisterValues } from "../types/auth/RegisterValues";

export type LoginErrors = Record<keyof LoginValues, string>;
export type RegisterErrors = Record<keyof RegisterValues, string>;

const EMAIL_PATTERN = /^[^\s@]+@[^\s@]+\.[^\s@]+$/;

export function validateEmail(email: string): string {
  const value = email.trim();

  if (!value) return "Email is required.";

  if (value.length > 254) return "Email must be at most 254 characters.";

  if (!EMAIL_PATTERN.test(value)) return "Enter a valid email address.";

  return "";
}

export function validateFullName(name: string): string {
  const value = name.trim();

  if (!value) return "Full name is required.";

  if (value.length > 120) return "Full name must be at most 120 characters.";

  return "";
}

export function validateLoginPassword(password: string): string {
  if (!password.trim()) return "Password is required.";

  if (password.length > 128) return "Password must be at most 128 characters.";

  return "";
}

export function validateRegistrationPassword(password: string): string {
  if (!password) return "Password is required.";

  if (password.length < 12 || password.length > 128) {
    return "Use 12–128 characters.";
  }

  if (
    !/[A-Z]/.test(password) ||
    !/[a-z]/.test(password) ||
    !/[0-9]/.test(password) ||
    !/[^A-Za-z0-9]/.test(password)
  ) {
    return "Include an uppercase letter, a lowercase letter, a digit and a non-alphanumeric character.";
  }

  return "";
}

export function validateConfirmPassword(
  password: string,
  confirmation: string,
): string {
  if (!confirmation) return "Confirm your password.";

  if (confirmation !== password) return "Passwords do not match.";

  return "";
}

export function validateLogin(values: LoginValues): LoginErrors {
  return {
    email: validateEmail(values.email),
    password: validateLoginPassword(values.password),
  };
}

export function validateRegister(values: RegisterValues): RegisterErrors {
  return {
    fullName: validateFullName(values.fullName),
    email: validateEmail(values.email),
    password: validateRegistrationPassword(values.password),
    confirmPassword: validateConfirmPassword(
      values.password,
      values.confirmPassword,
    ),
  };
}

export function hasValidationErrors(
  errors: LoginErrors | RegisterErrors,
): boolean {
  return Object.values(errors).some(Boolean);
}
