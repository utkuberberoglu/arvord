import { t } from "../i18n.js";
import { allMark, arrow, BOX_H, BOX_W, placeBoxes, type Point, startMark } from "../status-flow-geometry.js";

// <bpm-status-flow> - a ticket workflow drawn as in Jira (owner, 2026-12-10, his picture; README "To do" 6 A): a start
// circle and "Create" into the start status, each status a small rounded box in its category's colour, each move an arrow
// with its name on it (a pair both ways bows apart), a move "from any status" an ALL tag into its status. The boxes sit
// where the owner put them (places; the others laid out by themselves, status-flow-geometry.ts). It only draws and says
// what was done (editable): a box dragged - or moved with the arrow keys - "status-moved" { statusId, x, y }; a box's
// handle dragged onto another "move-add" { from, to }; an arrow's end dropped on a box "move-retarget" { index, to }; an
// arrow or its words clicked "move-select" { index }, right-clicked "move-menu" { index, x, y }; a box right-clicked
// "status-menu" { statusId, x, y }. A move is known by its place in the list (index).

export interface StatusFlowData {
  statuses: { id: string; name: string; category: string }[];
  initial: string;
  moves: { from: string | null; to: string; name: string; limited?: boolean }[];
  places: ReadonlyMap<string, Point>;
}

const SVG_NS = "http://www.w3.org/2000/svg";
const MARGIN = 40;
const MAX_NAME = 20;
const MAX_LABEL = 24;
const STEP = 10; // an arrow key moves a box this far (Shift: five times)

export class StatusFlow extends HTMLElement {
  #data: StatusFlowData | null = null;
  #at = new Map<string, Point>(); // where each box is drawn now
  #dragged = false; // a drag just ended: the click that follows it is not a click
  #wired = false;

  set data(value: StatusFlowData) {
    this.#data = value;
    this.#at = placeBoxes(value.statuses.map((s) => s.id), value.initial, value.moves, value.places);
    this.draw();
  }

  /** Every box's place as drawn now (the placed ones and the ones laid out by themselves). */
  get places(): Map<string, Point> {
    return new Map(this.#at);
  }

  get editable(): boolean {
    return this.hasAttribute("editable");
  }

  connectedCallback(): void {
    if (this.#wired) {
      this.draw();
      return;
    }
    this.#wired = true;
    this.addEventListener("pointerdown", (event) => this.startDrag(event));
    this.addEventListener("click", (event) => {
      const move = this.#dragged ? null : moveOf(event.target);
      if (move !== null) this.announce("move-select", { index: move });
    });
    this.addEventListener("contextmenu", (event) => {
      if (!this.editable || !(event.target instanceof Element)) return;
      const move = moveOf(event.target);
      const box = event.target.closest<SVGGElement>("[data-status]");
      if (move === null && box === null) return;
      event.preventDefault();
      const at = { x: event.clientX, y: event.clientY };
      if (move !== null) this.announce("move-menu", { index: move, ...at });
      else this.announce("status-menu", { statusId: box!.dataset["status"], ...at });
    });
    // A focused box moves with the arrow keys (the keyboard's way to place it).
    this.addEventListener("keydown", (event) => {
      const box = event.target instanceof Element ? event.target.closest<SVGGElement>("[data-status]") : null;
      const id = box?.dataset["status"];
      const delta = { ArrowLeft: [-1, 0], ArrowRight: [1, 0], ArrowUp: [0, -1], ArrowDown: [0, 1] }[event.key];
      if (!this.editable || id === undefined || delta === undefined) return;
      event.preventDefault();
      const step = event.shiftKey ? STEP * 5 : STEP;
      const at = this.#at.get(id)!;
      this.#at.set(id, { x: at.x + delta[0]! * step, y: at.y + delta[1]! * step });
      this.draw();
      this.querySelector<SVGGElement>(`[data-status="${CSS.escape(id)}"]`)?.focus();
      this.announce("status-moved", { statusId: id, ...this.#at.get(id)! });
    });
    this.draw();
  }

  private announce(name: string, detail: Record<string, unknown>): void {
    this.dispatchEvent(new CustomEvent(name, { detail, bubbles: true }));
  }

  // A box dragged moves it; its handle dragged makes a move to the box it is dropped on; an arrow's end dragged leads it there.
  private startDrag(event: PointerEvent): void {
    const svg = this.querySelector("svg");
    if (!this.editable || event.button !== 0 || svg === null || !(event.target instanceof Element)) return;
    const connect = event.target.closest<SVGElement>("[data-connect]");
    const end = event.target.closest<SVGElement>("[data-move-end]");
    const box = event.target.closest<SVGGElement>("[data-status]");
    if (connect === null && end === null && box === null) return;
    event.preventDefault();
    const start = svgPoint(svg, event);
    const boxId = box?.dataset["status"] ?? "";
    const origin = this.#at.get(boxId);
    let moved = false;
    let line: SVGPathElement | null = null;
    let over: SVGGElement | null = null;

    const targetAt = (e: PointerEvent): SVGGElement | null =>
      document.elementFromPoint(e.clientX, e.clientY)?.closest<SVGGElement>("bpm-status-flow [data-status]") ?? null;
    const move = (e: PointerEvent): void => {
      if (!moved && Math.hypot(e.clientX - event.clientX, e.clientY - event.clientY) < 4) return;
      moved = true;
      const current = this.querySelector("svg")!;
      const at = svgPoint(current, e);
      if (connect === null && end === null && origin !== undefined) {
        this.#at.set(boxId, { x: Math.round(origin.x + at.x - start.x), y: Math.round(origin.y + at.y - start.y) });
        this.draw();
        return;
      }
      if (line === null || !current.contains(line)) {
        line = svgElement("path", { class: "status-drag", "marker-end": "url(#status-arrow)" });
        current.append(line);
      }
      line.setAttribute("d", `M ${start.x} ${start.y} L ${at.x} ${at.y}`);
      const next = targetAt(e);
      if (next !== over) {
        over?.classList.remove("is-drop-target");
        next?.classList.add("is-drop-target");
        over = next;
      }
    };
    const up = (e: PointerEvent): void => {
      window.removeEventListener("pointermove", move);
      window.removeEventListener("pointerup", up);
      if (!moved) return; // a click: it does its own work
      this.#dragged = true;
      setTimeout(() => (this.#dragged = false));
      line?.remove();
      over?.classList.remove("is-drop-target");
      if (connect === null && end === null) {
        this.announce("status-moved", { statusId: boxId, ...this.#at.get(boxId)! });
        return;
      }
      const to = targetAt(e)?.dataset["status"];
      if (to === undefined) return;
      if (connect !== null) this.announce("move-add", { from: connect.dataset["connect"], to });
      else this.announce("move-retarget", { index: Number(end!.dataset["moveEnd"]), to });
    };
    window.addEventListener("pointermove", move);
    window.addEventListener("pointerup", up);
  }

  private draw(): void {
    const data = this.#data;
    if (data === null || !this.isConnected) return;
    const svg = svgElement("svg", { role: "img", "aria-label": t("statusFlow.label") });
    svg.append(defs());
    const points: Point[] = [];
    const edges = svgElement("g", { class: "status-edges" });
    const words = svgElement("g", { class: "status-words" });

    // The start circle and "Create".
    const initial = this.#at.get(data.initial);
    if (initial) {
      const mark = startMark(initial);
      edges.append(svgElement("path", { class: "status-edge is-start", d: mark.arrow.d, "marker-end": "url(#status-arrow)" }));
      svg.append(svgElement("circle", { class: "status-start", cx: String(mark.circle.x), cy: String(mark.circle.y), r: "12" }));
      words.append(label(t("statusFlow.create"), mark.arrow.label, null, false));
      points.push({ x: mark.circle.x - 14, y: mark.circle.y - 14 });
    }

    data.moves.forEach((move, index) => {
      const to = this.#at.get(move.to);
      const text = move.limited ? `${move.name} 🔒` : move.name;
      if (to === undefined) return;
      if (move.from === null) {
        // From any status: an ALL tag into the box, the move's name beside it.
        const mark = allMark(to);
        edges.append(svgElement("path", { class: "status-edge", d: mark.arrow.d, "marker-end": "url(#status-arrow)" }));
        const tag = svgElement("g", { class: "status-all", transform: `translate(${mark.tag.x} ${mark.tag.y})`, "data-move": String(index) });
        tag.append(svgElement("rect", { x: "-18", y: "-9", width: "36", height: "18", rx: "9" }));
        const all = svgElement("text", { x: "0", y: "0" });
        all.textContent = t("statusFlow.all");
        tag.append(all, title(text));
        words.append(tag, label(text, { x: mark.tag.x + 26, y: mark.tag.y }, index, true));
        points.push({ x: mark.tag.x - 20, y: mark.tag.y - 12 });
        return;
      }
      const from = this.#at.get(move.from);
      if (from === undefined) return;
      const paired = data.moves.some((m) => m.from === move.to && m.to === move.from);
      const line = arrow(from, to, paired);
      edges.append(
        svgElement("path", { class: "status-edge", d: line.d, "marker-end": "url(#status-arrow)" }),
        svgElement("path", { class: "status-edge-hit", d: line.d, "data-move": String(index) }),
      );
      words.append(label(text, line.label, index, false));
      if (this.editable) {
        const handle = svgElement("circle", { class: "status-end", cx: String(line.end.x), cy: String(line.end.y), r: "6", "data-move-end": String(index) });
        handle.append(title(t("statusFlow.dragEnd")));
        words.append(handle);
      }
      points.push(line.label);
    });

    const boxes = svgElement("g", { class: "status-boxes" });
    for (const status of data.statuses) {
      const at = this.#at.get(status.id);
      if (at === undefined) continue;
      const box = svgElement("g", {
        class: `status-box${status.id === data.initial ? " is-start" : ""}`,
        transform: `translate(${at.x} ${at.y})`,
        "data-status": status.id,
        "data-category": status.category,
        tabindex: "0",
        "aria-label": status.name,
      });
      box.append(svgElement("rect", { width: String(BOX_W), height: String(BOX_H), rx: "12" }));
      const name = svgElement("text", { x: String(BOX_W / 2), y: String(BOX_H / 2) });
      name.textContent = cut(status.name, MAX_NAME);
      box.append(name, title(this.editable ? `${status.name} · ${t("statusFlow.dragBox")}` : status.name));
      if (this.editable) {
        // The handle: dragged onto another box it makes a move there.
        const connect = svgElement("circle", { class: "status-connect", cx: String(BOX_W), cy: String(BOX_H / 2), r: "7", "data-connect": status.id });
        connect.append(title(t("statusFlow.connect")));
        box.append(connect);
      }
      boxes.append(box);
      points.push(at, { x: at.x + BOX_W + 8, y: at.y + BOX_H });
    }
    svg.append(edges, boxes, words);

    // As big as what is drawn, with a margin; drawn at its natural size (the box around it scrolls).
    const xs = points.map((p) => p.x);
    const ys = points.map((p) => p.y);
    const left = Math.min(0, ...xs) - MARGIN;
    const top = Math.min(0, ...ys) - MARGIN;
    const width = Math.max(...xs, 0) + MARGIN - left + 60; // a label may run past its point
    const height = Math.max(...ys, 0) + MARGIN - top;
    svg.setAttribute("viewBox", `${left} ${top} ${width} ${height}`);
    svg.setAttribute("width", String(width));
    svg.setAttribute("height", String(height));
    this.replaceChildren(svg);
  }
}

// A move's words on its arrow, over a light ground so the line behind them does not cross them.
function label(text: string, at: Point, index: number | null, besideTag: boolean): SVGGElement {
  const shown = cut(text, MAX_LABEL);
  const width = Math.round(shown.length * 6.6) + 12;
  const group = svgElement("g", { class: "status-label", transform: `translate(${at.x} ${at.y})` });
  if (index !== null) group.setAttribute("data-move", String(index));
  group.append(
    svgElement("rect", { x: String(besideTag ? 0 : -width / 2), y: "-10", width: String(width), height: "20", rx: "4" }),
    Object.assign(svgElement("text", { x: String(besideTag ? 6 : 0), y: "0", class: besideTag ? "is-left" : "" }), { textContent: shown }),
    title(text),
  );
  return group;
}

function moveOf(target: EventTarget | null): number | null {
  const at = target instanceof Element ? target.closest<SVGElement>("[data-move]") : null;
  return at === null ? null : Number(at.dataset["move"]);
}

function defs(): SVGDefsElement {
  const defs = svgElement("defs");
  const marker = svgElement("marker", { id: "status-arrow", viewBox: "0 0 10 10", refX: "9", refY: "5", markerWidth: "7", markerHeight: "7", orient: "auto-start-reverse" });
  marker.append(svgElement("path", { d: "M 0 1 L 9 5 L 0 9 z" }));
  defs.append(marker);
  return defs;
}

function title(text: string): SVGTitleElement {
  const element = svgElement("title");
  element.textContent = text;
  return element;
}

function cut(text: string, max: number): string {
  return text.length > max ? `${text.slice(0, max - 1)}…` : text;
}

// A pointer position in the drawing's own units (whatever its size on screen).
function svgPoint(svg: SVGSVGElement, event: PointerEvent): Point {
  const matrix = svg.getScreenCTM();
  if (matrix === null) return { x: 0, y: 0 };
  const point = new DOMPoint(event.clientX, event.clientY).matrixTransform(matrix.inverse());
  return { x: point.x, y: point.y };
}

function svgElement<K extends keyof SVGElementTagNameMap>(name: K, attributes: Record<string, string> = {}): SVGElementTagNameMap[K] {
  const element = document.createElementNS(SVG_NS, name);
  for (const [key, value] of Object.entries(attributes)) {
    if (value !== "") element.setAttribute(key, value);
  }
  return element;
}

customElements.define("bpm-status-flow", StatusFlow);

declare global {
  interface HTMLElementTagNameMap {
    "bpm-status-flow": StatusFlow;
  }
}
