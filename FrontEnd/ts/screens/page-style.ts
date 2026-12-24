// The page designer's styles: one block of page.css the designer owns, every other line of the file
// is the author's and is kept as it is. The block holds one rule per styled element, found by its
// data-bpm-id, plus one for the page itself:
//
//   /* bpm:designer begin - written by the page designer; your own CSS goes outside this block */
//   .bpm-page-root { background: var(--color-canvas); }
//   .bpm-page-root [data-bpm-id="h1x2"] { color: var(--color-cobalt); font-size: var(--text-heading-sm); }
//   /* bpm:designer end */
//
// A rule's declarations the settings panel knows become settings; any other declaration (written
// by hand inside the block) is kept with the rule. This module is the only place that knows the
// CSS a setting writes (SSOT): the panel, the canvas, the preview and the saved file all go through it.

import type { TextKey } from "../i18n.js";

export type StyleKey =
  | "color"
  | "size"
  | "weight"
  | "align"
  | "italic"
  | "background"
  | "paddingTop"
  | "paddingRight"
  | "paddingBottom"
  | "paddingLeft"
  | "marginTop"
  | "marginRight"
  | "marginBottom"
  | "marginLeft"
  | "borderTop"
  | "borderRight"
  | "borderBottom"
  | "borderLeft"
  | "borderColor"
  | "radius"
  | "shadow"
  | "width";

/** The four sides, in CSS order (a box's margin and padding are set per side). */
export const SIDES = ["Top", "Right", "Bottom", "Left"] as const;

export type SidePrefix = "margin" | "padding" | "border";

/** The four keys of "margin", "padding" or "border" (its width per side). */
export function sideKeys(prefix: SidePrefix): StyleKey[] {
  return SIDES.map((side) => `${prefix}${side}` as StyleKey);
}

export type Style = Partial<Record<StyleKey, string>>;

/** A choice of a setting: what the panel shows (a text key: the panel says it in the screens' language), the value kept in the style, the CSS value written. */
export interface Choice {
  label: TextKey;
  value: string;
}

/** The product's colours offered first (written as var(--...), so a rebrand carries over). */
export const PALETTE: readonly Choice[] = [
  { label: "pageStyle.navy", value: "var(--color-primary)" },
  { label: "pageStyle.cobalt", value: "var(--color-cobalt)" },
  { label: "pageStyle.accent", value: "var(--color-accent)" },
  { label: "pageStyle.accentSoft", value: "var(--color-accent-soft)" },
  { label: "pageStyle.text", value: "var(--color-text-body)" },
  { label: "pageStyle.muted", value: "var(--color-text-muted)" },
  { label: "pageStyle.white", value: "var(--color-surface)" },
  { label: "pageStyle.canvas", value: "var(--color-canvas)" },
  { label: "pageStyle.border", value: "var(--color-border-hover)" },
  { label: "pageStyle.green", value: "var(--status-completed)" },
  { label: "pageStyle.greenSoft", value: "var(--status-completed-bg)" },
  { label: "pageStyle.amber", value: "var(--status-pending)" },
  { label: "pageStyle.amberSoft", value: "var(--status-pending-bg)" },
  { label: "pageStyle.red", value: "var(--status-overdue)" },
  { label: "pageStyle.redSoft", value: "var(--status-overdue-bg)" },
  { label: "pageStyle.blueSoft", value: "var(--status-running-bg)" },
];

/**
 * A setting set with a slider, from 0 (not set: nothing is written) up: the number goes into the
 * CSS as it is, with its unit ("font-size: 18px"), so the file reads and edits plainly.
 */
export interface Scale {
  min: number;
  max: number;
  step: number;
  unit: string;
}

export const SCALES: Partial<Record<StyleKey, Scale>> = {
  size: { min: 0, max: 64, step: 1, unit: "px" },
  weight: { min: 0, max: 900, step: 100, unit: "" },
  paddingTop: { min: 0, max: 64, step: 1, unit: "px" },
  paddingRight: { min: 0, max: 64, step: 1, unit: "px" },
  paddingBottom: { min: 0, max: 64, step: 1, unit: "px" },
  paddingLeft: { min: 0, max: 64, step: 1, unit: "px" },
  marginTop: { min: 0, max: 96, step: 1, unit: "px" },
  marginRight: { min: 0, max: 96, step: 1, unit: "px" },
  marginBottom: { min: 0, max: 96, step: 1, unit: "px" },
  marginLeft: { min: 0, max: 96, step: 1, unit: "px" },
  borderTop: { min: 0, max: 10, step: 1, unit: "px" },
  borderRight: { min: 0, max: 10, step: 1, unit: "px" },
  borderBottom: { min: 0, max: 10, step: 1, unit: "px" },
  borderLeft: { min: 0, max: 10, step: 1, unit: "px" },
  radius: { min: 0, max: 40, step: 1, unit: "px" },
  width: { min: 0, max: 1600, step: 10, unit: "px" },
};

/** A slider's number as a style value ("" at 0: the setting is cleared). */
export function scaled(key: StyleKey, amount: number): string {
  return amount <= 0 ? "" : `${amount}${SCALES[key]?.unit ?? ""}`;
}

/** A style value as a slider's number (a value it cannot show, e.g. var(--...), reads as 0). */
export function amountOf(value: string | undefined): number {
  const amount = Number.parseFloat(value ?? "");
  return Number.isFinite(amount) ? amount : 0;
}

export const ALIGNS: readonly Choice[] = [
  { label: "pageStyle.left", value: "left" },
  { label: "pageStyle.center", value: "center" },
  { label: "pageStyle.right", value: "right" },
];
export const SHADOWS: readonly Choice[] = [
  { label: "common.none", value: "none" },
  { label: "pageStyle.soft", value: "var(--shadow-1)" },
  { label: "pageStyle.raised", value: "var(--shadow-2)" },
];
type BorderKey = "borderTop" | "borderRight" | "borderBottom" | "borderLeft" | "borderColor";

// Each setting's CSS property; the border is written from its widths per side and its colour.
const PROPERTIES: Record<Exclude<StyleKey, BorderKey>, string> = {
  color: "color",
  size: "font-size",
  weight: "font-weight",
  align: "text-align",
  italic: "font-style",
  background: "background",
  paddingTop: "padding-top",
  paddingRight: "padding-right",
  paddingBottom: "padding-bottom",
  paddingLeft: "padding-left",
  marginTop: "margin-top",
  marginRight: "margin-right",
  marginBottom: "margin-bottom",
  marginLeft: "margin-left",
  radius: "border-radius",
  shadow: "box-shadow",
  width: "max-width",
};
const BORDER_DEFAULT = "var(--color-border-hover)";

/** A style as CSS declarations ("color: …; font-size: …"). */
export function declarations(style: Style): string[] {
  const out: string[] = [];
  for (const [key, property] of Object.entries(PROPERTIES) as [keyof typeof PROPERTIES, string][]) {
    const value = style[key];
    if (value) out.push(`${property}: ${value}`);
  }
  // One "border" when the four sides are alike, else one line per side that has a width.
  const colour = style.borderColor || BORDER_DEFAULT;
  const widths = sideKeys("border").map((k) => style[k]);
  if (widths[0] && widths.every((w) => w === widths[0])) out.push(`border: ${widths[0]} solid ${colour}`);
  else SIDES.forEach((side, i) => widths[i] && out.push(`border-${side.toLowerCase()}: ${widths[i]} solid ${colour}`));
  if (style.width && style.width !== "none") out.push("margin-left: auto", "margin-right: auto");
  return out;
}

interface Rule {
  style: Style;
  /** Declarations written by hand that no setting stands for: kept as they are. */
  extra: string[];
}

const BEGIN = "/* bpm:designer begin - written by the page designer; your own CSS goes outside this block */";
const END = "/* bpm:designer end */";
const PAGE = "page"; // the page's own rule (.bpm-page-root)

/** page.css as the designer sees it: the author's text around one block of rules it writes. */
export class PageStyles {
  private readonly before: string;
  private readonly after: string;
  private readonly rules = new Map<string, Rule>();

  constructor(text: string | null | undefined) {
    const source = text ?? "";
    const start = source.indexOf("/* bpm:designer begin");
    const end = start < 0 ? -1 : source.indexOf(END, start);
    if (start < 0 || end < 0) {
      this.before = source;
      this.after = "";
      return;
    }
    this.before = source.slice(0, start);
    this.after = source.slice(end + END.length);
    const block = source.slice(start, end);
    const rule = /\.bpm-page-root(?:\s+\[data-bpm-id="([^"]+)"\])?\s*\{([^}]*)\}/g;
    for (const match of block.matchAll(rule)) this.rules.set(match[1] ?? PAGE, read(match[2] ?? ""));
  }

  /** The element's style (id: its data-bpm-id; null: the page). */
  get(id: string | null): Style {
    return { ...(this.rules.get(id ?? PAGE)?.style ?? {}) };
  }

  /** Whether the block has a rule for this element id (one left for an element no longer on the page counts too). */
  has(id: string): boolean {
    return this.rules.has(id);
  }

  /**
   * Takes an element's rule out of the block, its hand-written declarations too: the element left the page (removed, or its
   * field deleted), and a rule left behind would style a new element given the same id.
   */
  drop(id: string): void {
    this.rules.delete(id);
  }

  /** Sets one setting ("" removes it). */
  set(id: string | null, key: StyleKey, value: string): void {
    const rule = this.rules.get(id ?? PAGE) ?? { style: {}, extra: [] };
    if (value) rule.style[key] = value;
    else delete rule.style[key];
    if (Object.keys(rule.style).length === 0 && rule.extra.length === 0) this.rules.delete(id ?? PAGE);
    else this.rules.set(id ?? PAGE, rule);
  }

  /** The whole page.css: the author's text with the designer's block (added at the end the first time). */
  toString(): string {
    const block = this.rules.size === 0 ? "" : `${BEGIN}\n${[...this.rules].map(([id, r]) => ruleText(selector(id), r)).join("\n")}\n${END}`;
    if (block === "") return (this.before + this.after).replace(/\n{3,}/g, "\n\n");
    const before = this.before === "" ? "" : `${this.before.replace(/\s*$/, "")}\n\n`;
    return `${before}${block}${this.after === "" ? "\n" : this.after}`;
  }

  /**
   * The whole page.css as it applies inside another element (the designer's canvas draws the page there): the author's rules
   * and the designer's block kept to that element's insides - a rule written for the whole document too -, a module's
   * shared stylesheet (@import) first, where CSS takes it. The canvas looks as the page does, and the designer around it
   * does not take the page's styles.
   */
  within(root: string): string {
    const { imports, rest } = splitImports(this.toString());
    return `${imports}@scope (${root}) {\n${rest}\n}\n`;
  }
}

// The @import (and @charset) lines at the top of a stylesheet, which must come before every rule, and the rest.
function splitImports(css: string): { imports: string; rest: string } {
  const head = /^(?:\s+|\/\*[\s\S]*?\*\/|@(?:charset|import)\s+(?:url\([^)]*\)|"[^"]*"|'[^']*')[^;]*;)*/.exec(css)?.[0] ?? "";
  const imports = [...head.matchAll(/@(?:charset|import)\s+(?:url\([^)]*\)|"[^"]*"|'[^']*')[^;]*;/g)].map((m) => `${m[0]}\n`).join("");
  return { imports, rest: css.slice(head.length) };
}

function selector(id: string): string {
  return id === PAGE ? ".bpm-page-root" : `.bpm-page-root [data-bpm-id="${id}"]`;
}

function ruleText(selectorText: string, rule: Rule): string {
  return `${selectorText} { ${[...declarations(rule.style), ...rule.extra].join("; ")}; }`;
}

// Declarations back into settings; those no setting stands for stay as written.
function read(body: string): Rule {
  const style: Style = {};
  const extra: string[] = [];
  const byProperty = new Map(Object.entries(PROPERTIES).map(([key, property]) => [property, key as StyleKey]));
  for (const part of body.split(";").map((p) => p.trim()).filter(Boolean)) {
    const colon = part.indexOf(":");
    const property = part.slice(0, colon).trim().toLowerCase();
    const value = part.slice(colon + 1).trim();
    const key = byProperty.get(property);
    if ((property === "margin-left" || property === "margin-right") && value === "auto") continue; // written with width
    if (key) style[key] = value;
    else if (property === "margin" || property === "padding") {
      // The short form (1-4 values, CSS order) spread over the four sides.
      const [top, right = top, bottom = top, left = right] = value.split(/\s+/);
      sideKeys(property).forEach((side, i) => (style[side] = [top, right, bottom, left][i]!));
    } else if (/^border(-(top|right|bottom|left))?$/.test(property) && !value.startsWith("none")) {
      // "border: 2px solid <colour>" (all sides) or "border-top: ..." (one side).
      const [width = "1px", , ...colour] = value.split(/\s+/);
      const side = property.split("-")[1];
      const keys = side ? [`border${side[0]!.toUpperCase()}${side.slice(1)}` as StyleKey] : sideKeys("border");
      for (const k of keys) style[k] = width;
      if (colour.length > 0 && colour.join(" ") !== BORDER_DEFAULT) style.borderColor = colour.join(" ");
    } else extra.push(part);
  }
  return { style, extra };
}

/** A new short id for an element's style (data-bpm-id). */
export function newStyleId(taken: (id: string) => boolean): string {
  for (;;) {
    const id = Math.random().toString(36).slice(2, 6);
    if (/^[a-z]/.test(id) && !taken(id)) return id;
  }
}
