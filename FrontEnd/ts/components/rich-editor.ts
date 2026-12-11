// <bpm-rich-editor> - writing a ticket's description or a comment as rich text (the model and its DOM: rich-text.ts). An
// editing surface (contenteditable) the browser types into, as it always does - IME and every keyboard layout included -;
// what it holds is read back with fromDom when it is asked for, so whatever the browser leaves in it, only what the format
// allows is kept. Our own toolbar: text style, bold / italic / underline / struck / inline code, link (Ctrl+K), bulleted,
// numbered and check lists, quote, code block (its language beside), panel (its tone), table (rows and columns while in
// it, a header row), divider, mention, picture. Ctrl/Cmd+B/I/U; Markdown-like starts of a line ("# ", "## ", "### ", "- ",
// "* ", "1. ", "[] ", "> ", "```"). "@" lists the people to mention; a mention is one chip. A picture pasted, dropped or
// chosen goes through the page's attach hook (the component knows no ticket API) - none: pictures are off.
// value: the stored text in, the document out ("" when empty). Events: "input" as it changes, "save" on Ctrl+Enter.
// Its own words are in the screens' language; an editor in a page's HTML is made before the language's file is loaded, so
// the page calls relabel() once it is.
import { apiUrl } from "../api/http.js";
import { errorText, lineDrawing, textElement } from "../dom.js";
import { t, type TextKey } from "../i18n.js";
import {
  MAX_COLUMNS, MAX_ROWS, TONES, codeText, fromDom, fromPlainText, isBreak, isEmpty, parse, plainOf, render, safeLink,
  serialize, toneName,
} from "../rich-text.js";
import type { Block, Inline, People, RenderContext, RichDoc, RichPicture } from "../rich-text.js";
import { drawMentionMenu, mentionMenu, peopleMatching } from "./composer.js";
import type { MentionPerson } from "./composer.js";

// Our own 24-grid line drawings (dom.ts → lineDrawing).
const ICONS: Readonly<Record<string, string>> = {
  code: "M9 8l-4 4 4 4M15 8l4 4-4 4",
  link: "M10 8H8a4 4 0 0 0 0 8h2M14 8h2a4 4 0 0 1 0 8h-2M9 12h6",
  bullet: "M10 7h10M10 12h10M10 17h10M4.5 6.5h1v1h-1zM4.5 11.5h1v1h-1zM4.5 16.5h1v1h-1z",
  number: "M10 7h10M10 12h10M10 17h10M4 5l1.5-1v5M3.5 13.5a1.5 1.5 0 1 1 3 .5L3.5 18h3",
  check: "M11 7h9M11 17h9M3 4.5h5v5H3zM4.3 7l1.2 1.2L7 6M3 14.5h5v5H3z",
  quote: "M5 18c2-1 3.5-3 3.5-6V7H4v5h4.5M14.5 18c2-1 3.5-3 3.5-6V7h-4.5v5H18",
  block: "M4 5h16v14H4zM10 10l-2 2 2 2M14 10l2 2-2 2",
  panel: "M4 5h16v14H4zM8 5v14M11.5 10h5M11.5 14h5",
  table: "M4 5h16v14H4zM4 10h16M4 14.5h16M10 5v14",
  rule: "M3 12h18M7 7h10M7 17h10",
  image: "M4 5h16v14H4zM4 16l4.5-4.5 3.5 3.5 2.5-2.5L20 18M15 9h.01",
};

// The blocks words are typed in (a browser may make a div of one); a panel, a table's box and a picture's are not.
const TEXT_BLOCK = "p, h1, h2, h3, h4, h5, h6, div:not([data-tone]):not([data-file]):not(.rich-table-box)";
// What may stand at the surface's top (anything else is wrapped in a paragraph).
const TOP_BLOCKS = new Set(["p", "div", "h1", "h2", "h3", "h4", "h5", "h6", "ul", "ol", "blockquote", "pre", "table", "hr", "figure"]);
const FENCE = /^```([a-z0-9#+.-]{0,30})$/i;
const SHORTCUT = /^(#{1,3}|[-*]|1\.|\[ ?\]|>|```) $/;

type ListKind = "bullet" | "number" | "check";
interface Spot { node: Text; at: number }
interface Anchor { container: HTMLElement; block: HTMLElement }

export class RichEditor extends HTMLElement {
  /** Everyone who may be mentioned ("@"). */
  people: readonly MentionPerson[] = [];
  /** The names of the people the text already mentions (TicketDto.mentions). */
  names: People = [];
  /** The person writing: their own mentions stand out. */
  me = "";
  /** The pictures the text may show and the picker offers (the ticket's attached pictures). */
  pictures: readonly RichPicture[] = [];
  /** Attaches a picture pasted, dropped or chosen (the page's: upload, then attach); null: no picture can be added. */
  attach: ((file: File) => Promise<RichPicture | null>) | null = null;
  /** Said when a picture is pasted while none can be added (null: the editor's own sentence). */
  pictureNote: string | null = null;

  readonly #toolbar = document.createElement("div");
  readonly #surface = document.createElement("div");
  readonly #popover = document.createElement("div");
  readonly #menu = mentionMenu();
  readonly #status = document.createElement("p");
  readonly #style = document.createElement("select");
  readonly #language = document.createElement("input");
  readonly #tone = document.createElement("select");
  readonly #checkTools = group();
  readonly #tableTools = group();
  readonly #codeTools = group();
  readonly #panelTools = group();
  readonly #added: RichPicture[] = []; // pictures attached while writing
  #built = false;
  readonly #relabels: (() => void)[] = []; // what writes the editor's own words
  #saved: Range | null = null; // the selection in the text, for a tool that took the focus
  #cell: HTMLTableCellElement | null = null;
  #code: HTMLElement | null = null;
  #panel: HTMLElement | null = null;
  #item: HTMLElement | null = null;
  #mention: Spot | null = null; // the "@" being typed after
  #dismissed: Spot | null = null; // the "@" whose list was closed with Escape
  #matches: MentionPerson[] = [];
  #active = 0;
  #dragging = false;
  readonly #onSelection = (): void => this.selectionMoved();
  readonly #onPointer = (event: PointerEvent): void => {
    if (!this.#popover.hidden && event.target instanceof Node && !this.#popover.contains(event.target) && !this.#toolbar.contains(event.target)) {
      this.closePopover();
    }
  };

  connectedCallback(): void {
    document.addEventListener("selectionchange", this.#onSelection);
    document.addEventListener("pointerdown", this.#onPointer);
    if (this.#built) return;
    this.#built = true;
    useEditorStyles();
    this.classList.add("rich-editor");
    this.buildToolbar();
    const surface = this.#surface;
    surface.className = "rich-surface rich-text";
    surface.contentEditable = "true";
    surface.spellcheck = true;
    surface.setAttribute("role", "textbox");
    surface.setAttribute("aria-multiline", "true");
    this.words(() => {
      surface.setAttribute("aria-label", this.getAttribute("label") ?? t("richEditor.text"));
      surface.dataset["placeholder"] = this.getAttribute("placeholder") ?? "";
    });
    this.#popover.className = "rich-popover";
    this.#popover.hidden = true;
    this.#status.className = "rich-editor-status";
    this.#status.setAttribute("role", "status");
    this.#status.hidden = true;
    this.append(this.#toolbar, this.#popover, surface, this.#menu, this.#status);
    this.wire();
    this.tidy();
    this.state();
  }

  disconnectedCallback(): void {
    document.removeEventListener("selectionchange", this.#onSelection);
    document.removeEventListener("pointerdown", this.#onPointer);
  }

  /** Writes the editor's own words again, in the screens' language (and its label and placeholder as its attributes say now). */
  relabel(): void {
    for (const write of this.#relabels) write();
  }

  // Writes words now, and again on relabel().
  private words(write: () => void): void {
    this.#relabels.push(write);
    write();
  }

  /** The text to store: the document's JSON, or "" when nothing is written. */
  get value(): string {
    const doc = this.document();
    return isEmpty(doc) ? "" : serialize(doc);
  }

  /** Shows a stored text (a document or plain text) to edit. */
  set value(stored: string) {
    this.#added.length = 0;
    this.#surface.replaceChildren(...render(parse(stored), this.context()));
    this.closeMentions();
    this.closePopover();
    this.say("");
    this.tidy();
    this.state();
  }

  /** The text as a document: only what the format allows, and only pictures the ticket has. */
  document(): RichDoc {
    return fromDom(this.#surface, { keepFile: (id) => this.picture(id) !== null });
  }

  override focus(options?: FocusOptions): void {
    this.#surface.focus(options);
    this.caretAtEnd();
  }

  // ---- Building -------------------------------------------------------------------------------------------------------

  private buildToolbar(): void {
    const bar = this.#toolbar;
    bar.className = "rich-toolbar";
    bar.setAttribute("role", "toolbar");
    this.words(() => bar.setAttribute("aria-label", t("richEditor.formatting")));
    const mod = modifier();
    const style = this.#style;
    style.className = "rich-style";
    const styles: readonly [string, TextKey][] = [
      ["p", "richEditor.paragraph"], ["h1", "richEditor.heading1"], ["h2", "richEditor.heading2"], ["h3", "richEditor.heading3"],
    ];
    style.append(...styles.map(([value]) => new Option("", value)));
    this.words(() => {
      style.setAttribute("aria-label", t("richEditor.textStyle"));
      style.title = t("richEditor.textStyleHint");
      styles.forEach(([, key], index) => {
        const option = style.options[index];
        if (option) option.text = t(key);
      });
    });
    style.addEventListener("change", () => this.run(() => exec("formatBlock", `<${style.value}>`)));

    // A tool's name and its hint: words (said) or the keys that do it (pressed; their names are the keyboard's).
    const said = (key: TextKey) => (): string => t(key);
    const pressed = (keys: string) => (): string => keys;
    const tool = (command: string, label: TextKey, hint: (() => string) | null, glyph: string | Node): HTMLButtonElement => {
      const button = document.createElement("button");
      button.type = "button";
      button.className = "rich-tool";
      button.dataset["command"] = command;
      button.tabIndex = -1;
      button.append(glyph);
      this.words(() => {
        const name = t(label);
        const how = hint?.() ?? "";
        button.setAttribute("aria-label", name);
        button.title = how ? `${name} (${how})` : name;
      });
      return button;
    };
    const worded = (command: string, label: TextKey, title: TextKey): HTMLButtonElement => {
      const text = document.createTextNode("");
      const button = tool(command, label, null, text);
      button.classList.add("is-text");
      this.words(() => {
        text.data = t(label);
        button.title = t(title);
      });
      return button;
    };
    const bold = tool("bold", "richEditor.bold", pressed(`${mod}+B`), "B");
    bold.tabIndex = 0; // the toolbar's one stop for Tab; the arrows go along it
    const marks = group(bold, tool("italic", "richEditor.italic", pressed(`${mod}+I`), "I"), tool("underline", "richEditor.underline", pressed(`${mod}+U`), "U"),
      tool("strike", "richEditor.strike", null, "S"), tool("code", "richEditor.inlineCode", said("richEditor.inlineCodeHint"), icon("code")));
    const lists = group(tool("bullet", "richEditor.bulletList", said("richEditor.bulletListHint"), icon("bullet")),
      tool("number", "richEditor.numberList", said("richEditor.numberListHint"), icon("number")),
      tool("check", "richEditor.checkList", said("richEditor.checkListHint"), icon("check")));
    const blocks = group(tool("quote", "richEditor.quote", said("richEditor.quoteHint"), icon("quote")),
      tool("block", "richEditor.codeBlock", said("richEditor.codeBlockHint"), icon("block")),
      tool("panel", "richEditor.panel", null, icon("panel")), tool("table", "richText.table", null, icon("table")),
      tool("rule", "richEditor.divider", null, icon("rule")));
    const insert = group(tool("mention", "richEditor.mention", said("richEditor.mentionHint"), "@"),
      tool("image", "richEditor.picture", said("richEditor.pictureHint"), icon("image")));

    this.#checkTools.append(worded("tick", "richText.done", "richEditor.tickHint"));
    this.#tableTools.append(
      worded("row-add", "richEditor.rowAdd", "richEditor.rowAddHint"), worded("row-remove", "richEditor.rowRemove", "richEditor.rowRemoveHint"),
      worded("column-add", "richEditor.columnAdd", "richEditor.columnAddHint"),
      worded("column-remove", "richEditor.columnRemove", "richEditor.columnRemoveHint"),
      worded("header", "richEditor.headerRow", "richEditor.headerRowHint"), worded("table-remove", "richEditor.removeTable", "richEditor.removeTableHint"),
    );
    const language = this.#language;
    language.className = "rich-language";
    language.maxLength = 30;
    language.spellcheck = false;
    this.words(() => {
      language.placeholder = t("richEditor.languageHint");
      language.setAttribute("aria-label", t("richEditor.codeLanguage"));
    });
    this.#codeTools.append(language);
    const tone = this.#tone;
    tone.className = "rich-style";
    tone.append(...TONES.map((value) => new Option("", value)));
    this.words(() => {
      tone.setAttribute("aria-label", t("richEditor.panelTone"));
      TONES.forEach((value, index) => {
        const option = tone.options[index];
        if (option) option.text = toneName(value);
      });
    });
    this.#panelTools.append(tone);
    for (const context of [this.#checkTools, this.#tableTools, this.#codeTools, this.#panelTools]) {
      context.classList.add("is-context");
      context.hidden = true;
    }
    bar.append(group(style), marks, group(tool("link", "richEditor.link", pressed(`${mod}+K`), icon("link"))), lists, blocks, insert,
      this.#checkTools, this.#tableTools, this.#codeTools, this.#panelTools);

    // A press on a button keeps the selection in the text; a click does what it says.
    bar.addEventListener("mousedown", (event) => {
      if (event.target instanceof Element && event.target.closest("button") !== null) event.preventDefault();
    });
    bar.addEventListener("click", (event) => {
      const button = event.target instanceof Element ? event.target.closest<HTMLButtonElement>("button[data-command]") : null;
      if (button !== null && !button.disabled) this.command(button.dataset["command"] ?? "");
    });
    bar.addEventListener("keydown", (event) => this.rove(event));
    language.addEventListener("input", () => {
      const clean = language.value.toLowerCase().replace(/[^a-z0-9#+.-]/g, "").slice(0, 30);
      if (clean !== language.value) language.value = clean;
      const pre = this.#code;
      if (pre === null) return;
      if (clean) pre.dataset["lang"] = clean;
      else delete pre.dataset["lang"];
      this.announce();
    });
    language.addEventListener("keydown", (event) => {
      if (event.key === "Enter" || event.key === "Escape") {
        event.preventDefault();
        this.restore();
      }
    });
    tone.addEventListener("change", () => {
      const panel = this.#panel;
      const chosen = TONES.find((value) => value === tone.value);
      if (panel === null || chosen === undefined) return;
      panel.dataset["tone"] = chosen;
      panel.setAttribute("aria-label", toneName(chosen));
      this.announce();
    });
  }

  private wire(): void {
    const surface = this.#surface;
    surface.addEventListener("focusin", () => {
      // How the browser types here: paragraphs, and marks as tags (never styles).
      exec("defaultParagraphSeparator", "p");
      exec("styleWithCSS", "false");
    });
    surface.addEventListener("keydown", (event) => this.key(event));
    surface.addEventListener("input", (event) => {
      const typed = event as InputEvent;
      if (typed.isComposing) return;
      if (typed.inputType === "insertParagraph") this.freshItem();
      else this.shortcut(typed);
      this.mentionCheck();
      this.tidy();
      this.state();
    });
    surface.addEventListener("compositionend", () => {
      this.mentionCheck();
      this.tidy();
    });
    surface.addEventListener("blur", () => this.closeMentions());
    surface.addEventListener("paste", (event) => this.paste(event));
    surface.addEventListener("dragstart", () => (this.#dragging = true));
    surface.addEventListener("dragend", () => (this.#dragging = false));
    surface.addEventListener("dragover", (event) => {
      if (event.dataTransfer?.types.includes("Files")) event.preventDefault();
    });
    surface.addEventListener("drop", (event) => this.drop(event));
    surface.addEventListener("click", (event) => this.tickByClick(event));
    this.#popover.addEventListener("keydown", (event) => {
      if (event.key !== "Escape") return;
      event.preventDefault();
      event.stopPropagation();
      this.closePopover(true);
    });
  }

  // ---- Commands -------------------------------------------------------------------------------------------------------

  private command(name: string): void {
    switch (name) {
      case "bold": case "italic": case "underline":
        return this.run(() => exec(name));
      case "strike":
        return this.run(() => exec("strikeThrough"));
      case "code":
        return this.run(() => this.toggleInlineCode());
      case "link":
        return this.openLink();
      case "bullet": case "number": case "check":
        return this.run(() => this.list(name));
      case "quote":
        return this.run(() => this.toggleQuote());
      case "block":
        return this.run(() => this.toggleCodeBlock());
      case "panel": {
        const panel = this.around("[data-tone]");
        if (panel !== null) return this.run(() => this.unwrap(panel));
        return this.openTones();
      }
      case "table":
        return this.run(() => this.insertTable());
      case "rule":
        return this.run(() => this.insertRule());
      case "mention":
        return this.run(() => this.startMention());
      case "image":
        return this.openPictures();
      case "tick":
        return this.run(() => {
          const item = this.#item;
          if (item !== null) item.dataset["checked"] = item.dataset["checked"] === "true" ? "false" : "true";
        });
      default:
        if (["row-add", "row-remove", "column-add", "column-remove", "header", "table-remove"].includes(name)) this.run(() => this.tableAction(name));
    }
  }

  // Runs a change in the text (the selection back in it first, when a tool took the focus), then tidies and tells.
  private run(action: () => void): void {
    this.restore();
    action();
    this.changed();
  }

  private changed(): void {
    this.tidy();
    this.announce();
    this.state();
  }

  private announce(): void {
    this.dispatchEvent(new Event("input", { bubbles: true }));
  }

  // The focus back in the text, with the selection it had (unless it is still there).
  private restore(): void {
    if (document.activeElement === this.#surface && this.range() !== null) return;
    const saved = this.#saved;
    this.#surface.focus({ preventScroll: true });
    const selection = document.getSelection();
    if (saved !== null && selection !== null && this.#surface.contains(saved.startContainer)) {
      selection.removeAllRanges();
      selection.addRange(saved);
    } else {
      this.caretAtEnd();
    }
  }

  private list(kind: ListKind): void {
    const list = this.around("ul, ol");
    const checks = list?.matches('ul[data-list="check"]') === true;
    if (kind === "bullet") {
      if (list !== null && checks) delete list.dataset["list"];
      else exec("insertUnorderedList");
    } else if (kind === "number") {
      exec("insertOrderedList");
    } else if (checks) {
      exec("insertUnorderedList"); // a check list's button again: no list
    } else {
      if (list === null || list.localName === "ol") exec("insertUnorderedList");
      const made = this.around("ul");
      if (made !== null) made.dataset["list"] = "check";
    }
  }

  private toggleQuote(): void {
    const quote = this.around("blockquote");
    if (quote !== null) this.unwrap(quote);
    else this.wrap(this.draw({ type: "quote", blocks: [] }));
  }

  private openTones(): void {
    const row = document.createElement("div");
    row.className = "rich-tones";
    for (const tone of TONES) {
      const button = document.createElement("button");
      button.type = "button";
      button.className = "rich-tone";
      const mark = document.createElement("span");
      mark.className = "rich-tone-mark";
      mark.dataset["tone"] = tone;
      mark.setAttribute("aria-hidden", "true");
      button.append(mark, toneName(tone));
      button.title = t("richEditor.tonePanel", { tone: toneName(tone) });
      button.addEventListener("click", () => {
        this.closePopover();
        this.run(() => this.wrap(this.draw({ type: "panel", tone, blocks: [] })));
      });
      row.append(button);
    }
    this.openPopover(row, row.querySelector("button"));
  }

  // The blocks the selection covers (in the same container) go into the wrapper; the caret stays where it was.
  private wrap(wrapper: HTMLElement): void {
    const range = this.range();
    if (range === null) return;
    const first = this.anchorOf(range.startContainer, range.startOffset);
    const last = this.anchorOf(range.endContainer, range.endOffset);
    if (first === null) return;
    const end = last !== null && last.container === first.container ? last.block : first.block;
    this.keep(() => {
      first.container.insertBefore(wrapper, first.block);
      for (let node: ChildNode | null = first.block; node !== null;) {
        const next: ChildNode | null = node.nextSibling;
        wrapper.append(node);
        if (node === end) break;
        node = next;
      }
    });
  }

  private unwrap(wrapper: HTMLElement): void {
    this.keep(() => wrapper.replaceWith(...wrapper.childNodes));
  }

  private toggleInlineCode(): void {
    const code = this.around("code");
    if (code !== null && code.closest("pre") === null) {
      this.keep(() => code.replaceWith(...code.childNodes));
      return;
    }
    const range = this.range();
    if (range === null || range.collapsed || this.around("pre") !== null) return;
    const block = (node: Node): Element | null => (node instanceof Element ? node : node.parentElement)?.closest(TEXT_BLOCK) ?? null;
    if (block(range.startContainer) !== block(range.endContainer)) return; // words of one line only
    const piece = document.createElement("code");
    piece.append(range.extractContents());
    for (const inner of [...piece.querySelectorAll("code")]) inner.replaceWith(...inner.childNodes);
    range.insertNode(piece);
    const words = document.createRange();
    words.selectNodeContents(piece);
    select(words);
  }

  private toggleCodeBlock(): void {
    const pre = this.around("pre");
    if (pre !== null) {
      const paragraphs = codeText(pre).split("\n").map((line) => this.draw({ type: "paragraph", content: line ? [{ text: line }] : [] }));
      pre.replaceWith(...paragraphs);
      if (paragraphs[0]) this.caretIn(paragraphs[0], true);
      return;
    }
    const range = this.range();
    if (range === null) return;
    const first = this.anchorOf(range.startContainer, range.startOffset);
    const last = this.anchorOf(range.endContainer, range.endOffset);
    if (first === null) return;
    const end = last !== null && last.container === first.container ? last.block : first.block;
    const covered: HTMLElement[] = [];
    for (let node: Element | null = first.block; node !== null; node = node.nextElementSibling) {
      if (node instanceof HTMLElement) covered.push(node);
      if (node === end) break;
    }
    const made = this.draw({ type: "code", text: covered.map((block) => codeText(block)).join("\n") });
    first.block.before(made);
    for (const block of covered) block.remove();
    this.caretInCode(made);
  }

  private insertTable(): void {
    const rows = Array.from({ length: 3 }, () => Array.from({ length: 3 }, () => ({ blocks: [] as Block[] })));
    const box = this.draw({ type: "table", header: true, rows });
    this.insertBlocks([box]);
    const cell = box.querySelector("th, td");
    if (cell !== null) this.caretIn(cell, false);
  }

  private insertRule(): void {
    const rule = this.draw({ type: "rule" });
    this.insertBlocks([rule]);
    const next = rule.nextElementSibling;
    if (next !== null) this.caretIn(next, false);
  }

  private insertPicture(id: string): void {
    const figure = this.draw({ type: "image", file: id });
    this.insertBlocks([figure]);
    const next = figure.nextElementSibling;
    if (next !== null) this.caretIn(next, false);
  }

  private tableAction(action: string): void {
    const cell = this.#cell;
    const table = cell?.closest("table") ?? null;
    if (cell === null || table === null || !this.#surface.contains(table)) return;
    const row = cell.parentElement as HTMLTableRowElement;
    const rows = [...table.rows];
    const column = cell.cellIndex;
    const width = Math.max(...rows.map((r) => r.cells.length));
    const box = table.closest<HTMLElement>(".rich-table-box") ?? table;
    const header = rows[0]?.cells[0]?.localName === "th";
    const fresh = (head: boolean): HTMLElement => {
      const made = document.createElement(head ? "th" : "td");
      made.append(document.createElement("br"));
      return made;
    };
    switch (action) {
      case "row-add": {
        if (rows.length >= MAX_ROWS) return;
        const added = document.createElement("tr");
        for (let i = 0; i < width; i++) added.append(fresh(false));
        row.after(added);
        const target = added.cells[Math.min(column, width - 1)];
        if (target) this.caretIn(target, false);
        return;
      }
      case "row-remove": {
        if (rows.length <= 1) return this.removeTable(box);
        const next = (row.nextElementSibling ?? row.previousElementSibling) as HTMLTableRowElement | null;
        row.remove();
        const target = next?.cells[Math.min(column, next.cells.length - 1)];
        if (target) this.caretIn(target, true);
        return;
      }
      case "column-add": {
        if (width >= MAX_COLUMNS) return;
        for (const line of rows) {
          const added = fresh(header && line === rows[0]);
          const at = line.cells[column];
          if (at) at.after(added);
          else line.append(added);
        }
        const target = row.cells[column + 1];
        if (target) this.caretIn(target, false);
        return;
      }
      case "column-remove": {
        if (width <= 1) return this.removeTable(box);
        for (const line of rows) line.cells[column]?.remove();
        const target = row.cells[Math.min(column, row.cells.length - 1)];
        if (target) this.caretIn(target, true);
        return;
      }
      case "header": {
        const first = rows[0];
        if (!first) return;
        this.keep(() => {
          for (const old of [...first.cells]) {
            const swapped = document.createElement(header ? "td" : "th");
            swapped.append(...old.childNodes);
            old.replaceWith(swapped);
          }
        });
        return;
      }
      case "table-remove":
        this.removeTable(box);
    }
  }

  private removeTable(box: HTMLElement): void {
    const paragraph = this.emptyParagraph();
    box.replaceWith(paragraph);
    this.caretIn(paragraph, false);
  }

  // ---- Links ----------------------------------------------------------------------------------------------------------

  private openLink(): void {
    const link = this.around<HTMLAnchorElement>("a");
    const form = document.createElement("form");
    form.className = "rich-link-form";
    const input = document.createElement("input");
    input.type = "text";
    input.inputMode = "url";
    input.autocomplete = "off";
    input.spellcheck = false;
    input.value = link?.getAttribute("href") ?? "";
    input.placeholder = t("richEditor.linkHint");
    input.setAttribute("aria-label", t("richEditor.linkAddress"));
    const problem = textElement("span", "", "rich-popover-error");
    problem.setAttribute("role", "alert");
    problem.hidden = true;
    const apply = textElement("button", link ? t("richEditor.changeLink") : t("richEditor.addLink"), "btn-primary");
    apply.type = "submit";
    const cancel = textElement("button", t("common.cancel"), "btn-secondary");
    cancel.type = "button";
    cancel.addEventListener("click", () => this.closePopover(true));
    form.append(input, apply);
    if (link !== null) {
      const remove = textElement("button", t("richEditor.removeLink"), "btn-secondary");
      remove.type = "button";
      remove.addEventListener("click", () => {
        this.closePopover();
        this.run(() => {
          const words = document.createRange();
          words.selectNodeContents(link);
          select(words);
          exec("unlink");
        });
      });
      form.append(remove);
    }
    form.append(cancel, problem);
    form.addEventListener("submit", (event) => {
      event.preventDefault();
      const href = linkFrom(input.value);
      if (href === null) {
        problem.textContent = t("richEditor.linkProblem");
        problem.hidden = false;
        input.focus();
        return;
      }
      this.closePopover();
      this.run(() => this.setLink(href, link));
    });
    this.openPopover(form, input);
  }

  private setLink(href: string, existing: HTMLAnchorElement | null): void {
    if (existing !== null) {
      existing.setAttribute("href", href);
      return;
    }
    const range = this.range();
    if (range === null) return;
    if (!range.collapsed) {
      exec("createLink", href);
      return;
    }
    // Nothing chosen: the address itself, as a link.
    const link = document.createElement("a");
    link.href = href;
    link.textContent = href;
    range.insertNode(link);
    const after = document.createRange();
    after.setStartAfter(link);
    after.collapse(true);
    select(after);
  }

  // ---- Pictures -------------------------------------------------------------------------------------------------------

  private openPictures(): void {
    const box = document.createElement("div");
    box.className = "rich-pictures-box";
    const all = this.allPictures();
    if (all.length > 0) {
      const grid = document.createElement("div");
      grid.className = "rich-pictures";
      for (const picture of all) {
        const button = document.createElement("button");
        button.type = "button";
        button.className = "rich-picture";
        button.title = picture.name;
        button.setAttribute("aria-label", t("richEditor.showPicture", { name: picture.name }));
        const image = document.createElement("img");
        image.src = apiUrl(picture.url);
        image.alt = "";
        image.loading = "lazy";
        button.append(image, textElement("span", picture.name));
        button.addEventListener("click", () => {
          this.closePopover();
          this.run(() => this.insertPicture(picture.id));
        });
        grid.append(button);
      }
      box.append(grid);
    } else {
      box.append(textElement("p", t("richEditor.noPicturesYet"), "rich-popover-note"));
    }
    if (this.attach !== null) {
      const chooser = document.createElement("input");
      chooser.type = "file";
      chooser.accept = "image/*";
      chooser.multiple = true;
      chooser.hidden = true;
      const upload = textElement("button", t("richEditor.uploadPicture"), "btn-secondary");
      upload.type = "button";
      upload.addEventListener("click", () => chooser.click());
      chooser.addEventListener("change", () => {
        const files = [...(chooser.files ?? [])];
        const at = this.#saved?.cloneRange() ?? null;
        this.closePopover();
        void this.addPictures(files, at);
      });
      box.append(upload, chooser);
    }
    this.openPopover(box, box.querySelector("button"));
  }

  // Attaches each picture (the page's hook) and shows it where the caret was.
  private async addPictures(files: readonly File[], at: Range | null): Promise<void> {
    const pictures = files.filter((file) => file.type.startsWith("image/"));
    const attach = this.attach;
    if (pictures.length === 0) return this.say(t("richEditor.onlyPictures"));
    if (attach === null) return this.say(this.pictureNote ?? t("richEditor.noPictures"));
    this.say(pictures.length > 1 ? t("richEditor.uploadingMany") : t("richEditor.uploadingOne"));
    let refused = "";
    try {
      for (const file of pictures) {
        const made = await attach(file);
        if (made === null) {
          refused = t("richEditor.notAPicture", { name: file.name });
          continue;
        }
        this.#added.push(made);
        this.placeAt(at);
        this.insertPicture(made.id);
        this.changed();
      }
      this.say(refused);
    } catch (error) {
      this.say(errorText(error));
    }
  }

  private allPictures(): RichPicture[] {
    const seen = new Set<string>();
    return [...this.pictures, ...this.#added].filter((p) => !seen.has(p.id.toLowerCase()) && seen.add(p.id.toLowerCase()));
  }

  private picture(id: string): RichPicture | null {
    return this.allPictures().find((p) => p.id.toLowerCase() === id.toLowerCase()) ?? null;
  }

  // ---- Paste and drop -------------------------------------------------------------------------------------------------

  private paste(event: ClipboardEvent): void {
    const data = event.clipboardData;
    if (data === null) return;
    event.preventDefault();
    const plain = data.getData("text/plain");
    if (this.around("pre") !== null) {
      if (plain) exec("insertText", plain);
      return;
    }
    const html = data.getData("text/html");
    const doc = html ? this.pasted(html) : fromPlainText(plain);
    if (!isEmpty(doc)) {
      if (!html && !plain.includes("\n") && !plain.includes("<@")) exec("insertText", plain); // one line of words: the browser's own typing
      else this.insertDoc(doc);
      this.changed();
      return;
    }
    // No words (a copied picture): its file.
    const files = [...data.files];
    if (files.length > 0) void this.addPictures(files, this.range()?.cloneRange() ?? null);
  }

  private drop(event: DragEvent): void {
    const data = event.dataTransfer;
    if (data === null || this.#dragging) return; // a move inside the text is the browser's
    event.preventDefault();
    const at = caretAtPoint(event.clientX, event.clientY);
    if (at !== null && this.#surface.contains(at.startContainer)) {
      this.#surface.focus({ preventScroll: true });
      select(at);
    }
    const files = [...data.files];
    if (files.length > 0) {
      void this.addPictures(files, at);
      return;
    }
    const html = data.getData("text/html");
    const doc = html ? this.pasted(html) : fromPlainText(data.getData("text/plain"));
    if (!isEmpty(doc)) {
      this.insertDoc(doc);
      this.changed();
    }
  }

  // HTML from elsewhere, parsed inert (nothing in it runs or loads), then read for what the format allows.
  private pasted(html: string): RichDoc {
    const parsed = new DOMParser().parseFromString(html, "text/html");
    return fromDom(parsed.body, { pasted: true, keepFile: (id) => this.picture(id) !== null });
  }

  private insertDoc(doc: RichDoc): void {
    const [first] = doc.blocks;
    const nested = this.around("li, td, th") !== null;
    if ((doc.blocks.length === 1 && first?.type === "paragraph") || nested) {
      // Into the line: one paragraph's words; in a list item or a cell, everything as lines of words.
      const content: Inline[] = doc.blocks.length === 1 && first?.type === "paragraph"
        ? first.content
        : fromPlainText(plainOf(doc, this.allNames())).blocks.flatMap((block, index) =>
          [...(index > 0 ? [{ br: true } as Inline] : []), ...(block.type === "paragraph" ? block.content : [])]);
      const line = this.draw({ type: "paragraph", content });
      const nodes = [...line.childNodes];
      const last = content[content.length - 1];
      if (last === undefined || isBreak(last)) nodes.pop(); // the empty last line's height, not the text's
      this.insertInline(nodes);
    } else {
      this.insertBlocks(render(doc, this.context()));
    }
  }

  private insertInline(nodes: Node[]): void {
    const range = this.range();
    const last = nodes[nodes.length - 1];
    if (range === null || last === undefined) return;
    range.deleteContents();
    const fragment = document.createDocumentFragment();
    fragment.append(...nodes);
    range.insertNode(fragment);
    const after = document.createRange();
    after.setStartAfter(last);
    after.collapse(true);
    select(after);
  }

  // Blocks at the caret: the line it is in is split there (an empty line taken away), the blocks go between; a list, a
  // table or a code block the caret is in keeps them after it. A line to go on typing follows them.
  private insertBlocks(nodes: HTMLElement[]): void {
    const last = nodes[nodes.length - 1];
    if (last === undefined) return;
    const range = this.range() ?? this.endRange();
    if (!range.collapsed) range.deleteContents();
    const anchor = this.anchorOf(range.startContainer, range.startOffset);
    if (anchor === null) {
      this.#surface.append(...nodes);
    } else if (anchor.block.matches(TEXT_BLOCK)) {
      const { block } = anchor;
      const tail = document.createRange();
      tail.setStart(range.startContainer, range.startOffset);
      tail.setEnd(block, block.childNodes.length);
      const rest = block.cloneNode(false) as HTMLElement;
      rest.append(tail.extractContents());
      block.after(...nodes);
      if (hasContent(rest)) last.after(rest);
      if (!hasContent(block)) block.remove();
    } else {
      anchor.block.after(...nodes);
    }
    if (last.nextElementSibling?.matches(TEXT_BLOCK) !== true) last.after(this.emptyParagraph());
    const next = last.nextElementSibling;
    if (last.matches(TEXT_BLOCK)) this.caretIn(last, true);
    else if (next !== null) this.caretIn(next, false);
  }

  // ---- Keys -----------------------------------------------------------------------------------------------------------

  private key(event: KeyboardEvent): void {
    if (event.isComposing || event.keyCode === 229) return; // an IME is writing: its keys are its own
    if (!this.#menu.hidden && this.mentionKey(event)) return;
    const mod = event.ctrlKey || event.metaKey;
    // The letter as typed - a Turkish keyboard's "ı" key is Ctrl+I too.
    const letter = event.key.length === 1 ? event.key.toLocaleLowerCase("tr").replace("ı", "i") : "";
    if (mod && event.key === "Enter") {
      event.preventDefault();
      this.dispatchEvent(new CustomEvent("save", { bubbles: true }));
      return;
    }
    if (mod && !event.altKey && !event.shiftKey && (letter === "b" || letter === "i" || letter === "u")) {
      event.preventDefault();
      this.run(() => exec(letter === "b" ? "bold" : letter === "i" ? "italic" : "underline"));
      return;
    }
    if (mod && !event.altKey && letter === "k") {
      event.preventDefault();
      this.openLink();
      return;
    }
    if (event.key === "Enter" && !event.shiftKey && !mod && !event.altKey && this.enter()) {
      event.preventDefault();
      return;
    }
    if (event.key === "Tab" && !mod && !event.altKey && this.tab(event.shiftKey)) {
      event.preventDefault();
      return;
    }
    if (event.key === "Backspace" && !mod && this.backspace()) event.preventDefault();
  }

  // Enter in a code block is a new line in it (twice at its end leaves it); "```" with a language starts one.
  private enter(): boolean {
    const pre = this.around("pre");
    if (pre !== null) {
      this.codeEnter(pre);
      return true;
    }
    const block = this.around(TEXT_BLOCK);
    const fence = block !== null && block.parentElement !== null && this.isFlow(block.parentElement)
      ? FENCE.exec((block.textContent ?? "").trim()) : null;
    if (block === null || fence === null) return false;
    const lang = (fence[1] ?? "").toLowerCase();
    const made = this.draw(lang ? { type: "code", lang, text: "" } : { type: "code", text: "" });
    block.replaceWith(made);
    this.caretInCode(made);
    this.changed();
    return true;
  }

  private codeEnter(pre: HTMLElement): void {
    const range = this.range();
    if (range === null) return;
    const head = document.createRange();
    head.setStart(pre, 0);
    head.setEnd(range.startContainer, range.startOffset);
    const tail = document.createRange();
    tail.setStart(range.endContainer, range.endOffset);
    tail.setEnd(pre, pre.childNodes.length);
    const before = codeText(head.cloneContents(), true);
    const after = codeText(tail.cloneContents(), true);
    if (before.endsWith("\n") && (after === "" || after === "\n")) {
      // An empty last line: the code ends there and a paragraph follows (a new line kept for a last line that is empty).
      const kept = before.slice(0, -1);
      pre.textContent = kept === "" || kept.endsWith("\n") ? `${kept}\n` : kept;
      const next = pre.nextElementSibling;
      const paragraph = next !== null && next.matches(TEXT_BLOCK) && !hasContent(next) ? next : this.emptyParagraph();
      if (paragraph !== next) pre.after(paragraph);
      this.caretIn(paragraph, false);
      this.changed();
      return;
    }
    exec("insertLineBreak");
  }

  // Tab in a table goes to the next cell (a new row after the last one); in a list it indents the item.
  private tab(back: boolean): boolean {
    const cell = this.around<HTMLTableCellElement>("td, th");
    if (cell !== null) {
      const table = cell.closest("table");
      if (table === null) return false;
      const cells = [...table.rows].flatMap((row) => [...row.cells]);
      const index = cells.indexOf(cell) + (back ? -1 : 1);
      if (index < 0) return true;
      if (index >= cells.length) {
        if (table.rows.length >= MAX_ROWS) return true;
        this.#cell = cells[cells.length - 1] ?? cell;
        this.tableAction("row-add");
        this.changed();
        return true;
      }
      const target = cells[index];
      if (target) this.caretIn(target, true);
      return true;
    }
    if (this.around("li") !== null) {
      exec(back ? "outdent" : "indent");
      this.changed();
      return true;
    }
    return false;
  }

  // Backspace in an empty code block makes it a paragraph again.
  private backspace(): boolean {
    const pre = this.around("pre");
    if (pre === null || codeText(pre) !== "") return false;
    const paragraph = this.emptyParagraph();
    pre.replaceWith(paragraph);
    this.caretIn(paragraph, false);
    this.changed();
    return true;
  }

  // A line's start typed as Markdown: "# " a heading, "- " a list, "> " a quote, "```" a code block...
  private shortcut(event: InputEvent): void {
    if (!event.inputType.startsWith("insert") || !(event.data ?? "").endsWith(" ")) return;
    const range = this.range();
    const block = this.around(TEXT_BLOCK);
    if (range === null || !range.collapsed || block === null || block.parentElement === null || !this.isFlow(block.parentElement)) return;
    if (block.localName !== "p" && block.localName !== "div") return;
    const head = document.createRange();
    head.setStart(block, 0);
    head.setEnd(range.startContainer, range.startOffset);
    const start = SHORTCUT.exec(head.toString().replace(/ /g, " "))?.[1];
    if (start === undefined) return;
    select(head);
    exec("delete");
    if (start.startsWith("#")) exec("formatBlock", `<h${start.length}>`);
    else if (start === "-" || start === "*") this.list("bullet");
    else if (start === "1.") this.list("number");
    else if (start.startsWith("[")) this.list("check");
    else if (start === ">") this.wrap(this.draw({ type: "quote", blocks: [] }));
    else this.toggleCodeBlock();
    this.changed();
  }

  // A new item of a check list starts unticked (a browser copies the item it split).
  private freshItem(): void {
    const item = this.around("li");
    if (item !== null && item.parentElement?.matches('ul[data-list="check"]') === true && !hasContent(item)) item.dataset["checked"] = "false";
  }

  // A click on a check list item's box ticks it (the box is drawn in the item's room on the left).
  private tickByClick(event: MouseEvent): void {
    const item = event.target instanceof Element ? event.target.closest<HTMLElement>("li") : null;
    if (item === null || !this.#surface.contains(item) || item.parentElement?.matches('ul[data-list="check"]') !== true) return;
    const room = parseFloat(getComputedStyle(item).paddingLeft) || 0;
    if (event.clientX - item.getBoundingClientRect().left > room) return;
    item.dataset["checked"] = item.dataset["checked"] === "true" ? "false" : "true";
    this.changed();
  }

  // The toolbar is one stop for Tab: the arrows go along its buttons.
  private rove(event: KeyboardEvent): void {
    if (!(event.target instanceof HTMLButtonElement)) return;
    const buttons = this.visibleButtons();
    const index = buttons.indexOf(event.target);
    const last = buttons.length - 1;
    const next = event.key === "ArrowRight" ? (index + 1) % buttons.length
      : event.key === "ArrowLeft" ? (index - 1 + buttons.length) % buttons.length
        : event.key === "Home" ? 0 : event.key === "End" ? last : -1;
    const target = buttons[next];
    if (next < 0 || target === undefined) return;
    event.preventDefault();
    for (const button of buttons) button.tabIndex = -1;
    target.tabIndex = 0;
    target.focus();
  }

  private visibleButtons(): HTMLButtonElement[] {
    return [...this.#toolbar.querySelectorAll<HTMLButtonElement>("button")].filter((b) => !b.hidden && b.closest("[hidden]") === null);
  }

  // ---- Mentions -------------------------------------------------------------------------------------------------------

  private startMention(): void {
    const selection = document.getSelection();
    const node = selection?.anchorNode;
    const before = node instanceof Text ? node.data.slice(0, selection?.anchorOffset ?? 0) : "";
    exec("insertText", before === "" || /\s$/.test(before) ? "@" : " @");
  }

  // Typing after an "@" that starts a word lists the people whose names it starts.
  private mentionCheck(): void {
    const selection = document.getSelection();
    const node = selection?.anchorNode;
    if (selection === null || !selection.isCollapsed || !(node instanceof Text) || !this.#surface.contains(node)
      || node.parentElement?.closest("pre, code") != null) {
      this.closeMentions();
      return;
    }
    const before = node.data.slice(0, selection.anchorOffset);
    const at = before.lastIndexOf("@");
    const query = at < 0 ? "" : before.slice(at + 1);
    const startsWord = at === 0 || (at > 0 && /\s/.test(before.charAt(at - 1)));
    const dismissed = this.#dismissed !== null && this.#dismissed.node === node && this.#dismissed.at === at;
    if (at < 0 || !startsWord || dismissed || query.includes("\n") || query.length > 40) {
      this.closeMentions();
      return;
    }
    this.#matches = peopleMatching(this.people, query);
    if (this.#matches.length === 0) {
      this.closeMentions();
      return;
    }
    this.#mention = { node, at };
    this.#active = 0;
    this.drawMentions();
  }

  private mentionKey(event: KeyboardEvent): boolean {
    const count = this.#matches.length;
    if (event.key === "ArrowDown" || event.key === "ArrowUp") {
      event.preventDefault();
      this.#active = (this.#active + (event.key === "ArrowDown" ? 1 : -1) + count) % count;
      this.drawMentions();
      return true;
    }
    if (event.key === "Enter" || event.key === "Tab") {
      event.preventDefault();
      const person = this.#matches[this.#active];
      if (person) this.chooseMention(person);
      return true;
    }
    if (event.key === "Escape") {
      event.preventDefault();
      event.stopPropagation();
      this.#dismissed = this.#mention;
      this.closeMentions();
      return true;
    }
    return false;
  }

  // The "@" and what was typed after it become the person's chip, a space after it.
  private chooseMention(person: MentionPerson): void {
    const spot = this.#mention;
    const selection = document.getSelection();
    if (spot === null || selection === null || !spot.node.isConnected) {
      this.closeMentions();
      return;
    }
    const end = selection.anchorNode === spot.node ? selection.anchorOffset : spot.node.length;
    const range = document.createRange();
    range.setStart(spot.node, spot.at);
    range.setEnd(spot.node, Math.max(end, spot.at + 1));
    range.deleteContents();
    const chip = this.draw({ type: "paragraph", content: [{ mention: person.id.toLowerCase() }] }).firstChild ?? document.createTextNode(`@${person.name}`);
    const space = document.createTextNode(" ");
    range.insertNode(space);
    range.insertNode(chip);
    const after = document.createRange();
    after.setStart(space, 1);
    after.collapse(true);
    select(after);
    this.closeMentions();
    this.changed();
  }

  private drawMentions(): void {
    drawMentionMenu(this.#menu, this.#matches, this.#active, (person) => this.chooseMention(person));
    const host = this.getBoundingClientRect();
    let caret = this.range()?.getBoundingClientRect();
    if (caret === undefined || (caret.width === 0 && caret.height === 0)) caret = (this.#mention?.node.parentElement ?? this.#surface).getBoundingClientRect();
    this.#menu.style.top = `${caret.bottom - host.top + 4}px`;
    this.#menu.style.left = `${Math.max(0, Math.min(caret.left - host.left, host.width - this.#menu.offsetWidth))}px`;
  }

  private closeMentions(): void {
    this.#menu.hidden = true;
    this.#mention = null;
  }

  private allNames(): People {
    return [...this.names, ...this.people];
  }

  // ---- The popover under the toolbar ----------------------------------------------------------------------------------

  private openPopover(content: HTMLElement, focus: HTMLElement | null): void {
    if (document.activeElement === this.#surface) this.#saved = this.range()?.cloneRange() ?? this.#saved;
    this.#popover.replaceChildren(content);
    this.#popover.hidden = false;
    this.#popover.style.top = `${this.#toolbar.offsetTop + this.#toolbar.offsetHeight + 4}px`;
    focus?.focus();
  }

  private closePopover(back = false): void {
    if (this.#popover.hidden) return;
    this.#popover.hidden = true;
    this.#popover.replaceChildren();
    if (back) this.restore();
  }

  private say(text: string): void {
    this.#status.textContent = text;
    this.#status.hidden = text === "";
  }

  // ---- What the toolbar shows -----------------------------------------------------------------------------------------

  private selectionMoved(): void {
    const range = this.range();
    if (range === null) return;
    this.#saved = range.cloneRange();
    this.state();
    if (!this.#menu.hidden) this.mentionCheck(); // the caret left the "@…": the list goes
  }

  private state(): void {
    if (!this.#built) return;
    const pressed = (command: string, on: boolean): void => {
      this.#toolbar.querySelector(`[data-command="${command}"]`)?.setAttribute("aria-pressed", String(on));
    };
    const pre = this.around("pre");
    const block = this.around(TEXT_BLOCK);
    const tag = block?.localName ?? "p";
    this.#style.value = tag === "h1" || tag === "h2" || tag === "h3" ? tag : "p";
    this.#style.disabled = pre !== null;
    for (const [command, name] of [["bold", "bold"], ["italic", "italic"], ["underline", "underline"], ["strike", "strikeThrough"]] as const) {
      pressed(command, commandState(name));
    }
    pressed("code", this.around("code") !== null && pre === null);
    pressed("link", this.around("a") !== null);
    const list = this.around("ul, ol");
    const checks = list?.matches('ul[data-list="check"]') === true;
    pressed("bullet", list?.localName === "ul" && !checks);
    pressed("number", list?.localName === "ol");
    pressed("check", checks);
    pressed("quote", this.around("blockquote") !== null);
    pressed("block", pre !== null);
    this.#panel = this.around("[data-tone]");
    pressed("panel", this.#panel !== null);

    // What the caret is in shows its own tools.
    this.#item = checks ? this.around("li") : null;
    this.#checkTools.hidden = this.#item === null;
    pressed("tick", this.#item?.dataset["checked"] === "true");
    this.#cell = this.around<HTMLTableCellElement>("td, th");
    this.#tableTools.hidden = this.#cell === null;
    const table = this.#cell?.closest("table") ?? null;
    if (table !== null) {
      const rows = [...table.rows];
      pressed("header", rows[0]?.cells[0]?.localName === "th");
      const button = (command: string): HTMLButtonElement | null => this.#toolbar.querySelector(`[data-command="${command}"]`);
      const rowAdd = button("row-add");
      if (rowAdd) rowAdd.disabled = rows.length >= MAX_ROWS;
      const columnAdd = button("column-add");
      if (columnAdd) columnAdd.disabled = Math.max(...rows.map((r) => r.cells.length)) >= MAX_COLUMNS;
    }
    this.#code = pre;
    this.#codeTools.hidden = pre === null;
    if (pre !== null && document.activeElement !== this.#language) this.#language.value = pre.dataset["lang"] ?? "";
    this.#panelTools.hidden = this.#panel === null;
    const tone = this.#panel?.dataset["tone"];
    if (tone !== undefined) this.#tone.value = tone;
    const image = this.#toolbar.querySelector<HTMLButtonElement>('[data-command="image"]');
    if (image) image.hidden = this.attach === null && this.allPictures().length === 0;
    // The toolbar keeps one stop for Tab.
    const buttons = this.visibleButtons();
    if (!buttons.some((b) => b.tabIndex === 0) && buttons[0]) buttons[0].tabIndex = 0;
  }

  // ---- Keeping the surface in shape -------------------------------------------------------------------------------------

  // After every change: words at the top stand in paragraphs, a line to type on follows a table or a code block, a check
  // list's items carry their tick, mentions and pictures stay atoms, and the placeholder shows only when it is empty.
  private tidy(): void {
    const surface = this.#surface;
    const bare = (node: ChildNode): boolean => !(node instanceof HTMLElement && TOP_BLOCKS.has(node.localName));
    if ([...surface.childNodes].some(bare)) {
      this.keep(() => {
        let run: ChildNode[] = [];
        const flush = (before: ChildNode | null): void => {
          if (run.length === 0) return;
          if (run.every((node) => node.nodeType === Node.TEXT_NODE && (node.nodeValue ?? "") === "")) run.forEach((node) => node.remove());
          else {
            const paragraph = document.createElement("p");
            surface.insertBefore(paragraph, before);
            paragraph.append(...run);
          }
          run = [];
        };
        for (const child of [...surface.childNodes]) {
          if (bare(child)) run.push(child);
          else flush(child);
        }
        flush(null);
      });
    }
    for (const wrapper of [...surface.querySelectorAll("blockquote, [data-tone]")]) if (wrapper.firstChild === null) wrapper.remove();
    const last = surface.lastElementChild;
    if (last === null || !last.matches(`${TEXT_BLOCK}, ul, ol`)) surface.append(this.emptyParagraph());
    for (const item of surface.querySelectorAll<HTMLElement>("li")) {
      const check = item.parentElement?.matches('ul[data-list="check"]') === true;
      if (check && item.dataset["checked"] === undefined) item.dataset["checked"] = "false";
      else if (!check && item.dataset["checked"] !== undefined) delete item.dataset["checked"];
    }
    for (const atom of surface.querySelectorAll<HTMLElement>("[data-mention], [data-file]")) {
      if (atom.contentEditable !== "false") atom.contentEditable = "false";
    }
    surface.classList.toggle("is-empty", surface.childElementCount === 1 && (surface.textContent ?? "") === ""
      && surface.querySelector("[data-mention], [data-file], hr, table, li, pre") === null);
  }

  // Changes the DOM around the selection and puts the selection back (the nodes it was in are moved, not made again).
  private keep(change: () => void): void {
    const selection = document.getSelection();
    const inside = selection !== null && selection.rangeCount > 0 && this.#surface.contains(selection.anchorNode);
    const saved = inside ? [selection.anchorNode, selection.anchorOffset, selection.focusNode, selection.focusOffset] as const : null;
    change();
    if (saved === null || selection === null) return;
    const [anchor, anchorOffset, focus, focusOffset] = saved;
    if (anchor === null || focus === null || !anchor.isConnected || !focus.isConnected) return;
    try {
      selection.setBaseAndExtent(anchor, anchorOffset, focus, focusOffset);
    } catch {
      // the offsets no longer fit: the browser's selection stays
    }
  }

  // ---- Where the caret is -------------------------------------------------------------------------------------------

  // The selection, when it is in the text.
  private range(): Range | null {
    const selection = document.getSelection();
    if (selection === null || selection.rangeCount === 0) return null;
    const range = selection.getRangeAt(0);
    return this.#surface.contains(range.startContainer) ? range : null;
  }

  // The nearest element around the caret (the one a tool last saw while the focus is in the toolbar), inside the text.
  private around<T extends HTMLElement = HTMLElement>(selector: string): T | null {
    const node = this.range()?.startContainer ?? this.#saved?.startContainer ?? null;
    const start = node instanceof Element ? node : node?.parentElement ?? null;
    const found = start?.closest<T>(selector) ?? null;
    return found !== null && (found as HTMLElement) !== this.#surface && this.#surface.contains(found) ? found : null;
  }

  // The block a position is in, at the level of the text (or of the quote or panel it is in), and that level.
  private anchorOf(node: Node, offset: number): Anchor | null {
    const at: Node = node instanceof Element && node.childNodes.length > 0 ? node.childNodes[Math.min(offset, node.childNodes.length - 1)] ?? node : node;
    let container: HTMLElement = this.#surface;
    for (;;) {
      let child: Node | null = at;
      while (child !== null && child.parentNode !== container) child = child.parentNode;
      if (!(child instanceof HTMLElement)) return null;
      if ((child.localName === "blockquote" || child.dataset["tone"] !== undefined) && child !== at && child.contains(at)) {
        container = child;
        continue;
      }
      return { container, block: child };
    }
  }

  private isFlow(element: HTMLElement): boolean {
    return element === this.#surface || element.localName === "blockquote" || element.dataset["tone"] !== undefined;
  }

  private caretIn(element: Element, atEnd: boolean): void {
    const range = document.createRange();
    range.selectNodeContents(element);
    range.collapse(!atEnd);
    select(range);
  }

  // In a code block: at its end, before the new line that only gives the last line its height.
  private caretInCode(pre: HTMLElement): void {
    const text = pre.lastChild;
    if (text instanceof Text && text.data.endsWith("\n")) {
      const range = document.createRange();
      range.setStart(text, text.data.length - 1);
      range.collapse(true);
      select(range);
    } else {
      this.caretIn(pre, true);
    }
  }

  private caretAtEnd(): void {
    const last = this.#surface.lastElementChild;
    if (last !== null) this.caretIn(last, true);
  }

  private endRange(): Range {
    const range = document.createRange();
    range.selectNodeContents(this.#surface.lastElementChild ?? this.#surface);
    range.collapse(false);
    return range;
  }

  private placeAt(at: Range | null): void {
    if (at !== null && this.#surface.contains(at.startContainer)) {
      if (document.activeElement !== this.#surface) this.#surface.focus({ preventScroll: true });
      select(at);
    } else if (this.range() === null) {
      this.caretAtEnd();
    }
  }

  // ---- Drawing pieces (the shape is rich-text.ts's render) ------------------------------------------------------------

  private context(): RenderContext {
    return { names: this.allNames(), me: this.me, file: (id) => this.picture(id), editing: true };
  }

  private draw(block: Block): HTMLElement {
    return render({ v: 1, blocks: [block] }, this.context())[0] ?? document.createElement("p");
  }

  private emptyParagraph(): HTMLElement {
    return this.draw({ type: "paragraph", content: [] });
  }
}

function group(...children: (HTMLElement | string)[]): HTMLSpanElement {
  const span = document.createElement("span");
  span.className = "rich-tool-group";
  span.append(...children);
  return span;
}

function icon(name: string): SVGSVGElement {
  return lineDrawing(ICONS[name] ?? "", "rich-icon");
}

function exec(command: string, value?: string): void {
  try {
    document.execCommand(command, false, value);
  } catch {
    // a browser without the command: nothing happens
  }
}

function commandState(command: string): boolean {
  try {
    return document.queryCommandState(command);
  } catch {
    return false;
  }
}

function select(range: Range): void {
  const selection = document.getSelection();
  if (selection === null) return;
  selection.removeAllRanges();
  selection.addRange(range);
}

function hasContent(element: Element): boolean {
  return (element.textContent ?? "").replace(/[\s​]/g, "") !== "" || element.querySelector("[data-mention], [data-file], hr, table, img") !== null;
}

// What was typed as a link: an address with its scheme, a bare one as https, an e-mail address as mailto; null: not one.
function linkFrom(typed: string): string | null {
  const text = typed.trim();
  if (text === "" || /\s/.test(text)) return null;
  const href = /^[a-z][a-z0-9+.-]*:/i.test(text) ? text : text.includes("@") && !text.includes("/") ? `mailto:${text}` : `https://${text}`;
  return safeLink(href) ? href : null;
}

function caretAtPoint(x: number, y: number): Range | null {
  if (typeof document.caretPositionFromPoint === "function") {
    const position = document.caretPositionFromPoint(x, y);
    if (position === null) return null;
    const range = document.createRange();
    range.setStart(position.offsetNode, position.offset);
    range.collapse(true);
    return range;
  }
  return typeof document.caretRangeFromPoint === "function" ? document.caretRangeFromPoint(x, y) : null;
}

function modifier(): string {
  return /Mac|iPhone|iPad/.test(navigator.userAgent) ? "⌘" : "Ctrl";
}

// The editor's stylesheet: the ticket page links it; a page that only opens "Create ticket" gets it from here.
export function useEditorStyles(): void {
  if (document.querySelector('link[href$="css/rich-text.css"]') !== null) return;
  const link = document.createElement("link");
  link.rel = "stylesheet";
  link.href = "css/rich-text.css";
  document.head.append(link);
}

customElements.define("bpm-rich-editor", RichEditor);

declare global {
  interface HTMLElementTagNameMap {
    "bpm-rich-editor": RichEditor;
  }
}
