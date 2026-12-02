import { apiClient } from "./client";
import { getCsrfToken } from "./csrf";

export async function logout(): Promise<void> {
  const csrfToken = await getCsrfToken();

  await apiClient<void>("/auth/logout", {
    method: "POST",
    headers: {
      "X-CSRF-TOKEN": csrfToken,
    },
  });
}
