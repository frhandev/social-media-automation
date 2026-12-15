import assert from "node:assert/strict";
import test from "node:test";

import form from "../build/workspace-form-tests/lib/workspace-form.js";
import errors from "../build/workspace-form-tests/lib/api/ApiError.js";

const {
  createWorkspaceFormValues,
  validateWorkspaceName,
  validateWorkspaceTimeZone,
  validateWorkspaceForm,
  prepareWorkspaceRequest,
  describeWorkspaceFailure,
} = form;

const { ApiError } = errors;

// 01–08: Workspace name validation.

for (const [label, name, valid] of [
  ["empty", "", false],
  ["whitespace", "   ", false],
  ["one character", "A", true],
  ["120 characters", "A".repeat(120), true],
  ["121 characters", "A".repeat(121), false],
  ["raw length before trim", " " + "A".repeat(120), false],
  ["null character", "Test\0Workspace", false],
  ["Arabic name", "مساحة العمل", true],
]) {
  test(`name: ${label}`, () => {
    assert.equal(!validateWorkspaceName(name), valid);
  });
}

// 09–15: Time zone validation.

for (const [label, timeZone, valid] of [
  ["Istanbul", "Europe/Istanbul", true],
  ["UTC", "UTC", true],
  ["trimmed", "  Europe/Berlin  ", true],
  ["blank", "   ", false],
  ["Windows ID", "Turkey Standard Time", false],
  ["unknown option", "Invalid/Zone", false],
  ["over 64 characters", "A".repeat(65), false],
]) {
  test(`timezone: ${label}`, () => {
    assert.equal(!validateWorkspaceTimeZone(timeZone), valid);
  });
}

// 16–18: Initial values and DTO preparation.

test("form starts with independent default values", () => {
  const first = createWorkspaceFormValues();

  const second = createWorkspaceFormValues();

  assert.deepEqual(first, {
    name: "",
    timeZone: "Europe/Istanbul",
  });

  first.name = "Changed";

  assert.equal(second.name, "");
});

test("valid form is normalized and only contractual fields are sent", () => {
  const values = {
    name: "  Test Workspace  ",
    timeZone: "  Europe/Berlin  ",
    userId: "forged-user",
    role: "admin",
  };

  assert.deepEqual(validateWorkspaceForm(values), {});

  assert.deepEqual(prepareWorkspaceRequest(values), {
    valid: true,
    request: {
      name: "Test Workspace",
      timeZone: "Europe/Berlin",
    },
  });

  assert.equal(values.name, "  Test Workspace  ");
});

test("invalid form returns both errors and no request", () => {
  const result = prepareWorkspaceRequest({
    name: " ",
    timeZone: "",
  });

  assert.deepEqual(result, {
    valid: false,
    errors: {
      name: "Workspace name is required.",
      timeZone: "Select a time zone.",
    },
  });

  assert.equal("request" in result, false);
});

// 19–20: Server field error mapping.

test("400 maps known fields case-insensitively without raw messages", () => {
  const result = describeWorkspaceFailure(
    new ApiError("raw diagnostic", 400, {
      code: "VALIDATION_FAILED",
      errors: {
        Name: ["raw diagnostic"],
        TIMEZONE: ["raw diagnostic"],
        userId: ["raw diagnostic"],
      },
    }),
  );

  assert.equal(result.outcome, "rejected");

  assert.deepEqual(result.fields, {
    name: "Check your workspace name.",
    timeZone: "Select a supported time zone.",
  });

  assert.doesNotMatch(JSON.stringify(result), /raw diagnostic/);
});

test("400 with no usable field errors has a general message", () => {
  const result = describeWorkspaceFailure(
    new ApiError("raw", 400, {
      code: "BAD_REQUEST",
      errors: {
        name: [" "],
        request: ["raw"],
      },
    }),
  );

  assert.equal(result.outcome, "rejected");

  assert.deepEqual(result.fields, {});

  assert.match(result.message, /Refresh the page/);
});

// 21–23: Definitive HTTP rejection.

for (const [status, message] of [
  [401, /sign in again/],
  [403, /permission/],
  [429, /Too many requests/],
]) {
  test(`HTTP ${status} is mapped safely`, () => {
    const error = new ApiError(
      "raw",
      status,
      undefined,
      status === 429 ? 42 : undefined,
    );

    const result = describeWorkspaceFailure(error);

    assert.equal(result.outcome, "rejected");

    assert.deepEqual(result.fields, {});

    assert.match(result.message, message);

    assert.equal(result.retryAfterSeconds, status === 429 ? 42 : undefined);
  });
}

// 24–28: Uncertain mutation outcomes.

for (const [label, error] of [
  ["network failure", new ApiError("raw", 0)],
  ["server error", new ApiError("raw", 500)],
  ["invalid success response", new ApiError("raw", 201)],
  ["abort", new DOMException("raw", "AbortError")],
  ["unexpected error", new Error("raw")],
]) {
  test(`${label} does not promise that creation failed`, () => {
    const result = describeWorkspaceFailure(error);

    assert.equal(result.outcome, "unknown");

    assert.deepEqual(result.fields, {});

    assert.match(result.message, /before submitting again/);

    assert.doesNotMatch(JSON.stringify(result), /raw/);
  });
}
