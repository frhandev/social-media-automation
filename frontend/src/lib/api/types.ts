export interface ProblemDetails {
  type?: string;
  title?: string;
  status?: number;
  detail?: string;
  instance?: string;
  code?: string;
  traceId?: string;
  errors?: Record<string, string[]>;
}

export function isRecord(value: unknown): value is Record<string, unknown> {
  return typeof value === "object" && value !== null && !Array.isArray(value);
}

export function parseProblemDetails(
  value: unknown,
): ProblemDetails | undefined {
  if (!isRecord(value)) return undefined;

  const problem: ProblemDetails = {};

  const fields = [
    "type",
    "title",
    "detail",
    "instance",
    "code",
    "traceId",
  ] as const;

  for (const field of fields) {
    const fieldValue = value[field];

    if (typeof fieldValue === "string") {
      problem[field] = fieldValue;
    }
  }

  if (typeof value.status === "number" && Number.isInteger(value.status)) {
    problem.status = value.status;
  }

  if (isRecord(value.errors)) {
    problem.errors = Object.fromEntries(
      Object.entries(value.errors).flatMap(([field, messages]) =>
        Array.isArray(messages) &&
        messages.every((message) => typeof message === "string")
          ? [[field, messages as string[]]]
          : [],
      ),
    );
  }

  return problem;
}
