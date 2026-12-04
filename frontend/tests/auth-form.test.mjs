import assert from "node:assert/strict";
import test from "node:test";

import validation from "../build/auth-form-tests/lib/auth-validation.js";
import form from "../build/auth-form-tests/lib/auth-form.js";
import errors from "../build/auth-form-tests/lib/api/ApiError.js";

const {
  validateEmail,
  validateFullName,
  validateLoginPassword,
  validateRegistrationPassword,
  validateConfirmPassword,
  validateLogin,
  validateRegister,
  hasValidationErrors,
} = validation;

const {
  describeAuthFailure,
  cooldownDeadline,
  remainingSeconds,
  AuthSubmissionGate,
} = form;

const { ApiError } = errors;

const password = "ExamplePass123!";

const registration = {
  fullName: "Alex Morgan",
  email: "alex@example.com",
  password,
  confirmPassword: password,
};

// ========================================
// 1. Email Validation
// ========================================

for (const [name, value, valid] of [
  ["trimmed valid email", " alex@example.com ", true],
  ["blank email", " ", false],
  ["malformed email", "alex.example.com", false],
  ["254 character email", "a".repeat(250) + "@b.c", true],
  ["255 character email", "a".repeat(251) + "@b.c", false],
]) {
  test(name, () => {
    assert.equal(!validateEmail(value), valid);
  });
}

// ========================================
// 2. Full Name Validation
// ========================================

for (const [name, value, valid] of [
  ["blank full name", "  ", false],
  ["120 character full name", "a".repeat(120), true],
  ["121 character full name", "a".repeat(121), false],
]) {
  test(name, () => {
    assert.equal(!validateFullName(value), valid);
  });
}

// ========================================
// 3. Login Password Validation
// ========================================

for (const [name, value, valid] of [
  ["login does not enforce registration complexity", "x", true],
  ["blank login password", " ", false],
  ["128 character login password", "a".repeat(128), true],
  ["129 character login password", "a".repeat(129), false],
]) {
  test(name, () => {
    assert.equal(!validateLoginPassword(value), valid);
  });
}

// ========================================
// 4. Registration Password Validation
// ========================================

for (const [name, value, valid] of [
  ["valid registration password", password, true],

  [
    "11 character registration password",
    "Aa1!" + "a".repeat(7),
    false,
  ],

  [
    "12 character registration password",
    "Aa1!" + "a".repeat(8),
    true,
  ],

  [
    "128 character registration password",
    "Aa1!" + "a".repeat(124),
    true,
  ],

  [
    "129 character registration password",
    "Aa1!" + "a".repeat(125),
    false,
  ],

  ["missing uppercase", "examplepass123!", false],
  ["missing lowercase", "EXAMPLEPASS123!", false],
  ["missing digit", "ExamplePassword!", false],
  ["missing non-alphanumeric", "ExamplePass1234", false],
]) {
  test(name, () => {
    assert.equal(
      !validateRegistrationPassword(value),
      valid,
    );
  });
}

// ========================================
// 5. Password Confirmation
// ========================================

test("confirmation must exactly match including spaces", () => {
  assert.equal(
    validateConfirmPassword(password, password),
    "",
  );

  assert.notEqual(
    validateConfirmPassword(password, password + " "),
    "",
  );

  assert.notEqual(
    validateConfirmPassword(password, ""),
    "",
  );
});

// ========================================
// 6. Combined Form Validation
// ========================================

test("valid registration and login have no errors", () => {
  assert.equal(
    hasValidationErrors(
      validateRegister(registration),
    ),
    false,
  );

  assert.equal(
    hasValidationErrors(
      validateLogin({
        email: registration.email,
        password: "x",
      }),
    ),
    false,
  );
});

test("invalid forms have validation errors", () => {
  assert.equal(
    hasValidationErrors(
      validateRegister({
        ...registration,
        confirmPassword: "different",
      }),
    ),
    true,
  );

  assert.equal(
    hasValidationErrors(
      validateLogin({
        email: "",
        password: "",
      }),
    ),
    true,
  );
});

// ========================================
// 7. API Error Mapping
// ========================================

test("400 field errors are mapped case-insensitively without raw diagnostic text", () => {
  const error = new ApiError("raw secret", 400, {
    errors: {
      FullName: ["raw secret"],
      EMAIL: ["raw secret"],
      password: ["raw secret"],
      registration: ["raw secret"],
      unknown: ["raw secret"],
    },
  });

  const result = describeAuthFailure(
    error,
    "register",
  );

  assert.deepEqual(
    Object.keys(result.fields).sort(),
    ["email", "fullName", "password"],
  );

  assert.doesNotMatch(
    JSON.stringify(result),
    /raw secret/,
  );

  assert.equal(
    describeAuthFailure(error, "login").fields.fullName,
    undefined,
  );
});

test("401 login has generic credential message", () => {
  const error = new ApiError("locked", 401);

  const result = describeAuthFailure(error, "login");

  assert.equal(
    result.message,
    "Invalid email or password.",
  );
});

test("409 duplicate registration maps to email", () => {
  const error = new ApiError("internal", 409, {
    code: "EMAIL_ALREADY_EXISTS",
  });

  assert.ok(
    describeAuthFailure(error, "register").fields.email,
  );

  assert.equal(
    describeAuthFailure(error, "login").fields.email,
    undefined,
  );
});

test("429 preserves Retry-After", () => {
  const error = new ApiError(
    "raw",
    429,
    undefined,
    43,
  );

  assert.equal(
    describeAuthFailure(error, "login").retryAfterSeconds,
    43,
  );
});

test("429 missing header uses local fallback", () => {
  const error = new ApiError("raw", 429);

  assert.equal(
    describeAuthFailure(error, "register").retryAfterSeconds,
    30,
  );
});

test("429 zero is not mistaken for missing header", () => {
  const error = new ApiError(
    "raw",
    429,
    undefined,
    0,
  );

  assert.equal(
    describeAuthFailure(error, "login").retryAfterSeconds,
    0,
  );
});

test("503, 403, network and unknown failures are safe and do not auto-retry", () => {
  const failures = [
    new ApiError("private", 503),
    new ApiError("private", 403),
    new ApiError("private", 0),
    new Error("private"),
  ];

  for (const error of failures) {
    const result = describeAuthFailure(
      error,
      "login",
    );

    assert.doesNotMatch(
      result.message,
      /private/,
    );

    assert.equal(
      result.retryAfterSeconds,
      undefined,
    );
  }
});

// ========================================
// 8. Cooldown Calculation
// ========================================

test("countdown uses absolute deadline and rounds up", () => {
  const deadline = cooldownDeadline(43, 1000);

  assert.equal(deadline, 44000);

  assert.equal(
    remainingSeconds(deadline, 1101),
    43,
  );

  assert.equal(
    remainingSeconds(deadline, 43001),
    1,
  );

  assert.equal(
    remainingSeconds(deadline, 44000),
    0,
  );

  assert.equal(
    remainingSeconds(deadline, 50000),
    0,
  );
});

test("extreme valid seconds do not overflow safe deadline", () => {
  assert.equal(
    cooldownDeadline(
      Number.MAX_SAFE_INTEGER,
      1000,
    ),
    Number.MAX_SAFE_INTEGER,
  );
});

// ========================================
// 9. Duplicate Submission Prevention
// ========================================

test("submission gate blocks duplicate clicks before rerender", () => {
  const gate = new AuthSubmissionGate();

  const first = gate.start(1000);

  assert.ok(first);

  assert.equal(
    gate.start(1000),
    null,
  );

  assert.equal(
    gate.finish(first, false),
    true,
  );

  assert.ok(
    gate.start(1001),
  );
});

test("submission gate blocks until deadline", () => {
  const gate = new AuthSubmissionGate();

  const first = gate.start(1000);

  assert.ok(first);

  assert.equal(
    gate.finish(first, false, 44000),
    true,
  );

  assert.equal(
    gate.start(43999),
    null,
  );

  assert.ok(
    gate.start(44000),
  );
});

test("successful submission is terminal for that mounted form", () => {
  const gate = new AuthSubmissionGate();

  const first = gate.start(1000);

  assert.ok(first);

  assert.equal(
    gate.finish(first, true),
    true,
  );

  assert.equal(
    gate.start(999999),
    null,
  );
});

// ========================================
// 10. Cancellation & Cleanup
// ========================================

test("cleanup aborts and rejects stale completion", () => {
  const gate = new AuthSubmissionGate();

  const first = gate.start(1000);

  assert.ok(first);

  gate.cancel();

  assert.equal(
    first.signal.aborted,
    true,
  );

  const second = gate.start(1001);

  assert.ok(second);

  assert.equal(
    gate.finish(first, true),
    false,
  );

  assert.equal(
    gate.finish(second, true),
    true,
  );
});