import { apiUrl } from "../api/http.js";
import { textElement } from "../dom.js";
import { t } from "../i18n.js";
import { wireZoomButtons, type ZoomView } from "./zoom-view.js";
import type { TreeLinks, TreeRow } from "./tree.js";

// <bpm-diagram command="name" empty="…"> - a tree drawn top-down (boxes, lines entering each child from the top; its own
// drawing, not the organization chart's), inside a <bpm-zoom-view>: drag to pan, Ctrl+wheel or − / + / Fit to zoom (Sally, 2026-10-09). The
// rows come from the process's command (a page fills it, as <bpm-tree>): one node { id, title, text, badge, image, children }
// (image: a file the backend links; facts: { label, value, muted, strong } lines under the name, e.g. stock numbers - which
// one is muted or strong is the backend's), or null when there is nothing to draw (the empty text is shown). Here only drawing: a
// card is its image (an empty slot without one, so cards line up) with the badge on its corner, the title, the text; the
// top node has a navy band and frame, a node with children a cobalt top line, a leaf is plain. Siblings that have nothing under them hang in one column under their parent
// (many parts of one board stay narrow); otherwise they sit side by side. A node opens its first row link (the command's
// [RowAction]) - a link, so the keyboard reaches it and Enter opens it.

export interface DiagramNode extends TreeRow {
  id?: string;
  title?: string;
  text?: string;
  badge?: string;
  image?: { id?: string; name?: string; url?: string } | null;
  facts?: { label?: string; value?: string; muted?: boolean; strong?: boolean }[] | null;
  children?: DiagramNode[];
}

export class DiagramView extends HTMLElement {
  /** Draws the tree (null: the empty text), fitted to the box. links: the node's buttons; the first one opens it. */
  show(root: DiagramNode | null, links?: TreeLinks): void {
    if (root === null) {
      this.replaceChildren(textElement("p", this.getAttribute("empty") ?? t("diagram.nothing"), "diagram-empty"));
      return;
    }
    const bar = document.createElement("div");
    bar.className = "zoom-group diagram-zoom";
    bar.setAttribute("role", "group");
    bar.setAttribute("aria-label", t("zoom.zoom"));
    const level = textElement("button", "100%");
    level.dataset["zoom"] = "reset";
    level.title = t("zoom.backTo100");
    bar.append(zoomButton("out", "−", t("zoom.out")), level, zoomButton("in", "+", t("zoom.in")), zoomButton("fit", t("zoom.fit"), t("diagram.fitTree")));
    const view = document.createElement("bpm-zoom-view") as ZoomView;
    view.className = "zoom-surface diagram-view";
    const tree = document.createElement("ul");
    tree.className = "diagram-tree";
    tree.append(item(root, 0, links));
    view.append(tree);
    this.replaceChildren(bar, view);
    wireZoomButtons(view, bar, level);
    requestAnimationFrame(() => view.fit());
  }
}

function zoomButton(action: string, text: string, label: string): HTMLButtonElement {
  const button = textElement("button", text) as HTMLButtonElement;
  button.type = "button";
  button.dataset["zoom"] = action;
  button.setAttribute("aria-label", label);
  return button;
}

function item(node: DiagramNode, depth: number, links: TreeLinks | undefined): HTMLLIElement {
  const li = document.createElement("li");
  li.className = "diagram-item";
  const children = node.children ?? [];
  const link = links?.(node)[0];
  const box = link ? (document.createElement("a") as HTMLAnchorElement) : document.createElement("div");
  if (box instanceof HTMLAnchorElement && link) {
    box.href = link.href;
    box.title = `${link.label} ${node.title ?? ""}`.trim();
  }
  box.className = `diagram-node ${depth === 0 ? "is-root" : children.length > 0 ? "is-group" : "is-leaf"}`;
  const picture = document.createElement("div");
  picture.className = "diagram-picture";
  if (node.image?.url) {
    const image = document.createElement("img");
    image.src = apiUrl(node.image.url);
    image.alt = node.image.name ?? node.title ?? "";
    image.loading = "lazy";
    image.draggable = false;
    picture.append(image);
  }
  if (node.badge) picture.append(textElement("span", node.badge, "diagram-badge"));
  box.append(picture, textElement("strong", node.title ?? "", "diagram-title"));
  if (node.text) {
    const text = textElement("span", node.text, "diagram-text");
    text.title = node.text;
    box.append(text);
  }
  if (node.facts && node.facts.length > 0) {
    const facts = document.createElement("dl");
    facts.className = "diagram-facts";
    for (const fact of node.facts) {
      const line = document.createElement("div");
      line.className = `diagram-fact${fact.muted ? " is-muted" : ""}${fact.strong ? " is-strong" : ""}`;
      line.append(textElement("dt", fact.label ?? ""), textElement("dd", fact.value ?? ""));
      facts.append(line);
    }
    box.append(facts);
  }
  li.append(box);
  if (children.length > 0) {
    const leaves = children.length > 1 && children.every((c) => (c.children ?? []).length === 0);
    const list = document.createElement("ul");
    list.className = leaves ? "diagram-column" : "diagram-children";
    list.append(...children.map((c) => item(c, depth + 1, links)));
    li.append(list);
  }
  return li;
}

customElements.define("bpm-diagram", DiagramView);

declare global {
  interface HTMLElementTagNameMap {
    "bpm-diagram": DiagramView;
  }
}
