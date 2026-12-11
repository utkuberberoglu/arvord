// <bpm-flow> draws a template's steps and transitions as an SVG graph, colored with the runtime
// state the backend computed. The component only lays the graph out (layers from Start) and
// draws; it never decides state. Assign `data` to render.
//
// Design (ux-BPM-2026-09-28, flow view): a step is a card tinted by its state with a state badge;
// its actions (Approve / Reject) are rows inside the card, each with a port on the card's right
// edge where its arrow starts (the "labeled handle" pattern of node editors), so a label never
// floats over the drawing. Arrows are orthogonal with rounded corners; an arrow that skips columns
// runs in a free lane below the cards instead of through them; a path back to the step it leaves
// (2026-12-01: the step opens again) loops over its own card's top into its left side, as any path
// enters a step. Taken paths are solid, the rest
// dashed and muted. Hovering (or focusing) a card opens a card with who it waits for; a step
// nobody can act on is marked on the card and says why (both computed by the backend).
//
// mode="design" (the designer; Creatio's look, 2026-10-29): cards are white with a strip in their kind's colour (the
// start orange, a task blue), ports come from the
// step's actions (an action without a path shows an empty port) and the element announces what was
// clicked - step-select, port-select, path-select, select-none (left click) and step-menu,
// port-menu (right click), port-drop (an action dragged onto a step, its own too) and path-drop (a path's end
// dragged onto a step, the one it leaves too); the code buttons step-code (a card's Pre-work / Post-work),
// action-code (an action tab's own ⚡) and path-code (a path's If) - with the
// Ids in event.detail. What a click means is the screen's business; this element only draws.
// `selected` (a step or path Id) is drawn highlighted. mode="pick" (choosing a step, e.g. the page
// designer's step picker): drawn as in design mode, but a click on a card only announces
// step-select - no paths to click, nothing to drag, no menus.
import type { FlowActionDto, FlowEdgeDto, FlowNodeDto, InstanceFlowDto } from "../api/types.js";
import { durationText, formatDate, schedulePhrase, textElement, timerPhrase } from "../dom.js";
import { t } from "../i18n.js";

const SVG_NS = "http://www.w3.org/2000/svg";
const NODE_W = 216;
const HEAD_H = 66; // badge, title and two lines
const PORT_H = 22; // one action row
const PORT_PAD = 6;
const PLAIN_H = 66; // a step without action rows
const TAB_W = 144; // designer: an action is a tab sticking out of the card's right edge - its label, then its code button
const TAB_H = 20;
const ACT_W = 24; // the action's own code button (2026-12-02): a bolt-only pill inside the tab, at its right end before the dot
const ACT_H = 16;
const ACT_END = 8; // from the button's right edge to the tab's tip (the dot)
const GAP_X = 134; // wide enough for the "If" buttons before the first turn (IF_CLEAR) and the lanes after it
const GAP_Y = 32;
const SELF_RISE = GAP_Y / 2; // a path back to its own step runs this far above the card (the middle of the gap)
const MARGIN = 24;
const LANE_GAP = 24;
const CORNER = 8;
const SPREAD = 10; // distance between parallel vertical segments in one gap
const MAX_TITLE = 24;
const MAX_SUB = 30;
const MAX_TAB = 15;
const END_HIT = 13; // grab radius of a path's end handle
// A path's condition button ("If", no bolt: it only decides), as tall as a step's code button; as wide as its word needs in the
// screens' language (28 for "If"; Turkish "Koşul" is wider) - i18n.ts has the words before this module runs.
const IF_W = Math.max(28, Math.ceil(t("flowDiagram.if").length * 6.5) + 12);
const CODE_ROW = 30; // designer: the card's code row (on enter / on exit), under its body
const CODE_H = 20; // one button in it
const CODE_PAD = 10;
const IF_GAP = 6; // from the port to the mark
// A path's first turn comes after its port's "If" button (2026-12-01, owner): a vertical stretch nearer the port ran
// through the buttons of the ports above or below it.
const IF_CLEAR = IF_GAP + IF_W + 8;
const SET_H = 20; // designer: the setting tabs hanging under a Task card (watchers, timer)
const SET_W = 34; // a tab with its icon only; a count or a time widens it
const CARD_RADIUS = 12;
const STRIP_W = 4; // the colour strip on a card's left edge
const LABEL_HALF_CHAR = 3.1; // half a code button letter's width, to set the bolt just before its word

interface Port {
  edges: FlowEdgeDto[]; // the paths leaving from here (design mode: none yet is possible)
  label: string | null; // null: an automatic transition, drawn from the card's middle
  y: number; // relative to the card top
  x: number; // where its paths leave, relative to the card left (the tab's tip in the designer)
  actionId: string | null;
}

interface Placed {
  node: FlowNodeDto;
  id: string;
  layer: number;
  width: number;
  height: number; // the whole card, its code row included
  codeRow: number; // designer: the code row's height at the card's bottom (0: none)
  below: number; // designer: the setting tabs hanging under the card, in height but outside its frame (0: none)
  left: number;
  top: number;
  ports: Port[];
}

// Who a step is assigned to, from the backend's labels (one per target). Short: the first target
// and how many more, for the card; long: all of them, for the hover card and the step table.
export function assigneeLabel(node: FlowNodeDto, short = false): string | null {
  const labels = (node.assignees ?? []).map((a) => a.label ?? "");
  if (labels.length === 0) {
    return null;
  }
  return short && labels.length > 1 ? `${labels[0]} +${labels.length - 1}` : labels.join(", ");
}

/** A step's kind in words ("Task step"), for the step picker's cards and the designer's step panel. */
export function stepTypeLabel(type: string | null | undefined): string {
  return type === "Start" ? t("flowDiagram.startStep") : type === "Task" ? t("flowDiagram.taskStep") : t("flowDiagram.typeStep", { type: type ?? "" });
}

// Who watches the step, as one phrase (the backend's labels), or null.
function watcherLabel(node: FlowNodeDto): string | null {
  const labels = (node.watchers ?? []).map((w) => w.label ?? "");
  return labels.length === 0 ? null : labels.join(", ");
}

export class FlowDiagram extends HTMLElement {
  #data: InstanceFlowDto | null = null;

  get data(): InstanceFlowDto | null {
    return this.#data;
  }

  set data(value: InstanceFlowDto | null) {
    this.#data = value;
    this.render();
  }

  #popover = document.createElement("div");
  #selected: string | null = null;
  #dragged = false; // a drag just ended: the click that follows it is not a click

  /** Drawn as a design (neutral cards, action tabs): design and pick mode. */
  get design(): boolean {
    const mode = this.getAttribute("mode");
    return mode === "design" || mode === "pick";
  }

  /** Paths, drags and menus: design mode only (pick mode only chooses a step). */
  get editable(): boolean {
    return this.getAttribute("mode") === "design";
  }

  /** A step or path Id to draw highlighted (design mode). */
  set selected(id: string | null) {
    this.#selected = id;
    this.render();
  }

  private announce(name: string, detail: Record<string, unknown> = {}): void {
    this.dispatchEvent(new CustomEvent(name, { detail, bubbles: true }));
  }

  connectedCallback(): void {
    // A setting tab is reached with Tab; Enter or Space opens it as a click does.
    this.addEventListener("keydown", (event) => {
      if (!(event.target instanceof Element) || (event.key !== "Enter" && event.key !== " ")) return;
      const setting = event.target.closest<SVGElement>("[data-step-setting]");
      const node = event.target.closest<SVGElement>(".node");
      if (setting === null || node === null || !this.editable) return;
      event.preventDefault();
      event.stopPropagation();
      this.announce("step-setting", { stepId: node.dataset["id"], setting: setting.dataset["stepSetting"] });
    });
    // Design mode: say what was clicked; the screen decides what it means.
    this.addEventListener("click", (event) => {
      if (!this.design || !(event.target instanceof Element) || this.#dragged) {
        return;
      }
      const port = event.target.closest<SVGElement>("[data-port-action]");
      const path = event.target.closest<SVGElement>("[data-path]");
      const node = event.target.closest<SVGElement>(".node");
      const bolt = event.target.closest<SVGElement>("[data-step-code]");
      const setting = event.target.closest<SVGElement>("[data-step-setting]");
      const condition = event.target.closest<SVGElement>("[data-path-code]");
      const actionCode = event.target.closest<SVGElement>("[data-action-code]");
      const at = { x: event.clientX, y: event.clientY };
      if (setting !== null && node !== null && this.editable) {
        this.announce("step-setting", { stepId: node.dataset["id"], setting: setting.dataset["stepSetting"], ...at });
      } else if (bolt !== null && node !== null && this.editable) {
        this.announce("step-code", { stepId: node.dataset["id"], kind: bolt.dataset["stepCode"], ...at });
      } else if (condition !== null && this.editable) {
        this.announce("path-code", { transitionId: condition.dataset["pathCode"], ...at });
      } else if (actionCode !== null && node !== null && this.editable) {
        this.announce("action-code", { stepId: node.dataset["id"], actionId: actionCode.dataset["actionCode"], ...at });
      } else if (!this.editable) {
        if (node !== null) this.announce("step-select", { stepId: node.dataset["id"], ...at });
      } else if (port !== null && node !== null) {
        this.announce("port-select", { stepId: node.dataset["id"], actionId: port.dataset["portAction"], ...at });
      } else if (path !== null) {
        this.announce("path-select", { transitionId: path.dataset["path"], ...at });
      } else if (node !== null) {
        this.announce("step-select", { stepId: node.dataset["id"], ...at });
      } else {
        this.announce("select-none");
      }
    });
    this.addEventListener("pointerdown", (event) => this.startDrag(event));
    this.addEventListener("contextmenu", (event) => {
      const target = this.editable && event.target instanceof Element ? event.target : null;
      const node = target?.closest<SVGElement>(".node") ?? null;
      if (node === null) {
        return;
      }
      event.preventDefault();
      const port = target?.closest<SVGElement>("[data-port-action]") ?? null;
      const at = { stepId: node.dataset["id"], x: event.clientX, y: event.clientY };
      if (port !== null) {
        this.announce("port-menu", { ...at, actionId: port.dataset["portAction"] });
      } else {
        this.announce("step-menu", at);
      }
    });

    this.#popover.className = "flow-popover";
    this.#popover.hidden = true;
    this.#popover.setAttribute("role", "tooltip");
    const show = (event: Event): void => {
      const card = !this.design && event.target instanceof Element ? event.target.closest<SVGGElement>(".node") : null;
      if (card !== null) {
        this.openCard(card);
      }
    };
    const hide = (): void => {
      this.#popover.hidden = true;
    };
    this.addEventListener("pointerover", show);
    this.addEventListener("focusin", show);
    // Leaving a card (not just moving between its parts) closes the card.
    this.addEventListener("pointerout", (event) => {
      const from = event.target instanceof Element ? event.target.closest(".node") : null;
      const to = event.relatedTarget instanceof Element ? event.relatedTarget.closest(".node") : null;
      if (from !== to) {
        hide();
      }
    });
    this.addEventListener("focusout", hide);
    window.addEventListener("scroll", hide, true);
    this.render();
  }

  // Design mode: an action tab or a path's end handle is dragged onto a step - the one it leaves too: a path
  // back to its own step (2026-12-01). A dashed line follows the pointer and the step under it is outlined;
  // dropping announces port-drop / path-drop. Under a few pixels of movement it stays a click, and the tab
  // being dragged is no drop target (letting go where it started changes nothing). Whether the drop is
  // allowed is the backend's call.
  private startDrag(event: PointerEvent): void {
    if (!this.editable || event.button !== 0 || !(event.target instanceof Element) || event.target.closest("[data-action-code]") !== null) {
      return; // the action's code button is a button, not a handle to drag
    }
    const port = event.target.closest<SVGElement>("[data-port-action]");
    const end = event.target.closest<SVGElement>("[data-path-end]");
    const node = event.target.closest<SVGElement>(".node");
    const source = port !== null && node !== null
      ? { event: "port-drop", key: "actionId", id: port.dataset["portAction"] ?? "", from: node.dataset["id"] ?? "" }
      : end !== null
        ? { event: "path-drop", key: "transitionId", id: end.dataset["pathEnd"] ?? "", from: end.dataset["from"] ?? "" }
        : null;
    const svg = this.querySelector("svg");
    if (source === null || svg === null) {
      return;
    }
    const start = this.svgPoint(svg, event);
    let line: SVGPathElement | null = null;
    let over: SVGElement | null = null;

    const targetAt = (e: PointerEvent): SVGElement | null => {
      const under = document.elementFromPoint(e.clientX, e.clientY);
      if (under === null || (port !== null && port.contains(under))) return null;
      return under.closest<SVGElement>(".node");
    };
    const move = (e: PointerEvent): void => {
      const at = this.svgPoint(svg, e);
      if (line === null) {
        if (Math.hypot(e.clientX - event.clientX, e.clientY - event.clientY) < 5) {
          return;
        }
        line = svgElement("path", { class: "edge-drag", "marker-end": "url(#arrow)" });
        svg.append(line);
        this.classList.add("is-dragging");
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
      if (line === null) {
        return; // no drag: the click that follows does its usual work
      }
      line.remove();
      over?.classList.remove("is-drop-target");
      this.classList.remove("is-dragging");
      this.#dragged = true;
      setTimeout(() => (this.#dragged = false));
      const target = targetAt(e);
      if (target !== null) {
        this.announce(source.event, { [source.key]: source.id, toStepId: target.dataset["id"] });
      }
    };
    window.addEventListener("pointermove", move);
    window.addEventListener("pointerup", up);
  }

  // A pointer position in the drawing's coordinates (works under the zoom view's scaling).
  private svgPoint(svg: SVGSVGElement, event: PointerEvent): { x: number; y: number } {
    const box = svg.getBoundingClientRect();
    const view = svg.viewBox.baseVal;
    return {
      x: view.x + ((event.clientX - box.left) * view.width) / box.width,
      y: view.y + ((event.clientY - box.top) * view.height) / box.height,
    };
  }

  private openCard(card: SVGGElement): void {
    const node = (this.#data?.nodes ?? []).find((n) => n.templateStepId === card.dataset["id"]);
    if (node === undefined) {
      return;
    }
    this.#popover.replaceChildren(...popoverContent(node));
    this.#popover.hidden = false;
    // Below the card, or above it when there is no room; kept inside the window.
    const box = card.getBoundingClientRect();
    const pop = this.#popover.getBoundingClientRect();
    const below = box.bottom + 8 + pop.height <= window.innerHeight;
    this.#popover.style.left = `${Math.max(8, Math.min(box.left, window.innerWidth - pop.width - 8))}px`;
    this.#popover.style.top = `${below ? box.bottom + 8 : Math.max(8, box.top - pop.height - 8)}px`;
  }

  private render(): void {
    this.replaceChildren(this.#popover);
    this.#popover.hidden = true;
    if (this.#data === null) {
      return;
    }

    const nodes = this.#data.nodes ?? [];
    const edges = this.#data.edges ?? [];
    const placed = layout(nodes, edges, this.design);
    const cards = [...placed.values()];
    const cardsBottom = Math.max(...cards.map((c) => c.top + c.height));

    // Taken paths are drawn last so they sit on top of the muted ones they cross.
    const routes = [...routeAll(edges, placed, cardsBottom, this.design)]
      .map(([edge, points]) => ({ edge, points }))
      .sort((a, b) => Number(Boolean(a.edge.traversed)) - Number(Boolean(b.edge.traversed)));

    // The drawing's box holds every card, action tab and route point (lanes above the cards, turns
    // after the last column), so no line is cut off. It is drawn at its natural size: the page
    // scrolls or the zoom view scales it, the lines never get thinner than drawn.
    const layerCount = Math.max(...cards.map((c) => c.layer)) + 1;
    const xs = [MARGIN, columnRight(layerCount - 1, this.design), ...routes.flatMap((r) => r.points.map((p) => p[0]!))];
    const ys = [MARGIN, cardsBottom, ...routes.flatMap((r) => r.points.map((p) => p[1]!))];
    const left = Math.min(...xs) - MARGIN;
    const top = Math.min(...ys) - MARGIN;
    const width = Math.max(...xs) + MARGIN - left;
    const height = Math.max(...ys) + MARGIN - top;

    const svg = svgElement("svg", { viewBox: `${left} ${top} ${width} ${height}`, width: String(width), height: String(height), role: "img" });
    svg.append(defs());
    const handles: SVGGElement[] = []; // drawn over every path, so no other path's hit area covers one
    const conditions: SVGGElement[] = []; // "if" marks, over the paths too
    for (const { edge, points } of routes) {
      const d = roundedPath(points);
      const classes = [
        "edge",
        edge.traversed ? "is-traversed" : "",
        edge.transitionId === this.#selected ? "is-selected" : "",
      ].filter(Boolean).join(" ");
      svg.append(svgElement("path", { class: classes, d, "marker-end": edge.traversed ? "url(#arrow-traversed)" : "url(#arrow)" }));
      // A path's condition gets an "if" mark by its start: always on the designer's paths (a grey one adds
      // it), elsewhere only when there is one.
      if (this.editable || edge.hasCondition || edge.conditionFile) {
        conditions.push(conditionMark(edge, points[0]!, this.design, this.editable));
      }
      if (this.editable) {
        // A wide invisible stroke makes the thin path easy to click.
        svg.append(svgElement("path", { class: "edge-hit", d, "data-path": edge.transitionId ?? "", "data-interactive": "" }));
        // The end handle: drag it onto a step (the one it leaves too) to move where the path leads.
        // Always shown; a wide invisible ring around the dot makes it easy to grab.
        const [tx, ty] = points[points.length - 1]!;
        const handle = svgElement("g", {
          class: `edge-end${edge.transitionId === this.#selected ? " is-selected" : ""}`,
          transform: `translate(${tx! - 14} ${ty})`,
          "data-path-end": edge.transitionId ?? "",
          "data-from": edge.fromStepId ?? "",
          "data-interactive": "",
        });
        const hint = svgElement("title");
        hint.textContent = t("flowDiagram.dragPathEnd");
        handle.append(
          svgElement("circle", { class: "edge-end-hit", r: String(END_HIT) }),
          svgElement("circle", { class: "edge-end-dot", r: "4.5" }),
          hint,
        );
        handles.push(handle);
      }
    }
    svg.append(...conditions, ...handles);
    for (const card of cards) {
      const drawn = drawCard(card, this.design && !this.editable);
      drawn.append(...(card.codeRow > 0 ? codeRow(card, this.editable) : runningCode(card)), ...settingTabs(card, this.editable));
      drawn.classList.toggle("is-selected", card.id === this.#selected);
      for (const port of drawn.querySelectorAll<SVGElement>("[data-port-action]")) {
        port.classList.toggle("is-selected", port.dataset["portAction"] === this.#selected);
      }
      svg.append(drawn);
    }
    this.append(svg);
  }
}

// ---- Layout ----------------------------------------------------------------------------------

// Longest-path layering from the Start nodes; nodes in a layer are ordered by SortOrder and the
// layers are centered on the tallest one.
function layout(nodes: FlowNodeDto[], edges: FlowEdgeDto[], design: boolean): Map<string, Placed> {
  const { layer, forward } = columns(nodes, edges);

  const outgoing = new Map<string, FlowEdgeDto[]>();
  for (const edge of edges) {
    const list = outgoing.get(edge.fromStepId ?? "") ?? [];
    list.push(edge);
    outgoing.set(edge.fromStepId ?? "", list);
  }

  const byLayer = new Map<number, Placed[]>();
  const place = (node: FlowNodeDto, id: string, height: number, ports: Port[], codeRow = 0, below = 0): void => {
    const card: Placed = { node, id, layer: layer.get(id) ?? 0, width: NODE_W, height, codeRow, below, left: 0, top: 0, ports };
    const list = byLayer.get(card.layer) ?? [];
    list.push(card);
    byLayer.set(card.layer, list);
  };
  for (const node of nodes) {
    const id = node.templateStepId ?? "";
    const own = outgoing.get(id) ?? []; // the backend sends paths in action order
    const width = NODE_W;
    let cardHeight: number;
    if (design) {
      // Designer: every port is a tab on the right edge, stacked around the body's middle; under the
      // body the code row, and under the card its setting tabs.
      const ports = actionPorts(node, own);
      const body = Math.max(PLAIN_H, ports.length * PORT_H + 2 * PORT_PAD);
      cardHeight = body + CODE_ROW + SET_H;
      ports.forEach((port, i) => {
        port.y = body / 2 + (i - (ports.length - 1) / 2) * PORT_H;
        port.x = port.label === null ? width : width + TAB_W;
      });
      place(node, id, cardHeight, ports, CODE_ROW, SET_H);
      continue;
    }
    const ports = pathPorts(own);
    const rows = ports.filter((p) => p.label !== null).length;
    cardHeight = rows > 0 ? HEAD_H + rows * PORT_H + PORT_PAD : PLAIN_H;
    let row = 0;
    for (const port of ports) {
      port.y = port.label === null ? cardHeight / 2 : HEAD_H + (row++) * PORT_H + PORT_H / 2;
      port.x = width;
    }
    place(node, id, cardHeight, ports);
  }

  // Order inside a column, column by column from the left: a step sits level with the steps that
  // lead to it, in the order of the ports its paths leave from (Approve's target above Reject's),
  // so paths do not cross. Steps nothing leads to keep their design order, after the others.
  const rank = new Map<string, number>();
  for (const l of [...byLayer.keys()].sort((a, b) => a - b)) {
    const list = byLayer.get(l)!;
    const key = (card: Placed): number => {
      const keys = forward
        .filter((e) => e.toStepId === card.id && rank.has(e.fromStepId ?? ""))
        .map((e) => {
          const own = outgoing.get(e.fromStepId ?? "") ?? [];
          return rank.get(e.fromStepId ?? "")! + (own.indexOf(e) + 1) / (own.length + 1);
        });
      return keys.length > 0 ? keys.reduce((sum, k) => sum + k, 0) / keys.length : Number.MAX_SAFE_INTEGER;
    };
    list.sort((a, b) => key(a) - key(b) || (a.node.sortOrder ?? 0) - (b.node.sortOrder ?? 0));
    list.forEach((card, i) => rank.set(card.id, i));
  }

  const columnHeight = (list: Placed[]): number => list.reduce((sum, c) => sum + c.height, 0) + (list.length - 1) * GAP_Y;
  const tallest = Math.max(...[...byLayer.values()].map(columnHeight));
  const placed = new Map<string, Placed>();
  for (const [l, list] of byLayer) {
    let top = MARGIN + (tallest - columnHeight(list)) / 2;
    for (const card of list) {
      card.left = columnLeft(l, design) + (NODE_W - card.width) / 2;
      card.top = top;
      top += card.height + GAP_Y;
      placed.set(card.id, card);
    }
  }
  return placed;
}

// Which column each step goes in. Paths that loop back (found walking from the start; a path back to
// its own step is one) are left out, so a loop does not push steps to the right; over the rest a step goes one column right of the
// farthest step leading to it (longest path). The start is alone in the first column; a step
// nothing leads to goes next to it. Returns the columns and the forward (non-looping) paths.
function columns(nodes: FlowNodeDto[], edges: FlowEdgeDto[]): { layer: Map<string, number>; forward: FlowEdgeDto[] } {
  const ids = nodes.map((n) => n.templateStepId ?? "");
  const out = new Map<string, FlowEdgeDto[]>(ids.map((id) => [id, []]));
  for (const edge of edges) {
    out.get(edge.fromStepId ?? "")?.push(edge);
  }

  // 1. Loops: a path to a step still on the walk's stack goes back.
  const back = new Set<FlowEdgeDto>();
  const state = new Map<string, "open" | "done">();
  const walk = (id: string): void => {
    state.set(id, "open");
    for (const edge of out.get(id) ?? []) {
      const to = edge.toStepId ?? "";
      if (state.get(to) === "open") {
        back.add(edge);
      } else if (!state.has(to) && out.has(to)) {
        walk(to);
      }
    }
    state.set(id, "done");
  };
  const byOrder = [...nodes].sort((a, b) => Number(b.stepType === "Start") - Number(a.stepType === "Start") || (a.sortOrder ?? 0) - (b.sortOrder ?? 0));
  for (const node of byOrder) {
    if (!state.has(node.templateStepId ?? "")) {
      walk(node.templateStepId ?? "");
    }
  }
  const forward = edges.filter((e) => !back.has(e) && out.has(e.toStepId ?? ""));

  // 2. Longest path over the forward paths, in topological order.
  const incoming = new Map<string, number>(ids.map((id) => [id, 0]));
  for (const edge of forward) {
    incoming.set(edge.toStepId ?? "", (incoming.get(edge.toStepId ?? "") ?? 0) + 1);
  }
  const layer = new Map<string, number>();
  const queue = byOrder.filter((n) => incoming.get(n.templateStepId ?? "") === 0).map((n) => n.templateStepId ?? "");
  for (const id of queue) {
    layer.set(id, nodes.find((n) => n.templateStepId === id)?.stepType === "Start" ? 0 : 1);
  }
  while (queue.length > 0) {
    const id = queue.shift()!;
    for (const edge of forward.filter((e) => e.fromStepId === id)) {
      const to = edge.toStepId ?? "";
      layer.set(to, Math.max(layer.get(to) ?? 0, layer.get(id)! + 1));
      incoming.set(to, incoming.get(to)! - 1);
      if (incoming.get(to) === 0) {
        queue.push(to);
      }
    }
  }
  return { layer, forward };
}

// Columns are NODE_W wide; in the designer the gap after each also holds the action tabs.
function columnLeft(layer: number, design: boolean): number {
  return MARGIN + layer * (NODE_W + GAP_X + (design ? TAB_W : 0));
}

// Where a column's paths start: the card's right edge, or the tabs' tips in the designer.
function columnRight(layer: number, design: boolean): number {
  return columnLeft(layer, design) + NODE_W + (design ? TAB_W : 0);
}

// The flow view: one port per path, labelled with its action (automatic paths from the middle).
function pathPorts(own: FlowEdgeDto[]): Port[] {
  return own.map((edge) => ({ edges: [edge], label: edgeLabel(edge), y: 0, x: 0, actionId: edge.actionId ?? null }));
}

// The designer: one port per action, whether or not it has a path yet; all paths of an action leave
// from its port. Automatic paths (no action) keep their own port in the middle.
function actionPorts(node: FlowNodeDto, own: FlowEdgeDto[]): Port[] {
  const byAction: Port[] = (node.actions ?? []).map((action) => ({
    edges: own.filter((e) => e.actionId === action.actionId),
    label: `${action.name ?? ""}${action.hideOnFirstVisit ? " ↺" : action.hideOnRevisit ? " ①" : ""}`,
    y: 0,
    x: 0,
    actionId: action.actionId ?? null,
  }));
  const automatic: Port[] = own.filter((e) => !e.actionId).map((edge) => ({ edges: [edge], label: null, y: 0, x: 0, actionId: null }));
  return [...byAction, ...automatic];
}

function edgeLabel(edge: FlowEdgeDto): string | null {
  const label = [edge.actionName, edge.hasCondition ? t("flowDiagram.conditional") : null].filter(Boolean).join(" · ");
  return label === "" ? null : label;
}

// ---- Routing ---------------------------------------------------------------------------------

// Orthogonal routes from each edge's port to the target's left side, keeping lines apart:
// - every edge gets its own entry point on the target (spread over its height, ordered by the
//   height the edge comes from, so arrivals do not cross), instead of all meeting in the middle;
// - vertical segments leaving a column take their own slot in the first part of the gap after it,
//   those arriving take their own slot in the last part of the gap before the target;
// - an edge that skips columns, or loops back, gets its own lane below (or above) the cards;
// - an edge back to its own step ("self", 2026-12-01) loops over that card: out of its port, up the gap after
//   the column, across just above the card, down the gap before it and into its left side - the same line,
//   arrow and "If" as every path; several on one card nest (the lower port's goes round outside) and enter
//   it highest, so they cross nothing else arriving there.
function routeAll(edges: FlowEdgeDto[], placed: Map<string, Placed>, cardsBottom: number, design: boolean): Map<FlowEdgeDto, number[][]> {
  interface Plan {
    edge: FlowEdgeDto;
    from: Placed;
    to: Placed;
    sx: number;
    sy: number;
    between: Placed[];
    lane: "none" | "below" | "above" | "loop" | "self";
    depth: number; // lane order: 0 is the lane nearest the cards (a self loop's: nearest its card)
    ty: number;
  }

  const blockedAt = (between: Placed[], y: number): boolean =>
    between.some((c) => y >= c.top - CORNER && y <= c.top + c.height + CORNER);

  // 1. Where each edge starts and whether it needs a lane (judged at the target's middle).
  const plans: Plan[] = [];
  for (const edge of edges) {
    const from = placed.get(edge.fromStepId ?? "");
    const to = placed.get(edge.toStepId ?? "");
    const port = from?.ports.find((p) => p.edges.includes(edge));
    if (from === undefined || to === undefined || port === undefined) {
      continue;
    }
    const sy = from.top + port.y;
    const between = [...placed.values()].filter((c) => c.layer > from.layer && c.layer < to.layer);
    const middle = to.top + to.height / 2;
    const lane: Plan["lane"] =
      from === to ? "self"
      : to.layer <= from.layer ? "loop"
      : !blockedAt(between, middle) ? "none"
      : middle >= sy ? "below"
      : "above";
    plans.push({ edge, from, to, sx: from.left + port.x, sy, between, lane, depth: 0, ty: middle });
  }

  // 2. Lane order. Lanes nest instead of crossing: the edge that leaves latest takes the lane
  //    nearest the cards, enters its target highest and turns in farthest from it; loops go last.
  const laned = (side: "below" | "above"): Plan[] =>
    plans
      .filter((p) => (side === "below" ? p.lane === "below" || p.lane === "loop" : p.lane === "above"))
      .sort((a, b) => Number(a.lane === "loop") - Number(b.lane === "loop") || b.from.layer - a.from.layer || a.sy - b.sy);
  for (const side of ["below", "above"] as const) {
    laned(side).forEach((plan, i) => {
      plan.depth = i;
    });
  }
  // A card's own loops nest by their ports: the higher port's goes round inside.
  for (const card of placed.values()) {
    plans.filter((p) => p.lane === "self" && p.from === card).sort((a, b) => a.sy - b.sy).forEach((plan, i) => {
      plan.depth = i;
    });
  }

  // 3. Entry points: spread over the target's side, top to bottom in the order the edges approach
  //    (a card's own loops come down nearest it, so they enter it first).
  const approach = (p: Plan): number =>
    p.lane === "self" ? -2e6 + p.depth
    : p.lane === "below" || p.lane === "loop" ? 1e6 + p.depth : p.lane === "above" ? -1e6 - p.depth : p.sy;
  for (const target of placed.values()) {
    const incoming = plans.filter((p) => p.to === target).sort((a, b) => approach(a) - approach(b));
    incoming.forEach((plan, i) => {
      plan.ty = target.top + (target.height * (i + 1)) / (incoming.length + 1);
      // Moved off the middle, the way along the target's height may now be blocked.
      if (plan.lane === "none" && blockedAt(plan.between, plan.ty)) {
        plan.lane = plan.ty >= plan.sy ? "below" : "above";
        plan.depth = laned(plan.lane).length - 1;
      }
    });
  }

  // 4. Gap slots. Leaving a column: ordered by port height. Arriving at a column: a card's own loops
  //    turn in nearest it (the inner one nearest), then the deepest lane.
  const slotOf = (list: Plan[], keyOf: (p: Plan) => number): Map<Plan, number> => {
    const next = new Map<number, number>();
    const slots = new Map<Plan, number>();
    for (const plan of list) {
      const key = keyOf(plan);
      const slot = next.get(key) ?? 0;
      next.set(key, slot + 1);
      slots.set(plan, slot);
    }
    return slots;
  };
  const leaving = slotOf([...plans].sort((a, b) => a.sy - b.sy), (p) => p.from.layer);
  const arriving = slotOf(
    plans.filter((p) => p.lane !== "none").sort((a, b) =>
      Number(b.lane === "self") - Number(a.lane === "self") || (a.lane === "self" ? a.depth - b.depth : b.depth - a.depth)),
    (p) => p.to.layer,
  );

  const routes = new Map<FlowEdgeDto, number[][]>();
  for (const plan of plans) {
    const { from, to, sx, sy, ty } = plan;
    const tx = to.left;
    if (plan.lane === "none" && plan.between.length === 0 && Math.abs(sy - ty) < 1) {
      routes.set(plan.edge, [[sx, sy], [tx, sy]]);
      continue;
    }

    const x1 = columnRight(from.layer, design) + IF_CLEAR + (leaving.get(plan) ?? 0) * SPREAD;
    if (plan.lane === "none") {
      routes.set(plan.edge, [[sx, sy], [x1, sy], [x1, ty], [tx, ty]]);
      continue;
    }

    const x2 = columnLeft(to.layer, design) - GAP_X * 0.2 - (arriving.get(plan) ?? 0) * SPREAD;
    const offset = LANE_GAP + plan.depth * SPREAD;
    const lane =
      plan.lane === "self" ? from.top - SELF_RISE - plan.depth * SPREAD
      : plan.lane === "above" ? Math.min(...plan.between.map((c) => c.top)) - offset
      : plan.lane === "loop" || plan.between.length === 0 ? cardsBottom + offset
      : Math.max(...plan.between.map((c) => c.top + c.height)) + offset;
    routes.set(plan.edge, [[sx, sy], [x1, sy], [x1, lane], [x2, lane], [x2, ty], [tx, ty]]);
  }
  return routes;
}

// An SVG path through the points with rounded corners (never larger than half a segment).
function roundedPath(points: number[][]): string {
  const clean = points.filter((p, i) => i === 0 || p[0] !== points[i - 1]![0] || p[1] !== points[i - 1]![1]);
  let d = `M ${clean[0]![0]} ${clean[0]![1]}`;
  for (let i = 1; i < clean.length - 1; i++) {
    const [px, py] = clean[i - 1]!;
    const [cx, cy] = clean[i]!;
    const [nx, ny] = clean[i + 1]!;
    const r = Math.min(CORNER, Math.hypot(cx! - px!, cy! - py!) / 2, Math.hypot(nx! - cx!, ny! - cy!) / 2);
    const inX = cx! - Math.sign(cx! - px!) * r;
    const inY = cy! - Math.sign(cy! - py!) * r;
    const outX = cx! + Math.sign(nx! - cx!) * r;
    const outY = cy! + Math.sign(ny! - cy!) * r;
    d += ` L ${inX} ${inY} Q ${cx} ${cy} ${outX} ${outY}`;
  }
  const last = clean[clean.length - 1]!;
  return `${d} L ${last[0]} ${last[1]}`;
}

// ---- Drawing ---------------------------------------------------------------------------------

function drawCard(card: Placed, picking = false): SVGGElement {
  const { node, width, height } = card;
  const type = (node.stepType ?? "").toLowerCase();
  const state = (node.state ?? "notreached").toLowerCase();
  const problem = Boolean(node.approverProblem);
  const group = svgElement("g", {
    class: `node type-${type} state-${state}${problem ? " has-problem" : ""}`,
    transform: `translate(${card.left} ${card.top})`,
    tabindex: "0",
    "data-id": node.templateStepId ?? "",
    "aria-label": [node.name, node.state, node.approverProblem].filter(Boolean).join(". "),
  });
  group.append(svgElement("rect", { class: "card", width: String(width), height: String(height - card.below), rx: String(CARD_RADIUS) }));
  // The strip on the card's left edge: its kind (designer) or its state (a process's flow).
  group.append(svgElement("rect", { class: "kind-strip", x: "0", y: String(CARD_RADIUS), width: String(STRIP_W), height: String(Math.max(0, height - card.below - 2 * CARD_RADIUS)), rx: String(STRIP_W / 2) }));

  const tabs = card.ports.some((p) => p.x > width); // the designer's action tabs
  const body = height - card.below - card.codeRow;
  const badgeY = tabs || card.codeRow > 0 ? body / 2 : HEAD_H / 2;
  group.append(badge(state, 20, badgeY));

  // Title, then up to two lines centered around the badge.
  const textX = 38;
  const lines = cardLines(node, picking);
  const firstY = badgeY - lines.length * 8;
  const title = svgElement("text", { class: "node-title", x: String(textX), y: String(firstY) });
  title.textContent = truncate(node.name ?? "", MAX_TITLE);
  group.append(title);
  lines.forEach((line, i) => {
    const text = svgElement("text", { class: `node-sub${line.problem ? " is-problem" : ""}`, x: String(textX), y: String(firstY + (i + 1) * 16) });
    text.textContent = truncate(line.text, MAX_SUB);
    if (line.hint) {
      const hint = svgElement("title");
      hint.textContent = line.hint;
      text.append(hint);
    }
    group.append(text);
  });

  // Action rows, each ending in its port on the right edge.
  const rows = card.ports.filter((p) => p.label !== null);
  if (rows.length > 0 && !tabs) {
    group.append(svgElement("line", { class: "port-divider", x1: "12", x2: String(width - 12), y1: String(HEAD_H), y2: String(HEAD_H) }));
  }
  for (const port of card.ports) {
    const taken = port.edges.some((e) => e.traversed);
    const empty = port.edges.length === 0;
    const portGroup = svgElement("g", { class: `port${taken ? " is-taken" : ""}${empty ? " is-empty" : ""}` });
    if (port.actionId !== null) {
      portGroup.setAttribute("data-port-action", port.actionId);
    }
    if (port.label !== null && tabs) {
      // Designer: the action is a tab sticking out to the right; the whole tab is the click target.
      portGroup.append(svgElement("rect", { class: "port-tab", x: String(width - 4), y: String(port.y - TAB_H / 2), width: String(TAB_W + 4), height: String(TAB_H), rx: String(TAB_H / 2) }));
      const text = svgElement("text", { class: "port-label is-tab", x: String(width + 8), y: String(port.y) });
      text.textContent = truncate(port.label, MAX_TAB);
      const hint = svgElement("title");
      const when = port.label.endsWith(" ↺") ? t("flowDiagram.offeredOnReturn") : port.label.endsWith(" ①") ? t("flowDiagram.offeredFirst") : "";
      hint.textContent = [
        empty ? t("flowDiagram.portEmpty", { action: port.label }) : t("flowDiagram.portDrag", { action: port.label }),
        when,
      ].filter(Boolean).join(" ");
      portGroup.append(text, hint);
      // What taking the action does: its own code, at the tab's right end (the path's If, after the dot, only decides).
      const action = (node.actions ?? []).find((a) => a.actionId === port.actionId);
      if (action !== undefined) portGroup.append(actionCode(action, port.x - ACT_END - ACT_W, port.y, !picking));
    } else if (port.label !== null) {
      portGroup.append(svgElement("rect", { class: "port-hit", x: "0", y: String(port.y - PORT_H / 2), width: String(width), height: String(PORT_H) }));
      const text = svgElement("text", { class: "port-label", x: String(width - 14), y: String(port.y) });
      text.textContent = truncate(port.label, MAX_SUB);
      portGroup.append(text);
    }
    portGroup.append(svgElement("circle", { class: "port-dot", cx: String(port.x), cy: String(port.y), r: "4" }));
    group.append(portGroup);
  }

  // Nobody can act on this step: a warning mark on the card's top-right corner.
  if (problem) {
    const warn = svgElement("g", { class: "warning", transform: `translate(${width - 16} 14)` });
    warn.append(svgElement("path", { d: "M 0 -8 L 8 6 L -8 6 Z" }), svgElement("path", { class: "warning-mark", d: "M 0 -3 L 0 1.5 M 0 3.8 L 0 4" }));
    group.append(warn);
  }
  return group;
}

// ---- Hover card ------------------------------------------------------------------------------

// Who the step waits for (or will go to, or who acted), when, and why nobody can act if so.
function popoverContent(node: FlowNodeDto): HTMLElement[] {
  const parts: HTMLElement[] = [textElement("strong", node.name ?? "", "flow-popover-title")];
  const line = (text: string, css = ""): void => {
    parts.push(textElement("p", text, `flow-popover-line ${css}`.trim()));
  };

  if (node.state === "Completed") {
    line(node.actionName ? [node.actionName, node.actedByName, formatDate(node.actedAt)].filter(Boolean).join(" · ") : t("flowDiagram.stepDone"));
    return parts;
  }

  const waiting = node.state === "Pending";
  if (waiting) {
    line(t("flowDiagram.waitingSince", { moment: formatDate(node.openedAt) }));
    const timer = timerPhrase(node);
    if (timer) line(timer, node.timerProblem ? "is-overdue" : "");
  }
  const rule = assigneeLabel(node);
  if (rule !== null) {
    line(t("flowDiagram.assignedTo", { who: rule }), "is-muted");
  }
  const watchers = watcherLabel(node);
  if (watchers !== null) {
    line(t("flowDiagram.watchedBy", { who: watchers }), "is-muted");
  }

  if (node.approverProblem) {
    line(t("flowDiagram.cannotMoveOn", { problem: node.approverProblem }), "is-problem");
  } else if ((node.approvers ?? []).length > 0) {
    line(waiting ? t("flowDiagram.waitingFor") : t("flowDiagram.willGoTo"), "flow-popover-heading");
    const list = document.createElement("ul");
    list.className = "flow-popover-people";
    for (const person of node.approvers ?? []) {
      const item = document.createElement("li");
      const detail = [person.positionName, person.email, person.onBehalfOf ? t("flowDiagram.forPerson", { name: person.onBehalfOf }) : null];
      item.append(textElement("span", person.name ?? "", "flow-popover-name"), textElement("span", detail.filter(Boolean).join(" · "), "flow-popover-detail"));
      list.append(item);
    }
    parts.push(list);
  }
  return parts;
}

// The state badge: a filled circle with a check or clock mark; an empty ring when not reached.
function badge(state: string, cx: number, cy: number): SVGGElement {
  const group = svgElement("g", { class: "badge", transform: `translate(${cx} ${cy})` });
  group.append(svgElement("circle", { r: "9" }));
  const mark =
    state === "completed" ? "M -4 0 L -1.2 3 L 4 -3"
    : state === "pending" ? "M 0 -4.5 L 0 0 L 3 2"
    : null;
  if (mark !== null) {
    group.append(svgElement("path", { class: "badge-mark", d: mark }));
  }
  return group;
}

// The card's lines under the title. A done step: what was chosen, by whom, when. A step still to
// come: its assignment rule, then the people it resolves to (the backend's list), or in red that
// nobody can approve it.
function cardLines(node: FlowNodeDto, picking = false): { text: string; problem?: boolean; hint?: string }[] {
  // The designer: what the step is and who it goes to (the design itself, no runtime state).
  if (node.state === "Design") {
    if (node.stepType === "Start") {
      return [{ text: t("flowDiagram.initiatorStep") }];
    }
    // Choosing a step (pick mode): what kind of step it is; who it goes to is not this picture's question.
    if (picking) {
      return [{ text: stepTypeLabel(node.stepType) }];
    }
    const rule = assigneeLabel(node, true);
    const lines: { text: string; problem?: boolean; hint?: string }[] = rule === null ? [{ text: t("flowDiagram.notAssigned"), problem: true }] : [{ text: rule }];
    // A step that starts sub-processes says which (they start when a process arrives; it waits for them).
    const started = (node.subProcesses ?? []).map((s) => s.name ?? "");
    if (started.length > 0) {
      const names = started.length <= 2 ? started.join(", ") : `${started.slice(0, 2).join(", ")} +${started.length - 2}`;
      lines.push({ text: t("flowDiagram.starts", { names }), hint: t("flowDiagram.startsHint", { names: started.join(", ") }) });
    }
    return lines;
  }
  // The sub-processes this step started (2026-11-15): "⧉ 2" by a done step's date, "⧉ Sub-processes: 1 of 2 done" while it waits.
  const started = node.subProcessesStarted ?? 0;
  const subHint = started > 0 ? t("flowDiagram.subFinished", { finished: node.subProcessesFinished ?? 0, started }) : undefined;
  if (node.state === "Completed") {
    const done = [node.actionName, node.actedByName].filter(Boolean).join(" · ");
    const when = started > 0 ? `${formatDate(node.actedAt)} · ⧉ ${started}` : formatDate(node.actedAt);
    return done === "" ? [] : [{ text: done }, { text: when, hint: subHint }];
  }
  // One person as the target: "Person" over the name, not the name twice.
  const only = node.assignees?.length === 1 ? node.assignees[0] : undefined;
  const rule = only?.type === "User" ? t("common.person") : assigneeLabel(node, true);
  if (rule === null) {
    return [];
  }
  if (node.approverProblem) {
    return [{ text: rule }, { text: t("flowDiagram.noOneCanApprove"), problem: true }];
  }
  const names = (node.approvers ?? []).map((a) => a.name ?? "");
  const people = names.length <= 2 ? names.join(", ") : `${names.slice(0, 2).join(", ")} +${names.length - 2}`;
  if (started > 0) {
    return [{ text: rule }, {
      text: t("flowDiagram.subDone", { finished: node.subProcessesFinished ?? 0, started }),
      hint: [subHint, names.length > 0 ? t("flowDiagram.whoCanAct", { names: names.join(", ") }) : null].filter(Boolean).join(" "),
    }];
  }
  return people === "" ? [{ text: rule }] : [{ text: rule }, { text: people }];
}

function truncate(text: string, max: number): string {
  return text.length > max ? `${text.slice(0, max - 1)}…` : text;
}

function defs(): SVGDefsElement {
  const defs = svgElement("defs");
  for (const id of ["arrow", "arrow-traversed"]) {
    const marker = svgElement("marker", {
      id,
      viewBox: "0 0 10 10",
      refX: "9",
      refY: "5",
      markerWidth: "7",
      markerHeight: "7",
      orient: "auto-start-reverse",
    });
    marker.append(svgElement("path", { d: "M 0 1 L 9 5 L 0 9 z" }));
    defs.append(marker);
  }
  return defs;
}

// A step's code (SDK 1.10), designer: the card's code row under its body - "Pre-work" on the left (the way in: it
// runs when a process arrives, before anyone acts), "Post-work" on the right (the way out: it runs after the action,
// before the next step opens) - always there, in the same places (user decision 2026-10-29: the words say which is
// which at a glance; the code's own names stay On<Step>Enter / On<Step>Exit). Filled: the code runs; dashed:
// written, not running yet; grey: none yet (a click adds it). In the step picker it only shows, nothing is clicked.
function codeRow(card: Placed, editable: boolean): SVGElement[] {
  const { node, width, height } = card;
  const top = height - card.below - card.codeRow;
  const buttonW = (width - 3 * CODE_PAD) / 2;
  const button = (kind: "enter" | "exit", running: boolean, file: string | null | undefined, x: number): SVGGElement => {
    const state = running ? "is-running" : file ? "is-written" : "is-none";
    const group = svgElement("g", { class: `code-button is-${kind} ${state}`, transform: `translate(${x} ${top + (card.codeRow - CODE_H) / 2})` });
    if (editable) group.setAttribute("data-step-code", kind);
    const what = kind === "enter" ? t("flowDiagram.preWorkWhat") : t("flowDiagram.postWorkWhat");
    const hint = svgElement("title");
    hint.textContent = running
      ? clickable(t("flowDiagram.codeRuns", { what }), editable ? t("flowDiagram.clickToOpen") : null)
      : file
        ? clickable(t("flowDiagram.codeWritten", { what }), editable ? t("flowDiagram.clickToOpen") : null)
        : clickable(t("flowDiagram.codeNone", { what }), editable ? t("flowDiagram.clickToAdd") : null);
    const text = kind === "enter" ? t("flowDiagram.preWork") : t("flowDiagram.postWork");
    const label = svgElement("text", { x: String(buttonW / 2 + 7), y: String(CODE_H / 2) });
    label.textContent = text;
    group.append(
      svgElement("rect", { width: String(buttonW), height: String(CODE_H), rx: String(CODE_H / 2) }),
      boltPath(buttonW / 2 + 7 - (text.length * LABEL_HALF_CHAR + 9), CODE_H / 2),
      label,
      hint,
    );
    return group;
  };
  return [
    svgElement("line", { class: "code-divider", x1: "0", x2: String(width), y1: String(top), y2: String(top) }),
    button("enter", Boolean(node.hasEnterCode), node.enterCodeFile, CODE_PAD),
    button("exit", Boolean(node.hasExitCode), node.exitCodeFile, 2 * CODE_PAD + buttonW),
  ];
}

// A code button's hover: what it is, then " · " and what a click does (when it does anything).
function clickable(text: string, click: string | null): string {
  return click === null ? text : `${text} · ${click}`;
}

// A Task step's settings, designer (Sally, 2026-10-07): two tabs hanging under the card - who watches it
// and its timer - always there so they can be found; the hover says what each one is for. Set: filled with the
// count or the time; not set: grey (a click opens it in the step's panel). The step picker only shows them.
function settingTabs(card: Placed, editable: boolean): SVGElement[] {
  if (card.below === 0) return [];
  const { node, height } = card;
  const top = height - card.below - 1; // over the card's bottom edge: attached to it
  const watchers = watcherLabel(node);
  const minutes = node.timerMinutes ?? null;
  const action = (node.actions ?? []).find((a) => a.actionId === node.timerActionId)?.name;
  const timerSet = minutes !== null && action !== undefined;
  let x = CODE_PAD;
  const tab = (setting: "watchers" | "timer" | "schedules" | "subprocesses", set: boolean, text: string, hint: string, problem = false): SVGGElement => {
    const w = Math.max(SET_W, 16 + text.length * 7);
    const group = svgElement("g", { class: `code-button setting-tab ${set ? "is-running" : "is-none"}${problem ? " is-problem" : ""}`, transform: `translate(${x} ${top})` });
    x += w + 6;
    if (editable) {
      group.setAttribute("data-step-setting", setting);
      group.setAttribute("tabindex", "0");
      group.setAttribute("role", "button");
      group.setAttribute("aria-label", hint);
    }
    const label = svgElement("text", { x: String(w / 2), y: String(SET_H / 2 + 1) });
    label.textContent = text;
    const title = svgElement("title");
    title.textContent = hint;
    group.append(svgElement("rect", { width: String(w), height: String(SET_H), rx: "6" }), label, title);
    return group;
  };
  // The start step: its scheduled starts (a calendar; Sally, 2026-10-07).
  if (node.stepType === "Start") {
    const schedules = node.schedules ?? [];
    const stopped = schedules.filter((s) => s.problem).length;
    const what = t("flowDiagram.schedulesWhat");
    return [tab("schedules", schedules.length > 0, schedules.length > 0 ? `📅 ${schedules.length}${stopped ? " !" : ""}` : "📅",
      schedules.length === 0
        ? [what, editable ? t("flowDiagram.clickToAddOne") : null].filter(Boolean).join(" ")
        : [
            what,
            ...schedules.map((s) => `• ${s.problem ? t("flowDiagram.scheduleStopped", { schedule: schedulePhrase(s), problem: s.problem }) : schedulePhrase(s)}`),
            editable ? t("flowDiagram.clickToChange") : null,
          ].filter(Boolean).join("\n"),
      stopped > 0)];
  }
  const subs = node.subProcesses ?? [];
  const subProblem = subs.some((s) => s.problem);
  const doneAction = (node.actions ?? []).find((a) => a.actionId === node.subProcessesDoneActionId)?.name;
  // A hint and, in the designer, what a click does.
  const hint = (text: string, click: string): string => (editable ? `${text} ${click}` : text);
  const names = subs.map((s) => s.name ?? "").join(", ");
  return [
    tab("watchers", watchers !== null, watchers === null ? "👁" : `👁 ${node.watchers?.length ?? 0}`,
      watchers === null
        ? hint(t("flowDiagram.watchersWhat"), t("flowDiagram.clickToAddShort"))
        : hint(t("flowDiagram.watchedByWhy", { who: watchers }), t("flowDiagram.clickToChange"))),
    tab("timer", timerSet, timerSet ? `⏱ ${durationText(minutes!, true)}` : "⏱",
      timerSet
        ? hint(node.timerCounts === "WorkingTime"
          ? t("flowDiagram.timerSetWorking", { duration: durationText(minutes!), action: action ?? "" })
          : t("flowDiagram.timerSet", { duration: durationText(minutes!), action: action ?? "" }), t("flowDiagram.clickToChange"))
        : hint(t("flowDiagram.timerWhat"), t("flowDiagram.clickToSet"))),
    // Its sub-processes (2026-11-15): how many processes it starts; "!" when one of them cannot start as it is.
    tab("subprocesses", subs.length > 0, subs.length > 0 ? `⧉ ${subs.length}${subProblem ? " !" : ""}` : "⧉",
      subs.length === 0
        ? hint(t("flowDiagram.subsWhat"), t("flowDiagram.clickToAddShort"))
        : hint(doneAction
          ? t("flowDiagram.subsDoneAction", { names, action: doneAction })
          : t("flowDiagram.subsDonePerson", { names }), t("flowDiagram.clickToChange")),
      subProblem),
  ];
}

// An action's own code (2026-12-02, owner: what a button does goes in the button's code; Sally: a bolt-only pill inside the
// tab at its right end, so it reads as the action's and not the path's - the path's "If" after the dot has no bolt): the same
// button and three looks as the card's code row. In the designer a click opens (or first writes) it; in the step picker it
// only shows.
function actionCode(action: FlowActionDto, x: number, y: number, editable: boolean): SVGGElement {
  const running = Boolean(action.hasCode);
  const state = running ? "is-running" : action.codeFile ? "is-written" : "is-none";
  const group = svgElement("g", { class: `code-button is-action ${state}`, transform: `translate(${x} ${y - ACT_H / 2})` });
  if (editable) group.setAttribute("data-action-code", action.actionId ?? "");
  const what = t("flowDiagram.actionCodeWhat", { action: action.name ?? "" });
  const hint = svgElement("title");
  hint.textContent = running
    ? clickable(t("flowDiagram.codeRuns", { what }), editable ? t("flowDiagram.clickToOpen") : null)
    : !editable
      ? t("flowDiagram.codeNoneRuns", { what })
      : action.codeFile
        ? clickable(t("flowDiagram.codeWritten", { what }), t("flowDiagram.clickToOpen"))
        : clickable(t("flowDiagram.codeNone", { what }), t("flowDiagram.clickToAdd"));
  group.append(svgElement("rect", { width: String(ACT_W), height: String(ACT_H), rx: String(ACT_H / 2) }), boltPath(ACT_W / 2, ACT_H / 2), hint);
  return group;
}

// The flow page: a small bolt after a step's title when code runs there - on entering or leaving it, or one of its actions'.
function runningCode(card: Placed): SVGElement[] {
  const { node, width } = card;
  const actions = (node.actions ?? []).filter((a) => a.hasCode).map((a) => t("flowDiagram.runsActionCode", { action: a.name ?? "" }));
  const runs = [node.hasEnterCode ? t("flowDiagram.runsPreWork") : null, node.hasExitCode ? t("flowDiagram.runsPostWork") : null, ...actions].filter(Boolean);
  if (runs.length === 0) return [];
  const group = svgElement("g", { class: "code-flag", transform: `translate(${width - 22} 12)` });
  const hint = svgElement("title");
  hint.textContent = t("flowDiagram.runsCode", { what: runs.join(", ") });
  group.append(svgElement("circle", { cx: "8", cy: "8", r: "8" }), boltPath(8, 8), hint);
  return [group];
}

// A lightning bolt about 10 x 12 px, centred on (cx, cy).
function boltPath(cx: number, cy: number): SVGPathElement {
  return svgElement("path", {
    class: "code-bolt",
    d: `M ${cx + 1} ${cy - 6} L ${cx - 4} ${cy + 1} L ${cx - 0.5} ${cy + 1} L ${cx - 1.5} ${cy + 6} L ${cx + 4} ${cy - 1} L ${cx + 0.5} ${cy - 1} Z`,
  });
}

// A path's condition (C#): a code button on its first stretch, right after it leaves the port - the same
// button as a step's code row, the same three looks, but the word "If" alone (2026-12-02, owner: it only decides
// whether the path is followed; what the action does is the action's own code, the ⚡ in its tab). Filled: the
// condition runs; dashed: written, not running yet; grey: none (the designer only; a click adds it). In the designer
// a click opens (or first writes) the condition; elsewhere only a path that has one shows it.
function conditionMark(edge: FlowEdgeDto, start: number[], design: boolean, editable: boolean): SVGGElement {
  const running = Boolean(edge.hasCondition);
  const state = running ? "is-running" : edge.conditionFile ? "is-written" : "is-none";
  const mark = svgElement("g", {
    class: `code-button is-path ${state}`,
    transform: `translate(${start[0]! + IF_GAP} ${start[1]! - CODE_H / 2})`,
  });
  if (editable) {
    mark.setAttribute("data-path-code", edge.transitionId ?? "");
  } else if (design) {
    mark.setAttribute("data-path", edge.transitionId ?? "");
  }
  // Clickable: <bpm-zoom-view> must not take the press for panning the canvas.
  if (design) mark.setAttribute("data-interactive", "");
  const text = svgElement("text", { x: String(IF_W / 2), y: String(CODE_H / 2) });
  text.textContent = t("flowDiagram.if");
  const hint = svgElement("title");
  const what = t("flowDiagram.ifWhat");
  hint.textContent = running
    ? clickable(t("flowDiagram.ifRuns", { what }), editable ? t("flowDiagram.clickToOpen") : null)
    : edge.conditionFile
      ? clickable(t("flowDiagram.ifWritten", { what }), editable ? t("flowDiagram.clickToOpen") : null)
      : clickable(t("flowDiagram.ifNone", { what }), t("flowDiagram.clickToAddOneShort"));
  mark.append(svgElement("rect", { width: String(IF_W), height: String(CODE_H), rx: String(CODE_H / 2) }), text, hint);
  return mark;
}

function svgElement<K extends keyof SVGElementTagNameMap>(
  tag: K,
  attributes: Record<string, string> = {},
): SVGElementTagNameMap[K] {
  const el = document.createElementNS(SVG_NS, tag);
  for (const [name, value] of Object.entries(attributes)) {
    el.setAttribute(name, value);
  }
  return el;
}

customElements.define("bpm-flow", FlowDiagram);

declare global {
  interface HTMLElementTagNameMap {
    "bpm-flow": FlowDiagram;
  }
}
