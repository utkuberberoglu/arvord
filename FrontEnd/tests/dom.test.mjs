// The screens' shared wording (BackEnd/CLAUDE.md "Process code": a timer's time in hours and minutes, the one text for it -
// "24h", "1h 30m"; "Scheduled starts": one phrase per schedule; "Versions": the process's state as both designers show it).
import { test } from "node:test";
import assert from "node:assert/strict";
import { durationText, schedulePhrase, designState, statusName, toLocalInput, fromLocalInput, listMoment } from "../js/dom.js";

test("a timer reads in hours and minutes, short and long", () => {
  assert.equal(durationText(24 * 60, true), "24h");
  assert.equal(durationText(90, true), "1h 30m");
  assert.equal(durationText(45, true), "45m");
  assert.equal(durationText(0, true), "0m");
  assert.equal(durationText(61), "1 hour 1 minute");
  assert.equal(durationText(150), "2 hours 30 minutes");
});

test("a scheduled start is one phrase: when, on whose behalf, which action", () => {
  const at = new Date(2026, 10, 2, 9, 0).toISOString(); // a Monday, 09:00 local
  assert.equal(schedulePhrase({ repeat: "Daily", startsAt: at, onBehalfOfName: "Gul Mudur", actionName: "Send" }), "Daily at 09:00 · as Gul Mudur · Send");
  assert.equal(schedulePhrase({ repeat: "Weekly", startsAt: at }), "Weekly · Monday at 09:00");
  assert.equal(schedulePhrase({ repeat: "Monthly", startsAt: at }), "Monthly · day 2 at 09:00");
});

test("a process's status reads as people say it", () => {
  assert.equal(statusName("Active"), "Active");
  assert.equal(statusName("Passive"), "Stopped");
  assert.equal(statusName("OnDesign"), "On design");
  assert.equal(statusName(null), "On design");
});

test("the designers say which version runs and that a newer one waits", () => {
  const live = designState({ status: "Active", currentVersion: "v2", latestVersion: "v3", hasUnversionedChanges: false });
  assert.match(live.text, /v2 active/);
  assert.match(live.text, /v3/);
  const draft = designState({ status: "OnDesign", currentVersion: null, latestVersion: null, hasUnversionedChanges: true });
  assert.match(draft.text, /On design/);
});

// A "Date & time" field (2026-11-28, hourly leave): kept in UTC, typed and shown in the person's own clock.
test("a moment goes into a date-and-time box in the person's own clock and comes back as the same moment", () => {
  const local = new Date(2026, 10, 28, 9, 30); // 28 Nov 2026, 09:30 in this computer's clock
  assert.equal(toLocalInput(local.toISOString()), "2026-11-28T09:30");
  assert.equal(fromLocalInput("2026-11-28T09:30"), local.toISOString().replace(/\.\d{3}Z$/, "Z"));
  assert.equal(fromLocalInput(toLocalInput("2026-11-28T06:30:00Z")), "2026-11-28T06:30:00Z");
});

// The flow page's step history (Sally, 2026-12-02): the day once, then only the time while the rows stay on that day.
test("a list's moment shows its day on the first row of a day and only its time under a row of the same day", () => {
  const first = new Date(2026, 11, 2, 14, 8).toISOString(); // 2 Dec 2026, 14:08 in this computer's clock
  const later = new Date(2026, 11, 2, 14, 11).toISOString();
  const nextDay = new Date(2026, 11, 3, 9, 5).toISOString();
  assert.equal(listMoment(first), "2 Dec 2026, 14:08");
  assert.equal(listMoment(first, null), "2 Dec 2026, 14:08");
  assert.equal(listMoment(later, first), "14:11");
  assert.equal(listMoment(nextDay, later), "3 Dec 2026, 09:05");
  assert.equal(listMoment(null, first), "—");
});

test("an empty or unreadable moment is no value", () => {
  assert.equal(toLocalInput(null), "");
  assert.equal(toLocalInput(""), "");
  assert.equal(toLocalInput("tomorrow"), "");
  assert.equal(fromLocalInput(""), null);
  assert.equal(fromLocalInput("tomorrow"), null);
});
