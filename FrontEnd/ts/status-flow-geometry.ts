// The geometry of a ticket workflow's drawing (2026-12-10, the owner's Jira picture; <bpm-status-flow> draws it): where the
// boxes sit - the owner's places, else laid out by themselves -, and each arrow's line, its words' spot and its end. Pure:
// no page, so the page tests check it.

/** A box's size, in the drawing's units (the places the backend keeps are its top-left corners). */
export const BOX_W = 150;
export const BOX_H = 44;
const GAP_X = 120; // between columns laid out by themselves
const GAP_Y = 64; // between rows
const BEND = 26; // how far a pair's two arrows (A → B and B → A) bow apart

export interface Point {
  x: number;
  y: number;
}

/** A move to draw: from a status (null: any status) to one; its place in the editor's list is its key. */
export interface FlowMove {
  from: string | null;
  to: string;
}

/**
 * Where each status's box sits: its place when it has one, else laid out by itself - columns by how many moves away from
 * the start status (moves from any status left out), each column's boxes under one another in the statuses' order, the
 * whole put to the right of the boxes already placed.
 */
export function placeBoxes(statuses: readonly string[], initial: string, moves: readonly FlowMove[],
  places: ReadonlyMap<string, Point>): Map<string, Point> {
  const placed = new Map<string, Point>();
  for (const id of statuses) {
    const at = places.get(id);
    if (at) placed.set(id, { x: at.x, y: at.y });
  }
  const free = statuses.filter((id) => !placed.has(id));
  if (free.length === 0) return placed;

  // Steps from the start, walking the moves (breadth first); one nothing reaches goes after the farthest.
  const step = new Map<string, number>([[initial, 0]]);
  const queue = [initial];
  while (queue.length > 0) {
    const at = queue.shift()!;
    for (const move of moves) {
      if (move.from === at && !step.has(move.to)) {
        step.set(move.to, step.get(at)! + 1);
        queue.push(move.to);
      }
    }
  }
  const farthest = Math.max(0, ...step.values());
  const column = (id: string): number => step.get(id) ?? farthest + 1;
  const left = placed.size === 0 ? 0 : Math.max(...[...placed.values()].map((p) => p.x)) + BOX_W + GAP_X;
  const rows = new Map<number, number>();
  for (const id of free) {
    const c = column(id);
    const row = rows.get(c) ?? 0;
    rows.set(c, row + 1);
    placed.set(id, { x: left + c * (BOX_W + GAP_X), y: row * (BOX_H + GAP_Y) });
  }
  return placed;
}

/** The box's middle. */
export function middle(box: Point): Point {
  return { x: box.x + BOX_W / 2, y: box.y + BOX_H / 2 };
}

/** Where a line from the box's middle toward a point leaves the box (on its border). */
export function exit(box: Point, toward: Point): Point {
  const c = middle(box);
  const dx = toward.x - c.x;
  const dy = toward.y - c.y;
  if (dx === 0 && dy === 0) return c;
  const scale = Math.min(dx === 0 ? Infinity : BOX_W / 2 / Math.abs(dx), dy === 0 ? Infinity : BOX_H / 2 / Math.abs(dy));
  return { x: c.x + dx * scale, y: c.y + dy * scale };
}

/** An arrow from one box to another: its path, where its words go, its end (the arrow's tip). */
export interface Arrow {
  d: string;
  label: Point;
  end: Point;
}

/**
 * The arrow between two boxes: straight from border to border; when the way back is drawn too (paired), both bow to
 * their own side, so neither covers the other nor its words.
 */
export function arrow(from: Point, to: Point, paired: boolean): Arrow {
  const a = middle(from);
  const b = middle(to);
  const length = Math.hypot(b.x - a.x, b.y - a.y) || 1;
  // The bow's pull: square to the line, on the arrow's own side (left of its direction).
  const bend = paired ? BEND : 0;
  const pull = { x: (a.y - b.y) / length * bend * 2, y: (b.x - a.x) / length * bend * 2 };
  const control = { x: (a.x + b.x) / 2 + pull.x, y: (a.y + b.y) / 2 + pull.y };
  const start = exit(from, paired ? control : b);
  const end = exit(to, paired ? control : a);
  if (!paired) {
    return { d: `M ${round(start.x)} ${round(start.y)} L ${round(end.x)} ${round(end.y)}`, label: { x: (start.x + end.x) / 2, y: (start.y + end.y) / 2 }, end };
  }
  // A quadratic curve; its middle (t = 0.5) carries the words.
  const label = { x: 0.25 * start.x + 0.5 * control.x + 0.25 * end.x, y: 0.25 * start.y + 0.5 * control.y + 0.25 * end.y };
  return { d: `M ${round(start.x)} ${round(start.y)} Q ${round(control.x)} ${round(control.y)} ${round(end.x)} ${round(end.y)}`, label, end };
}

/** The start circle: left of the start status's box, its arrow into the box's left side. */
export function startMark(initial: Point): { circle: Point; arrow: Arrow } {
  const circle = { x: initial.x - 70, y: initial.y + BOX_H / 2 };
  const end = { x: initial.x, y: initial.y + BOX_H / 2 };
  return { circle, arrow: { d: `M ${round(circle.x + 12)} ${round(circle.y)} L ${round(end.x)} ${round(end.y)}`, label: { x: (circle.x + 12 + end.x) / 2, y: end.y }, end } };
}

/** A "from any status" move: an ALL tag above its status's box, its short arrow down into the box. */
export function allMark(box: Point): { tag: Point; arrow: Arrow } {
  const tag = { x: box.x + BOX_W / 2, y: box.y - 36 };
  const end = { x: tag.x, y: box.y };
  return { tag, arrow: { d: `M ${round(tag.x)} ${round(tag.y + 9)} L ${round(end.x)} ${round(end.y)}`, label: { x: tag.x, y: tag.y }, end } };
}

function round(value: number): number {
  return Math.round(value * 10) / 10;
}
