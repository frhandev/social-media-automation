import test from "node:test";
import assert from "node:assert/strict";

import form from "../build/workspace-form-tests/lib/workspace-settings-form.js";

const {
  normalizeWorkspaceSettings,
  validateWorkspaceSettings,
  getWorkspaceSettingsChanges,
} = form;

const original = {
  name: "Original",
  timeZone: "Europe/Istanbul",
};

test("normalizes whitespace", () => {
  assert.deepEqual(
    normalizeWorkspaceSettings({
      name: " Original ",
      timeZone: " Europe/Istanbul ",
    }),
    original,
  );
});

test("accepts valid settings", () => {
  assert.deepEqual(validateWorkspaceSettings(original), {});
});

test("rejects empty names", () => {
  assert.ok(
    validateWorkspaceSettings({
      ...original,
      name: "   ",
    }).name,
  );
});

test("rejects names longer than 120 characters", () => {
  assert.ok(
    validateWorkspaceSettings({
      ...original,
      name: "a".repeat(121),
    }).name,
  );
});

test("rejects null characters", () => {
  assert.ok(
    validateWorkspaceSettings({
      ...original,
      name: "Test\0Name",
    }).name,
  );
});

test("rejects invalid time zones", () => {
  assert.ok(
    validateWorkspaceSettings({
      ...original,
      timeZone: "Invalid/TimeZone",
    }).timeZone,
  );
});

test("accepts UTC", () => {
  assert.deepEqual(
    validateWorkspaceSettings({
      ...original,
      timeZone: "UTC",
    }),
    {},
  );
});

test("returns changed name only", () => {
  assert.deepEqual(
    getWorkspaceSettingsChanges(original, {
      ...original,
      name: "Updated",
    }),
    { name: "Updated" },
  );
});

test("returns changed time zone only", () => {
  assert.deepEqual(
    getWorkspaceSettingsChanges(original, {
      ...original,
      timeZone: "Europe/London",
    }),
    { timeZone: "Europe/London" },
  );
});

test("does not send unchanged settings", () => {
  assert.deepEqual(
    getWorkspaceSettingsChanges(original, {
      name: " Original ",
      timeZone: "Europe/Istanbul",
    }),
    {},
  );
});
