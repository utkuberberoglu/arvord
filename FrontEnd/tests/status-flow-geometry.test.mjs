// A ticket workflow drawn as in Jira (FrontEnd/CLAUDE.md "A ticket workflow drawn and edited", 2026-12-10): a box sits
// where the owner put it, else it is laid out by itself - columns by how many moves from the start, rows in the statuses'
// order, to the right of the boxes placed; an arrow leaves and enters a box on its border; a pair both ways bows apart, so
// the two arrows and their words do not lie on each other.
import { test } from "node:test";
import assert from "node:assert/strict";
import { allMark, arrow, BOX_H, BOX_W, exit, middle, placeBoxes, startMark } from "../js/status-flow-geometry.js";

const moves = [
  { from: "todo", to: "doing" },
  { from: "doing", to: "done" },
  { from: null, to: "done" },
];

test("boxes nobody placed are laid out by how far they are from the start", () => {
  const at = placeBoxes(["todo", "doing", "done", "lost"], "todo", moves, new Map());
  assert.ok(at.get("todo").x < at.get("doing").x && at.get("doing").x < at.get("done").x, "a column per move from the start");
  assert.equal(at.get("todo").y, 0);
  assert.ok(at.get("lost").x > at.get("done").x, "a status no move reaches goes after the farthest");
});

test("a placed box stays where it was put and the others go to its right", () => {
  const at = placeBoxes(["todo", "doing"], "todo", moves, new Map([["todo", { x: 500, y: 300 }]]));
  assert.deepEqual(at.get("todo"), { x: 500, y: 300 });
  assert.ok(at.get("doing").x >= 500 + BOX_W, "a box laid out by itself does not sit on a placed one");
});

test("an arrow leaves and enters its boxes on their borders, its words between them", () => {
  const from = { x: 0, y: 0 };
  const to = { x: 400, y: 0 };
  const line = arrow(from, to, false);
  assert.match(line.d, /^M 150 22 L 400 22$/);
  assert.deepEqual(line.end, { x: 400, y: BOX_H / 2 });
  assert.deepEqual(line.label, { x: 275, y: 22 });
  const out = exit(from, { x: 75, y: 500 }); // straight down
  assert.deepEqual(out, { x: 75, y: BOX_H });
  assert.deepEqual(middle(from), { x: BOX_W / 2, y: BOX_H / 2 });
});

test("a pair both ways bows to each side, so the two arrows and their words do not overlap", () => {
  const a = { x: 0, y: 0 };
  const b = { x: 400, y: 0 };
  const there = arrow(a, b, true);
  const back = arrow(b, a, true);
  assert.match(there.d, / Q /);
  assert.ok(Math.abs(there.label.y - back.label.y) > 20, "their words are apart");
  assert.ok(Math.sign(there.label.y - BOX_H / 2) !== Math.sign(back.label.y - BOX_H / 2), "one above, one below");
});

test("the start circle sits left of the start box and an ALL tag above its box, each with an arrow into the box", () => {
  const box = { x: 200, y: 100 };
  const start = startMark(box);
  assert.ok(start.circle.x < box.x);
  assert.deepEqual(start.arrow.end, { x: box.x, y: box.y + BOX_H / 2 });
  const all = allMark(box);
  assert.ok(all.tag.y < box.y);
  assert.deepEqual(all.arrow.end, { x: box.x + BOX_W / 2, y: box.y });
});
