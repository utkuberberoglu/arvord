// The work tracker's rich text (2026-11-06, the work tracking plan's P2; the backend's RichText is the reference): a ticket's
// description and its comments. The one model module: the document's types, reading a stored text (a document, or plain
// text as every text was before), writing it, what it holds (mentions, pictures, words), drawing it, and reading a DOM back
// into it (the editor's surface, or pasted HTML) - keeping only what the format allows.
//
// A stored text is one of two things: a document of our own - JSON, {"v":1,"blocks":[...]} - or plain text (anything else:
// paragraphs apart by an empty line, a new line inside one a line break, <@person-Id> a mention). The backend keeps a
// document of plain paragraphs as that plain text, so every reader takes both.
//
// Nothing stored ever goes into innerHTML: the view is built with createElement and textContent, and a link is only ever
// http, https or mailto. The DOM a document is drawn as is defined here (render) and read here (fromDom): its tags, and the
// data attributes the editor reads too - data-mention (a person's chip), data-file (a picture), data-tone (a panel),
// data-list="check" with data-checked on its items, data-lang (a code block's language).
import { apiUrl } from "./api/http.js";
import { linkedText, textElement } from "./dom.js";
import { t, type TextKey } from "./i18n.js";

// ---- The document ----------------------------------------------------------------------------------------------------

export type Mark = "b" | "i" | "s" | "u" | "code";
export type ListStyle = "bullet" | "number" | "check";
export type Tone = "info" | "note" | "success" | "warning" | "error";

export const TONES: readonly Tone[] = ["info", "note", "success", "warning", "error"];
const TONE_NAMES: Readonly<Record<Tone, TextKey>> = {
  info: "richText.info", note: "richText.note", success: "richText.success", warning: "richText.warning", error: "richText.error",
};
/** A panel's tone as people read it, in the screens' language. */
export const toneName = (tone: Tone): string => t(TONE_NAMES[tone]);
/** A table's size at most (the backend refuses more). */
export const MAX_ROWS = 50;
export const MAX_COLUMNS = 20;
/** How deep blocks may sit in each other (a list in a panel in a quote...): the backend refuses more. */
export const MAX_DEPTH = 6;

const MARKS: readonly Mark[] = ["b", "i", "s", "u", "code"];
const LIST_STYLES: readonly ListStyle[] = ["bullet", "number", "check"];

export interface TextRun {
  text: string;
  /** Sorted, each once. */
  marks?: Mark[];
  /** An http, https or mailto address. */
  link?: string;
}
export interface Mention {
  /** The person's Id, lower case. */
  mention: string;
}
export interface LineBreak {
  br: true;
}
export type Inline = TextRun | Mention | LineBreak;

export interface ParagraphBlock { type: "paragraph"; content: Inline[] }
export interface HeadingBlock { type: "heading"; level: 1 | 2 | 3; content: Inline[] }
export interface ListItem { checked?: boolean; blocks: Block[] }
export interface ListBlock { type: "list"; style: ListStyle; items: ListItem[] }
export interface QuoteBlock { type: "quote"; blocks: Block[] }
export interface CodeBlock { type: "code"; lang?: string; text: string }
export interface PanelBlock { type: "panel"; tone: Tone; blocks: Block[] }
export interface RuleBlock { type: "rule" }
export interface TableCell { blocks: Block[] }
export interface TableBlock { type: "table"; header: boolean; rows: TableCell[][] }
export interface ImageBlock { type: "image"; file: string }
export type Block = ParagraphBlock | HeadingBlock | ListBlock | QuoteBlock | CodeBlock | PanelBlock | RuleBlock | TableBlock | ImageBlock;

export interface RichDoc {
  v: 1;
  blocks: Block[];
}

/** People by Id with their names (TicketDto.mentions, the people one may mention). */
export type People = readonly { id?: string; name?: string | null }[];

/** A picture a text may show: one of the ticket's attached pictures (its link is the server's, through apiUrl). */
export interface RichPicture {
  id: string;
  url: string;
  name: string;
}

export const isMention = (inline: Inline): inline is Mention => "mention" in inline;
export const isBreak = (inline: Inline): inline is LineBreak => "br" in inline;
export const isText = (inline: Inline): inline is TextRun => "text" in inline;

const GUID = /^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/i;
const MENTION_TOKEN = /<@([0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{12})>/g;
const LANGUAGE = /^[a-z0-9#+.-]+$/;

const empty = (): RichDoc => ({ v: 1, blocks: [] });
const isTone = (value: unknown): value is Tone => TONES.includes(value as Tone);
const isMark = (value: unknown): value is Mark => MARKS.includes(value as Mark);
const isListStyle = (value: unknown): value is ListStyle => LIST_STYLES.includes(value as ListStyle);

/** Whether a stored text is a document (else it is plain text). */
export function isDocument(stored: string | null | undefined): boolean {
  return typeof stored === "string" && stored.trimStart().startsWith('{"v"');
}

/** Whether a link may stand in a text: an http, https or mailto address. */
export function safeLink(link: string): boolean {
  try {
    const protocol = new URL(link.trim()).protocol;
    return protocol === "http:" || protocol === "https:" || protocol === "mailto:";
  } catch {
    return false;
  }
}

/** A code block's language as it is kept: a short lower-case name, or none. */
function languageOf(value: string | null | undefined): string | undefined {
  const lang = (value ?? "").trim().toLowerCase();
  return lang.length > 0 && lang.length <= 30 && LANGUAGE.test(lang) ? lang : undefined;
}

// ---- Reading a stored text ------------------------------------------------------------------------------------------

/** A stored text as a document: itself (read defensively), or its plain text made one. Empty: no blocks. */
export function parse(stored: string | null | undefined): RichDoc {
  if (!stored) return empty();
  if (isDocument(stored)) {
    try {
      const json: unknown = JSON.parse(stored);
      if (isObject(json)) return { v: 1, blocks: readBlocks(json["blocks"], 1) };
    } catch {
      // not ours after all: read as plain text
    }
  }
  return fromPlainText(stored);
}

/** A plain text as a document (the backend's FromPlainText): a paragraph per run of lines, a line break inside, <@Id> a mention. */
export function fromPlainText(text: string): RichDoc {
  const blocks: Block[] = [];
  for (const part of text.replace(/\r\n/g, "\n").trim().split(/\n[ \t]*\n/)) {
    if (part.trim() === "") continue;
    const content: Inline[] = [];
    part.split("\n").forEach((line, index) => {
      if (index > 0) content.push({ br: true });
      let at = 0;
      for (const match of line.matchAll(MENTION_TOKEN)) {
        const start = match.index ?? 0;
        if (start > at) content.push({ text: line.slice(at, start) });
        content.push({ mention: (match[1] ?? "").toLowerCase() });
        at = start + match[0].length;
      }
      if (at < line.length) content.push({ text: line.slice(at) });
    });
    blocks.push({ type: "paragraph", content });
  }
  return { v: 1, blocks };
}

type Json = Record<string, unknown>;
const isObject = (value: unknown): value is Json => typeof value === "object" && value !== null && !Array.isArray(value);
const listOf = (value: unknown): unknown[] => (Array.isArray(value) ? value : []);

function readBlocks(value: unknown, depth: number): Block[] {
  if (depth > MAX_DEPTH) return [];
  return listOf(value).flatMap((item) => {
    const block = isObject(item) ? readBlock(item, depth) : null;
    return block === null ? [] : [block];
  });
}

function readBlock(block: Json, depth: number): Block | null {
  switch (block["type"]) {
    case "paragraph":
      return { type: "paragraph", content: readInlines(block["content"]) };
    case "heading": {
      const level = block["level"];
      return level === 1 || level === 2 || level === 3 ? { type: "heading", level, content: readInlines(block["content"]) } : null;
    }
    case "list": {
      const style = block["style"];
      if (!isListStyle(style)) return null;
      const items = listOf(block["items"]).filter(isObject).map((item): ListItem => {
        const blocks = readBlocks(item["blocks"], depth + 1);
        return style === "check" ? { checked: item["checked"] === true, blocks } : { blocks };
      });
      return items.length > 0 ? { type: "list", style, items } : null;
    }
    case "quote":
      return { type: "quote", blocks: readBlocks(block["blocks"], depth + 1) };
    case "panel": {
      const tone = block["tone"];
      return isTone(tone) ? { type: "panel", tone, blocks: readBlocks(block["blocks"], depth + 1) } : null;
    }
    case "code": {
      const lang = typeof block["lang"] === "string" ? languageOf(block["lang"]) : undefined;
      const text = typeof block["text"] === "string" ? block["text"] : "";
      return lang ? { type: "code", lang, text } : { type: "code", text };
    }
    case "rule":
      return { type: "rule" };
    case "table": {
      const rows = listOf(block["rows"])
        .map((row) => listOf(row).filter(isObject).map((cell): TableCell => ({ blocks: readBlocks(cell["blocks"], depth + 1) })))
        .filter((row) => row.length > 0);
      return rows.length > 0 ? { type: "table", header: block["header"] === true, rows } : null;
    }
    case "image": {
      const file = block["file"];
      return typeof file === "string" && GUID.test(file) ? { type: "image", file: file.toLowerCase() } : null;
    }
    default:
      return null;
  }
}

function readInlines(value: unknown): Inline[] {
  return listOf(value).flatMap((item): Inline[] => {
    if (!isObject(item)) return [];
    const mention = item["mention"];
    if (typeof mention === "string") return GUID.test(mention) ? [{ mention: mention.toLowerCase() }] : [];
    if (item["br"] === true) return [{ br: true }];
    const text = item["text"];
    if (typeof text !== "string" || text === "") return [];
    const link = item["link"];
    return [runOf(text, listOf(item["marks"]).filter(isMark), typeof link === "string" && safeLink(link) ? link.trim() : null)];
  });
}

// A text run in its one form: marks sorted and each once (as the backend writes them), the link only when there is one.
function runOf(text: string, marks: readonly Mark[], link: string | null): TextRun {
  const run: TextRun = { text };
  if (marks.length > 0) run.marks = [...new Set(marks)].sort();
  if (link) run.link = link;
  return run;
}

// ---- Writing --------------------------------------------------------------------------------------------------------

/** The document as it is sent: JSON in the order the backend writes it, nothing but what the format holds. */
export function serialize(doc: RichDoc): string {
  return JSON.stringify({ v: 1, blocks: doc.blocks.map(writeBlock) });
}

function writeBlock(block: Block): unknown {
  switch (block.type) {
    case "paragraph":
      return { type: "paragraph", content: block.content.map(writeInline) };
    case "heading":
      return { type: "heading", level: block.level, content: block.content.map(writeInline) };
    case "list":
      return {
        type: "list", style: block.style,
        items: block.items.map((item) => (block.style === "check"
          ? { checked: item.checked === true, blocks: item.blocks.map(writeBlock) }
          : { blocks: item.blocks.map(writeBlock) })),
      };
    case "quote":
      return { type: "quote", blocks: block.blocks.map(writeBlock) };
    case "code":
      return block.lang ? { type: "code", lang: block.lang, text: block.text } : { type: "code", text: block.text };
    case "panel":
      return { type: "panel", tone: block.tone, blocks: block.blocks.map(writeBlock) };
    case "rule":
      return { type: "rule" };
    case "table":
      return { type: "table", header: block.header, rows: block.rows.map((row) => row.map((cell) => ({ blocks: cell.blocks.map(writeBlock) }))) };
    case "image":
      return { type: "image", file: block.file };
  }
}

function writeInline(inline: Inline): unknown {
  if (isMention(inline)) return { mention: inline.mention };
  if (isBreak(inline)) return { br: true };
  return runOf(inline.text, inline.marks ?? [], inline.link ?? null);
}

// ---- What a document holds ------------------------------------------------------------------------------------------

/** Whether there is nothing in it: only paragraphs, and those of white space and line breaks at most. */
export function isEmpty(doc: RichDoc): boolean {
  return doc.blocks.every((block) => block.type === "paragraph"
    && block.content.every((inline) => isBreak(inline) || (isText(inline) && inline.text.trim() === "")));
}

/** The people it mentions (each once, lower case), wherever they sit - a table, a list, a panel. */
export function mentionsOf(doc: RichDoc): string[] {
  const found = new Set<string>();
  for (const block of allBlocks(doc.blocks)) for (const inline of contentOf(block)) if (isMention(inline)) found.add(inline.mention);
  return [...found];
}

/** The files it shows (its pictures), each once. */
export function filesOf(doc: RichDoc): string[] {
  const found = new Set<string>();
  for (const block of allBlocks(doc.blocks)) if (block.type === "image") found.add(block.file);
  return [...found];
}

/**
 * The text as people read it, without its look (the backend's PlainOf): its words, a mention as "@Name", a line per block,
 * a code block's text, a table's and a list's words too; pictures and dividers are left out. For one-line previews and the
 * history (never the stored form).
 */
export function plainOf(doc: RichDoc, names: People = []): string {
  const known = nameMap(names);
  let plain = "";
  const write = (blocks: readonly Block[]): void => {
    for (const block of blocks) {
      if (block.type === "code") {
        plain += `${block.text}\n`;
        continue;
      }
      if (block.type === "image" || block.type === "rule") continue;
      if (block.type === "paragraph" || block.type === "heading") {
        for (const inline of block.content) {
          plain += isMention(inline) ? `@${known.get(inline.mention) ?? t("richText.unknown")}` : isBreak(inline) ? "\n" : inline.text;
        }
        plain += "\n";
      }
      for (const inner of childrenOf(block)) write(inner);
    }
  };
  write(doc.blocks);
  return plain.trim();
}

function* allBlocks(blocks: readonly Block[]): Generator<Block> {
  for (const block of blocks) {
    yield block;
    for (const inner of childrenOf(block)) yield* allBlocks(inner);
  }
}

// The block lists inside a block: a quote's, a panel's, each list item's, each table cell's.
function childrenOf(block: Block): Block[][] {
  switch (block.type) {
    case "quote":
    case "panel":
      return [block.blocks];
    case "list":
      return block.items.map((item) => item.blocks);
    case "table":
      return block.rows.flatMap((row) => row.map((cell) => cell.blocks));
    default:
      return [];
  }
}

function contentOf(block: Block): readonly Inline[] {
  return block.type === "paragraph" || block.type === "heading" ? block.content : [];
}

function nameMap(people: People): Map<string, string> {
  return new Map(people.filter((p) => p.id).map((p) => [(p.id ?? "").toLowerCase(), p.name ?? t("richText.unknown")]));
}

// ---- Drawing --------------------------------------------------------------------------------------------------------

export interface RenderContext {
  /** The names of the people it mentions (TicketDto.mentions); one not known reads "@Unknown". */
  names?: People;
  /** The reader: their own mentions stand out. */
  me?: string;
  /** A picture it shows, by its file's Id (the ticket's attached pictures); none: a quiet "Image removed". */
  file?: (id: string) => RichPicture | null | undefined;
  /** Drawn for the editor: mentions and pictures are atoms, nothing opens, a check list's boxes are the editor's. */
  editing?: boolean;
}

interface Scene {
  names: Map<string, string>;
  me: string;
  file: (id: string) => RichPicture | null | undefined;
  editing: boolean;
}

const MARK_TAGS: Readonly<Record<Mark, keyof HTMLElementTagNameMap>> = { b: "strong", i: "em", s: "s", u: "u", code: "code" };
// A run's marks from the inside out (a link around them all).
const WRAP_ORDER: readonly Mark[] = ["code", "s", "u", "i", "b"];

/** The document drawn: one element per block (createElement and textContent only). */
export function render(doc: RichDoc, ctx: RenderContext = {}): HTMLElement[] {
  const scene: Scene = {
    names: nameMap(ctx.names ?? []),
    me: (ctx.me ?? "").toLowerCase(),
    file: ctx.file ?? (() => null),
    editing: ctx.editing === true,
  };
  return drawBlocks(doc.blocks, scene);
}

function drawBlocks(blocks: readonly Block[], scene: Scene): HTMLElement[] {
  return blocks.map((block) => drawBlock(block, scene));
}

function drawBlock(block: Block, scene: Scene): HTMLElement {
  switch (block.type) {
    case "paragraph":
      return withInlines(document.createElement("p"), block.content, scene);
    case "heading":
      return withInlines(document.createElement(`h${block.level}`), block.content, scene);
    case "list": {
      const list = document.createElement(block.style === "number" ? "ol" : "ul");
      list.className = "rich-list";
      if (block.style === "check") list.dataset["list"] = "check";
      for (const item of block.items) {
        const entry = document.createElement("li");
        if (block.style === "check") {
          entry.dataset["checked"] = String(item.checked === true);
          // The view's box is a real one, read only; the editor draws its own (a click on it ticks it).
          if (!scene.editing) {
            const box = document.createElement("input");
            box.type = "checkbox";
            box.disabled = true;
            box.defaultChecked = item.checked === true;
            box.setAttribute("aria-label", t("richText.done"));
            entry.append(box);
          }
        }
        flow(entry, item.blocks, scene);
        list.append(entry);
      }
      return list;
    }
    case "quote": {
      const quote = document.createElement("blockquote");
      quote.className = "rich-quote";
      quote.append(...drawBlocks(block.blocks, scene));
      return quote;
    }
    case "code": {
      const pre = document.createElement("pre");
      pre.className = "rich-code";
      if (block.lang) pre.dataset["lang"] = block.lang;
      // A last empty line needs a new line after it to be seen (and a caret to go there); reading drops it again.
      const text = block.text === "" || block.text.endsWith("\n") ? `${block.text}\n` : block.text;
      if (scene.editing) pre.textContent = text;
      else pre.append(textElement("code", text));
      return pre;
    }
    case "panel": {
      const panel = document.createElement("div");
      panel.className = "rich-panel";
      panel.dataset["tone"] = block.tone;
      panel.setAttribute("role", "note");
      panel.setAttribute("aria-label", toneName(block.tone));
      panel.append(...drawBlocks(block.blocks, scene));
      return panel;
    }
    case "rule": {
      const rule = document.createElement("hr");
      rule.className = "rich-rule";
      return rule;
    }
    case "table":
      return drawTable(block, scene);
    case "image":
      return drawImage(block, scene);
  }
}

// A list item's or a table cell's blocks: its first paragraph's words stand in it directly (as a browser writes them),
// the rest as blocks.
function flow(parent: HTMLElement, blocks: readonly Block[], scene: Scene): void {
  const [first, ...rest] = blocks;
  if (first === undefined || first.type === "paragraph") {
    appendInlines(parent, first?.content ?? [], scene);
    parent.append(...drawBlocks(rest, scene));
  } else {
    parent.append(...drawBlocks(blocks, scene));
  }
}

function drawTable(block: TableBlock, scene: Scene): HTMLElement {
  // A wide table scrolls in its own box, never the page.
  const box = document.createElement("div");
  box.className = "rich-table-box";
  if (!scene.editing) {
    box.tabIndex = 0;
    box.setAttribute("role", "region");
    box.setAttribute("aria-label", t("richText.table"));
  }
  const table = document.createElement("table");
  table.className = "rich-table";
  const body = document.createElement("tbody");
  block.rows.forEach((row, index) => {
    const line = document.createElement("tr");
    const head = block.header && index === 0;
    for (const cell of row) {
      const place = document.createElement(head ? "th" : "td");
      if (head && !scene.editing) place.setAttribute("scope", "col");
      flow(place, cell.blocks, scene);
      line.append(place);
    }
    body.append(line);
  });
  table.append(body);
  box.append(table);
  return box;
}

function drawImage(block: ImageBlock, scene: Scene): HTMLElement {
  const picture = scene.file(block.file);
  if (!picture) {
    const missing = textElement("div", t("richText.imageRemoved"), "rich-image is-missing");
    missing.dataset["file"] = block.file;
    if (scene.editing) missing.contentEditable = "false";
    return missing;
  }
  const figure = document.createElement("figure");
  figure.className = "rich-image";
  figure.dataset["file"] = block.file;
  const image = document.createElement("img");
  image.src = apiUrl(picture.url);
  image.alt = picture.name;
  image.loading = "lazy";
  if (scene.editing) {
    figure.contentEditable = "false";
    figure.append(image);
  } else {
    // A click shows it whole, in a tab.
    const open = document.createElement("a");
    open.href = apiUrl(picture.url);
    open.target = "_blank";
    open.rel = "noopener noreferrer";
    open.append(image);
    figure.append(open);
  }
  return figure;
}

function withInlines<T extends HTMLElement>(element: T, content: readonly Inline[], scene: Scene): T {
  appendInlines(element, content, scene);
  return element;
}

// A block's words; an empty block, or one ending with a line break, gets one more line break - without it the empty
// (last) line has no height. Reading a block drops it again.
function appendInlines(element: HTMLElement, content: readonly Inline[], scene: Scene): void {
  element.append(...drawInlines(content, scene));
  const last = content[content.length - 1];
  if (last === undefined || isBreak(last)) element.append(document.createElement("br"));
}

function drawInlines(content: readonly Inline[], scene: Scene): Node[] {
  return content.map((inline): Node => {
    if (isMention(inline)) {
      const chip = textElement("span", `@${scene.names.get(inline.mention) ?? t("richText.unknown")}`, "mention");
      chip.dataset["mention"] = inline.mention;
      if (scene.me !== "" && inline.mention === scene.me) chip.classList.add("is-me");
      if (scene.editing) chip.contentEditable = "false";
      return chip;
    }
    if (isBreak(inline)) return document.createElement("br");
    const marks = inline.marks ?? [];
    // In the view an address written as words is a link too (as plain texts always were); never inside code or a link.
    let node: Node = !scene.editing && !inline.link && !marks.includes("code") ? linkedText(inline.text) : document.createTextNode(inline.text);
    for (const mark of WRAP_ORDER) {
      if (!marks.includes(mark)) continue;
      const wrapper = document.createElement(MARK_TAGS[mark]);
      wrapper.append(node);
      node = wrapper;
    }
    if (inline.link && safeLink(inline.link)) {
      const link = document.createElement("a");
      link.href = inline.link;
      if (!scene.editing) {
        link.target = "_blank";
        link.rel = "noopener noreferrer";
      }
      link.append(node);
      node = link;
    }
    return node;
  });
}

// ---- Reading a DOM back -----------------------------------------------------------------------------------------------

/** The little of a DOM node fromDom reads - a browser's, or a test's. */
export interface DomNode {
  readonly nodeType: number;
  readonly nodeValue: string | null;
  readonly childNodes: ArrayLike<DomNode>;
  readonly localName?: string;
  getAttribute?(name: string): string | null;
}

export interface FromDomOptions {
  /**
   * HTML from elsewhere (a paste, a drop): its white space collapses as a page shows it, and its inline styles say bold,
   * italic, underline and struck too (a word processor's). Otherwise the editor's own surface, its white space kept as typed.
   */
  pasted?: boolean;
  /** Which pictures may stay (the ticket's own); left out: any. */
  keepFile?: (id: string) => boolean;
}

const ELEMENT = 1;
const TEXT = 3;
const FRAGMENT = 11;

// Dropped with everything in them.
const DROPPED = new Set([
  "script", "style", "template", "noscript", "iframe", "object", "embed", "svg", "math", "canvas", "video", "audio", "head",
  "title", "meta", "link", "base", "input", "button", "select", "textarea", "option", "datalist", "img", "picture", "source",
  "track", "map", "area", "frame", "frameset",
]);
// What breaks a line of words: a block of its own.
const BLOCKS = new Set([
  "address", "article", "aside", "blockquote", "caption", "center", "dd", "details", "dialog", "dir", "div", "dl", "dt",
  "fieldset", "figcaption", "figure", "footer", "form", "h1", "h2", "h3", "h4", "h5", "h6", "header", "hgroup", "hr", "legend",
  "li", "main", "menu", "nav", "ol", "p", "pre", "section", "summary", "table", "tbody", "td", "tfoot", "th", "thead", "tr", "ul",
]);
const TAG_MARKS: Readonly<Record<string, Mark>> = {
  b: "b", strong: "b", i: "i", em: "i", s: "s", strike: "s", del: "s", u: "u", ins: "u", code: "code", kbd: "code", samp: "code", tt: "code",
};

// Where the walk is: how it reads, and the marks and the link of what is around.
interface Walk {
  pasted: boolean;
  keepFile: (id: string) => boolean;
  marks: readonly Mark[];
  link: string | null;
}

const nameOf = (node: DomNode): string => (node.nodeType === ELEMENT ? (node.localName ?? "").toLowerCase() : "");
const attributeOf = (node: DomNode, name: string): string | null => (node.nodeType === ELEMENT ? node.getAttribute?.(name) ?? null : null);
const childrenOfNode = (node: DomNode): DomNode[] => Array.from(node.childNodes);

function guidOf(node: DomNode, attribute: string): string | null {
  const id = attributeOf(node, attribute);
  return id !== null && GUID.test(id) ? id.toLowerCase() : null;
}

/**
 * A DOM as a document: only what the format allows - its blocks, marks, links (http, https, mailto), mentions
 * (data-mention) and pictures (data-file, the ones kept) - and nothing else: no style, class, script or unknown tag
 * (an unknown tag's words stay, plainly). Pasted HTML is parsed with DOMParser first, then read here with pasted: true.
 */
export function fromDom(root: DomNode, options: FromDomOptions = {}): RichDoc {
  const walk: Walk = { pasted: options.pasted === true, keepFile: options.keepFile ?? (() => true), marks: [], link: null };
  return { v: 1, blocks: blocksOf(root, 1, walk) };
}

// Whether a node stands as a block: a block tag, a picture, or an inline element around blocks (a word processor wraps
// its whole paste in one <b>).
function isBlock(node: DomNode): boolean {
  if (node.nodeType !== ELEMENT) return false;
  const name = nameOf(node);
  if (DROPPED.has(name)) return false;
  if (guidOf(node, "data-file") !== null) return true;
  if (guidOf(node, "data-mention") !== null) return false;
  return BLOCKS.has(name) || childrenOfNode(node).some(isBlock);
}

// The blocks among a node's children: each run of words between blocks is a paragraph.
function blocksOf(parent: DomNode, depth: number, walk: Walk): Block[] {
  const blocks: Block[] = [];
  let run: DomNode[] = [];
  const flush = (): void => {
    if (run.length === 0) return;
    const content = inlinesOf(run, walk);
    run = [];
    if (content.length > 0) blocks.push({ type: "paragraph", content });
  };
  for (const child of childrenOfNode(parent)) {
    if (isBlock(child)) {
      flush();
      blocks.push(...blockOf(child, depth, walk));
    } else {
      run.push(child);
    }
  }
  flush();
  // Empty paragraphs at the start and the end are the editor's room to type, not the text's.
  let start = 0;
  let end = blocks.length;
  const blank = (block: Block | undefined): boolean => block?.type === "paragraph" && block.content.length === 0;
  while (start < end && blank(blocks[start])) start++;
  while (end > start && blank(blocks[end - 1])) end--;
  return blocks.slice(start, end);
}

function blockOf(node: DomNode, depth: number, walk: Walk): Block[] {
  const file = guidOf(node, "data-file");
  if (file !== null) return walk.keepFile(file) ? [{ type: "image", file }] : [];
  const name = nameOf(node);
  const inner = marked(node, walk);
  switch (name) {
    case "p":
      return textBlock(node, depth, inner, (content) => ({ type: "paragraph", content }));
    case "h1": case "h2": case "h3": case "h4": case "h5": case "h6": {
      const level = Math.min(Number(name.slice(1)), 3) as 1 | 2 | 3;
      return textBlock(node, depth, inner, (content) => ({ type: "heading", level, content }));
    }
    case "ul": case "ol": case "menu": case "dir":
      return listFrom(node, depth, inner);
    case "blockquote":
      return nested(node, depth, inner, (blocks) => ({ type: "quote", blocks }));
    case "pre":
      return [codeFrom(node)];
    case "table":
      return tableFrom(node, depth, inner);
    case "hr":
      return [{ type: "rule" }];
    default: {
      const tone = attributeOf(node, "data-tone");
      if (name === "div" && isTone(tone)) return nested(node, depth, inner, (blocks) => ({ type: "panel", tone, blocks }));
      // Any other container (a div, a section, a table's box, a list item outside a list): its blocks stand on their own.
      return blocksOf(node, depth, inner);
    }
  }
}

function textBlock(node: DomNode, depth: number, walk: Walk, make: (content: Inline[]) => Block): Block[] {
  // A block inside it (a picture a browser moved into a paragraph): read as blocks.
  if (childrenOfNode(node).some(isBlock)) return blocksOf(node, depth, walk);
  return [make(inlinesOf(childrenOfNode(node), walk))];
}

// A quote or a panel: its blocks one level deeper - or, already as deep as a text may go, its blocks on their own.
function nested(node: DomNode, depth: number, walk: Walk, make: (blocks: Block[]) => Block): Block[] {
  if (depth >= MAX_DEPTH) return blocksOf(node, depth, walk);
  const blocks = blocksOf(node, depth + 1, walk);
  return blocks.length > 0 ? [make(blocks)] : [];
}

function listFrom(node: DomNode, depth: number, walk: Walk): Block[] {
  if (depth >= MAX_DEPTH) return blocksOf(node, depth, walk);
  const items: ListItem[] = [];
  let checks = attributeOf(node, "data-list") === "check";
  for (const child of childrenOfNode(node)) {
    if (nameOf(child) === "li") {
      const box = checkboxOf(child, 2);
      const ticked = attributeOf(child, "data-checked");
      if (box !== null || ticked !== null) checks = true;
      items.push({ checked: ticked === "true" || box === true, blocks: blocksOf(child, depth + 1, marked(child, walk)) });
    } else if (child.nodeType === TEXT && (child.nodeValue ?? "").trim() === "") {
      continue;
    } else {
      // What stands in the list outside an item (a browser puts a nested list beside its item): the item before it holds it.
      const blocks = isBlock(child) ? blockOf(child, depth + 1, walk) : paragraphOf([child], walk);
      const last = items[items.length - 1];
      if (last) last.blocks.push(...blocks);
      else items.push({ checked: false, blocks });
    }
  }
  const kept = items.filter((item) => item.blocks.length > 0);
  if (kept.length === 0) return [];
  const style: ListStyle = nameOf(node) === "ol" ? "number" : checks ? "check" : "bullet";
  return [{
    type: "list", style,
    items: kept.map((item) => (style === "check" ? { checked: item.checked === true, blocks: item.blocks } : { blocks: item.blocks })),
  }];
}

// An item's checkbox (a pasted task list's), near its start: ticked or not, or null when it has none.
function checkboxOf(node: DomNode, levels: number): boolean | null {
  for (const child of childrenOfNode(node)) {
    const name = nameOf(child);
    if (name === "input" && (attributeOf(child, "type") ?? "").toLowerCase() === "checkbox") return attributeOf(child, "checked") !== null;
    if (levels > 1 && child.nodeType === ELEMENT && name !== "ul" && name !== "ol") {
      const found = checkboxOf(child, levels - 1);
      if (found !== null) return found;
    }
  }
  return null;
}

function paragraphOf(nodes: DomNode[], walk: Walk): Block[] {
  const content = inlinesOf(nodes, walk);
  return content.length > 0 ? [{ type: "paragraph", content }] : [];
}

function tableFrom(node: DomNode, depth: number, walk: Walk): Block[] {
  if (depth >= MAX_DEPTH) return blocksOf(node, depth, walk);
  const lines: { row: DomNode; head: boolean }[] = [];
  for (const child of childrenOfNode(node)) {
    const name = nameOf(child);
    if (name === "tr") lines.push({ row: child, head: false });
    else if (name === "thead" || name === "tbody" || name === "tfoot") {
      for (const row of childrenOfNode(child)) if (nameOf(row) === "tr") lines.push({ row, head: name === "thead" });
    }
  }
  const rows: TableCell[][] = [];
  let header = false;
  for (const { row, head } of lines) {
    const cells = childrenOfNode(row).filter((cell) => nameOf(cell) === "td" || nameOf(cell) === "th");
    if (cells.length === 0) continue;
    if (rows.length === 0) header = head || cells.every((cell) => nameOf(cell) === "th");
    rows.push(cells.slice(0, MAX_COLUMNS).map((cell) => ({ blocks: blocksOf(cell, depth + 1, marked(cell, walk)) })));
    if (rows.length === MAX_ROWS) break;
  }
  if (rows.length === 0) return [];
  const width = Math.max(...rows.map((row) => row.length));
  for (const row of rows) while (row.length < width) row.push({ blocks: [] });
  return [{ type: "table", header, rows }];
}

function codeFrom(node: DomNode): CodeBlock {
  const lang = languageOf(attributeOf(node, "data-lang") ?? languageClass(node));
  const text = codeText(node);
  return lang ? { type: "code", lang, text } : { type: "code", text };
}

// A pasted code block's language from its class ("language-ts", "lang-ts" - on the pre or on its code).
function languageClass(node: DomNode): string | null {
  const classes = [attributeOf(node, "class"), ...childrenOfNode(node).filter((c) => nameOf(c) === "code").map((c) => attributeOf(c, "class"))];
  for (const value of classes) {
    const match = /(?:^|\s)lang(?:uage)?-([^\s]+)/.exec(value ?? "");
    if (match) return match[1] ?? null;
  }
  return null;
}

/**
 * A code block's text as typed: its words, a line break (a <br> or a new line) a new line, each inner block a line. The
 * last new line only gives an empty last line its height and is left out, unless raw.
 */
export function codeText(node: DomNode, raw = false): string {
  let text = "";
  const visit = (current: DomNode): void => {
    if (current.nodeType === TEXT) {
      text += (current.nodeValue ?? "").replace(/[​﻿]/g, "").replace(/ /g, " ").replace(/\r\n?/g, "\n");
      return;
    }
    if (current.nodeType !== ELEMENT && current.nodeType !== FRAGMENT) return;
    const name = nameOf(current);
    if (DROPPED.has(name)) return;
    if (name === "br") {
      text += "\n";
      return;
    }
    const line = BLOCKS.has(name);
    if (line && text !== "" && !text.endsWith("\n")) text += "\n";
    for (const child of childrenOfNode(current)) visit(child);
    if (line && text !== "" && !text.endsWith("\n")) text += "\n";
  };
  for (const child of childrenOfNode(node)) visit(child);
  return raw || !text.endsWith("\n") ? text : text.slice(0, -1);
}

// The walk inside an element: its tag's mark, its link and - pasted, on an inline element - what its style says.
function marked(node: DomNode, walk: Walk): Walk {
  const name = nameOf(node);
  const marks = new Set(walk.marks);
  const tag = TAG_MARKS[name];
  if (tag) marks.add(tag);
  if (walk.pasted && !BLOCKS.has(name)) {
    const style = (attributeOf(node, "style") ?? "").toLowerCase();
    const weight = /font-weight\s*:\s*([a-z0-9]+)/.exec(style)?.[1];
    if (weight !== undefined) {
      const heavy = weight === "bold" || weight === "bolder" || Number(weight) >= 600;
      if (heavy) marks.add("b");
      else marks.delete("b"); // a <b style="font-weight:normal"> is not bold
    }
    const slant = /font-style\s*:\s*([a-z]+)/.exec(style)?.[1];
    if (slant === "italic" || slant === "oblique") marks.add("i");
    else if (slant === "normal") marks.delete("i");
    const decoration = /text-decoration(?:-line)?\s*:\s*([^;]+)/.exec(style)?.[1] ?? "";
    if (decoration.includes("underline")) marks.add("u");
    if (decoration.includes("line-through")) marks.add("s");
  }
  let link = walk.link;
  if (name === "a" && link === null) {
    const href = (attributeOf(node, "href") ?? "").trim();
    if (href !== "" && safeLink(href)) link = href;
  }
  const same = marks.size === walk.marks.length && walk.marks.every((m) => marks.has(m)) && link === walk.link;
  return same ? walk : { ...walk, marks: [...marks], link };
}

function inlinesOf(nodes: readonly DomNode[], walk: Walk): Inline[] {
  const out: Inline[] = [];
  const visit = (node: DomNode, inner: Walk): void => {
    if (node.nodeType === TEXT) {
      pushText(out, node.nodeValue ?? "", inner);
      return;
    }
    if (node.nodeType !== ELEMENT) return;
    const name = nameOf(node);
    if (DROPPED.has(name)) return;
    const person = guidOf(node, "data-mention");
    if (person !== null) {
      out.push({ mention: person });
      return;
    }
    if (name === "br") {
      out.push({ br: true });
      return;
    }
    if (guidOf(node, "data-file") !== null) return; // a picture is a block of its own
    const deeper = marked(node, inner);
    for (const child of childrenOfNode(node)) visit(child, deeper);
  };
  for (const node of nodes) visit(node, walk);
  return tidyInlines(out, walk.pasted);
}

function pushText(out: Inline[], raw: string, walk: Walk): void {
  let text = raw.replace(/[​﻿]/g, "");
  if (walk.pasted) text = text.replace(/[ \t\n\r\f]+/g, " ");
  text = text.replace(/ /g, " ");
  // The editor keeps white space as typed: a new line in its words is a line break.
  const lines = walk.pasted ? [text] : text.replace(/\r\n?/g, "\n").split("\n");
  lines.forEach((line, index) => {
    if (index > 0) out.push({ br: true });
    if (line !== "") out.push(runOf(line, walk.marks, walk.link));
  });
}

function tidyInlines(items: readonly Inline[], pasted: boolean): Inline[] {
  const spaced = pasted ? collapseSpaces(items) : items;
  // Runs side by side with the same look are one run.
  const merged: Inline[] = [];
  for (const item of spaced) {
    const last = merged[merged.length - 1];
    if (isText(item) && item.text === "") continue;
    if (last !== undefined && isText(last) && isText(item) && sameLook(last, item)) merged[merged.length - 1] = { ...last, text: last.text + item.text };
    else merged.push(item);
  }
  // A block's last line break only gives its empty last line a height: it is not the text's.
  if (merged.length > 0 && isBreak(merged[merged.length - 1] as Inline)) merged.pop();
  return merged;
}

// White space as a page shows it: none at a line's start or end, one where several meet.
function collapseSpaces(items: readonly Inline[]): Inline[] {
  const out: Inline[] = [];
  let space = true;
  const trimEnd = (): void => {
    const last = out[out.length - 1];
    if (last === undefined || !isText(last)) return;
    const text = last.text.replace(/ +$/, "");
    if (text === "") out.pop();
    else out[out.length - 1] = { ...last, text };
  };
  for (const item of items) {
    if (isBreak(item)) {
      trimEnd();
      out.push(item);
      space = true;
    } else if (isMention(item)) {
      out.push(item);
      space = false;
    } else {
      const text: string = space ? item.text.replace(/^ +/, "") : item.text;
      if (text === "") continue;
      out.push({ ...item, text });
      space = text.endsWith(" ");
    }
  }
  trimEnd();
  return out;
}

function sameLook(a: TextRun, b: TextRun): boolean {
  return (a.marks ?? []).join() === (b.marks ?? []).join() && (a.link ?? "") === (b.link ?? "");
}
