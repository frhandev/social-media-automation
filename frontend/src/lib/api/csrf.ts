import { apiClient } from "./client";

type CsrfResponse = {
  csrfToken: string;
};

export async function getCsrfToken(): Promise<string> {
  const response = await apiClient<CsrfResponse>("/auth/csrf");

  return response.csrfToken;
}
