// <bpm-zoom-view> is a scroll area that can zoom and pan its first child. It knows nothing about
// what it shows, so any large drawing (org chart, flow) can sit inside it.
//   - scrollbars move the content; dragging empty space pans it
//   - Ctrl+wheel (and touchpad pinch) zooms around the pointer
//   - zoomIn / zoomOut / reset / fit are called by the page's toolbar
// CSS `zoom` is used instead of a transform so scroll size and drag-and-drop hit testing stay correct.
// Every zoom change dispatches a "zoomchange" event; `zoom` holds the current factor.

const MIN = 0.1;
const MAX = 2;
const STEP = 1.25;
// Pointer down on these starts their own interaction (click, HTML5 drag), never a pan. Focusable
// elements and anything marked data-interactive (e.g. a clickable path in a drawing) count too.
const INTERACTIVE = "[draggable='true'], [data-action], [data-interactive], [tabindex], button, a, input, select, textarea";

interface Point {
  x: number;
  y: number;
}

export class ZoomView extends HTMLElement {
  #zoom = 1;
  #pan: { start: Point; scroll: Point } | null = null;

  get zoom(): number {
    return this.#zoom;
  }

  connectedCallback(): void {
    this.addEventListener("wheel", this.#onWheel, { passive: false });
    this.addEventListener("pointerdown", this.#onPointerDown);
    this.addEventListener("pointermove", this.#onPointerMove);
    this.addEventListener("pointerup", this.#endPan);
    this.addEventListener("pointercancel", this.#endPan);
  }

  zoomIn(): void {
    this.#setZoom(this.#zoom * STEP);
  }

  zoomOut(): void {
    this.#setZoom(this.#zoom / STEP);
  }

  reset(): void {
    this.#setZoom(1);
  }

  // Shows the whole content, never enlarging it past 100%.
  fit(): void {
    const width = this.scrollWidth / this.#zoom;
    const height = this.scrollHeight / this.#zoom;
    this.#setZoom(Math.min(1, this.clientWidth / width, this.clientHeight / height));
    this.scrollTo(0, 0);
  }

  // Keeps the content point under `anchor` (view coordinates) in place while zooming.
  #setZoom(value: number, anchor: Point = { x: this.clientWidth / 2, y: this.clientHeight / 2 }): void {
    const content = this.firstElementChild;
    const next = Math.min(MAX, Math.max(MIN, Math.round(value * 100) / 100));
    if (!(content instanceof HTMLElement) || next === this.#zoom) {
      return;
    }
    const x = (this.scrollLeft + anchor.x) / this.#zoom;
    const y = (this.scrollTop + anchor.y) / this.#zoom;
    this.#zoom = next;
    content.style.zoom = String(next);
    this.scrollLeft = x * next - anchor.x;
    this.scrollTop = y * next - anchor.y;
    this.dispatchEvent(new Event("zoomchange"));
  }

  #onWheel = (event: WheelEvent): void => {
    if (!event.ctrlKey) {
      return; // plain wheel scrolls
    }
    event.preventDefault();
    const box = this.getBoundingClientRect();
    this.#setZoom(this.#zoom * (event.deltaY < 0 ? 1.1 : 1 / 1.1), { x: event.clientX - box.left, y: event.clientY - box.top });
  };

  #onPointerDown = (event: PointerEvent): void => {
    if (event.button !== 0 || !(event.target instanceof Element) || event.target.closest(INTERACTIVE) !== null) {
      return;
    }
    this.#pan = { start: { x: event.clientX, y: event.clientY }, scroll: { x: this.scrollLeft, y: this.scrollTop } };
    this.setPointerCapture(event.pointerId);
    this.classList.add("is-panning");
  };

  #onPointerMove = (event: PointerEvent): void => {
    if (this.#pan === null) {
      return;
    }
    this.scrollLeft = this.#pan.scroll.x - (event.clientX - this.#pan.start.x);
    this.scrollTop = this.#pan.scroll.y - (event.clientY - this.#pan.start.y);
  };

  #endPan = (): void => {
    this.#pan = null;
    this.classList.remove("is-panning");
  };
}

/** Ties a toolbar's zoom buttons (data-zoom="in|out|reset|fit") and its percentage label to a view. */
export function wireZoomButtons(view: ZoomView, buttons: Element, label: HTMLElement): void {
  const actions: Record<string, () => void> = {
    in: () => view.zoomIn(),
    out: () => view.zoomOut(),
    reset: () => view.reset(),
    fit: () => view.fit(),
  };
  buttons.addEventListener("click", (event) => {
    const button = event.target instanceof Element ? event.target.closest<HTMLElement>("[data-zoom]") : null;
    actions[button?.dataset["zoom"] ?? ""]?.();
  });
  view.addEventListener("zoomchange", () => {
    label.textContent = `${Math.round(view.zoom * 100)}%`;
  });
}

customElements.define("bpm-zoom-view", ZoomView);
