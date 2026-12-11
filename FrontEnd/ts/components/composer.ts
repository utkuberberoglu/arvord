// <bpm-composer> - writing a message: a box that grows with its text (Enter sends, Shift+Enter starts a new line), files
// to attach (📎, pasted or dropped: each is uploaded at once and shown until the message goes) and Send. Typing "@" lists
// the people to mention (MentionPicker); a chosen person goes into the sent text as <@Id>. It announces "send"
// { body, fileIds } - the screen posts it and empties the box once it went - and, while one types, "typing" at most
// every few seconds (the channel's other people see "… is typing"). Its own words are in the screens' language; a box in a
// page's HTML is made before the language's file is loaded, so the page calls relabel() once it is.
import { uploadAttachment } from "../api/files.js";
import type { PersonOptionDto } from "../api/types.js";
import { errorText, textElement } from "../dom.js";
import { t } from "../i18n.js";

const TYPING_EVERY_MS = 3000;
// The people offered after "@" at once.
const MENU_SIZE = 8;
// A mention as a message's text holds it (the backend's MessageText).
const MENTION_TOKEN = /<@([0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{12})>/g;

/** Someone who can be mentioned. */
export interface MentionPerson {
  id: string;
  name: string;
  detail?: string | null;
}

export interface ComposerSend {
  body: string;
  fileIds: string[];
}

/** The text with each <@Id> written as "@Name", to be edited; people: the message's mentions. */
export function mentionNames(body: string, people: readonly PersonOptionDto[]): string {
  const names = new Map(people.map((p) => [(p.id ?? "").toLowerCase(), p.name ?? t("richText.unknown")]));
  return body.replace(MENTION_TOKEN, (_token, id: string) => `@${names.get(id.toLowerCase()) ?? t("richText.unknown")}`);
}

/** The people a "@" query finds, a list's worth: every word typed starts one of the name's words ("ay ka" finds "Ayşe Kaya"). */
export function peopleMatching(people: readonly MentionPerson[], query: string): MentionPerson[] {
  const words = query.toLocaleLowerCase("tr").split(/\s+/).filter(Boolean);
  return people
    .filter((person) => {
      const parts = person.name.toLocaleLowerCase("tr").split(/\s+/);
      return words.every((word) => parts.some((part) => part.startsWith(word)));
    })
    .slice(0, MENU_SIZE);
}

/** The "@" list of a writing box, hidden until something is typed (the chat's box, the tickets' rich editor). */
export function mentionMenu(): HTMLUListElement {
  const menu = document.createElement("ul");
  menu.className = "mention-menu";
  menu.setAttribute("role", "listbox");
  menu.setAttribute("aria-label", t("composer.peopleToMention"));
  menu.hidden = true;
  return menu;
}

/** Shows the "@" list: a row a person, the active one marked; pressing a row chooses it (the box keeps the focus). */
export function drawMentionMenu(menu: HTMLUListElement, people: readonly MentionPerson[], active: number, choose: (person: MentionPerson) => void): void {
  menu.setAttribute("aria-label", t("composer.peopleToMention")); // a list made before the screens' language was loaded
  menu.replaceChildren(
    ...people.map((person, index) => {
      const row = document.createElement("li");
      row.className = "mention-option";
      row.setAttribute("role", "option");
      row.setAttribute("aria-selected", String(index === active));
      row.append(textElement("span", person.name, "mention-option-name"));
      if (person.detail) row.append(textElement("span", person.detail, "mention-option-detail"));
      row.addEventListener("mousedown", (event) => {
        event.preventDefault(); // the box keeps the focus
        choose(person);
      });
      return row;
    }),
  );
  menu.hidden = false;
}

/**
 * "@" in a writing box: as one types a name after it, the people it matches; Enter, Tab or a click chooses one
 * ("@Ayşe Kaya " goes into the text). tokens() gives the text to send with each chosen name as <@Id> - by the person
 * chosen, never by a name looked up afterwards (two people can share a name).
 */
export class MentionPicker {
  readonly #box: HTMLTextAreaElement;
  readonly #people: () => readonly MentionPerson[];
  readonly #menu = mentionMenu();
  readonly #chosen = new Map<string, string>(); // "@Name" in the text -> the person's Id
  #matches: MentionPerson[] = [];
  #active = 0;
  #at = -1; // where the "@" being typed is
  #done = -1; // the "@" a person was just chosen for: it does not open the list again

  constructor(box: HTMLTextAreaElement, host: HTMLElement, people: () => readonly MentionPerson[]) {
    this.#box = box;
    this.#people = people;
    host.append(this.#menu);
    box.addEventListener("input", () => this.update());
    box.addEventListener("click", () => this.update());
    box.addEventListener("keydown", (event) => this.key(event));
    box.addEventListener("blur", () => this.close());
  }

  /** Whether the list is open (Enter, Tab, Escape and the arrows are its own then). */
  get open(): boolean {
    return !this.#menu.hidden;
  }

  /** People already in the text (an edited message's mentions): their names stay theirs. */
  know(people: readonly PersonOptionDto[]): void {
    for (const person of people) if (person.id && person.name) this.#chosen.set(`@${person.name}`, person.id);
  }

  /** The text to send: each chosen person's name as <@Id> (the longest names first: "@Ali Can Demir" is not "@Ali Can"). */
  tokens(text: string): string {
    let result = text;
    for (const name of [...this.#chosen.keys()].sort((a, b) => b.length - a.length)) {
      result = result.split(name).join(`<@${this.#chosen.get(name)}>`);
    }
    return result;
  }

  /** Forgets who was chosen (the message went). */
  reset(): void {
    this.#chosen.clear();
    this.#done = -1;
    this.close();
  }

  private update(): void {
    const caret = this.#box.selectionStart;
    const before = this.#box.value.slice(0, caret);
    if (this.#done >= 0 && this.#box.value.charAt(this.#done) !== "@") this.#done = -1;
    const at = before.lastIndexOf("@");
    const query = at < 0 ? "" : before.slice(at + 1);
    const startsWord = at === 0 || (at > 0 && /\s/.test(before.charAt(at - 1)));
    if (at < 0 || !startsWord || at === this.#done || query.includes("\n") || query.length > 40) {
      this.close();
      return;
    }
    this.#matches = peopleMatching(this.#people(), query);
    if (this.#matches.length === 0) {
      this.close();
      return;
    }
    this.#at = at;
    this.#active = 0;
    this.draw();
  }

  private key(event: KeyboardEvent): void {
    if (!this.open) return;
    if (event.key === "ArrowDown" || event.key === "ArrowUp") {
      event.preventDefault();
      const step = event.key === "ArrowDown" ? 1 : -1;
      this.#active = (this.#active + step + this.#matches.length) % this.#matches.length;
      this.draw();
    } else if (event.key === "Enter" || event.key === "Tab") {
      event.preventDefault();
      const person = this.#matches[this.#active];
      if (person) this.choose(person);
    } else if (event.key === "Escape") {
      event.preventDefault();
      this.close();
    }
  }

  private choose(person: MentionPerson): void {
    const caret = this.#box.selectionStart;
    const value = this.#box.value;
    const name = `@${person.name}`;
    this.#box.value = `${value.slice(0, this.#at)}${name} ${value.slice(caret)}`;
    const end = this.#at + name.length + 1;
    this.#box.setSelectionRange(end, end);
    this.#chosen.set(name, person.id);
    this.#done = this.#at;
    this.close();
    this.#box.dispatchEvent(new Event("input", { bubbles: true }));
  }

  private draw(): void {
    drawMentionMenu(this.#menu, this.#matches, this.#active, (person) => this.choose(person));
  }

  private close(): void {
    this.#menu.hidden = true;
  }
}

// A file being attached: uploading (no id, no error), in (id), or refused (error).
interface Attachment {
  name: string;
  id: string | null;
  error: string | null;
}

export class Composer extends HTMLElement {
  #box = document.createElement("textarea");
  #send = document.createElement("button");
  #attach = document.createElement("button");
  #chooser = document.createElement("input");
  #files = document.createElement("ul");
  #mentions: MentionPicker | null = null;
  #attachments: Attachment[] = [];
  #disabled = false;
  #compact = false;
  #lastTyping = 0;
  /** Everyone who can be mentioned. */
  people: readonly MentionPerson[] = [];

  /**
   * The compact look (a narrow panel - a meeting's chat; Sally, 2026-10-27): one rounded field holding 📎, the text and
   * ➤ send, which is lit when there is something to send. The channel's box keeps its own look.
   */
  set compact(value: boolean) {
    this.#compact = value;
    if (this.childElementCount > 0) this.look();
  }

  connectedCallback(): void {
    if (this.childElementCount > 0) return;
    this.classList.add("composer");
    this.#box.rows = 1;
    this.#box.className = "composer-box";
    this.#send.type = "button";
    this.#attach.type = "button";
    this.#attach.textContent = "📎";
    this.words();
    this.look();
    this.#chooser.type = "file";
    this.#chooser.multiple = true;
    this.#chooser.hidden = true;
    this.#files.className = "composer-files";
    this.#files.hidden = true;
    const row = document.createElement("div");
    row.className = "composer-row";
    row.append(this.#attach, this.#box, this.#send);
    this.append(this.#files, row, this.#chooser);
    this.#mentions = new MentionPicker(this.#box, this, () => this.people);

    this.#box.addEventListener("keydown", (event) => {
      if (event.defaultPrevented || this.#mentions?.open) return; // the list of people has it
      if (event.key === "Enter" && !event.shiftKey && !event.isComposing) {
        event.preventDefault();
        this.submit();
      }
    });
    this.#box.addEventListener("input", () => {
      this.fit();
      this.typing();
      this.drawReady();
    });
    this.#box.addEventListener("paste", (event) => {
      const files = [...(event.clipboardData?.files ?? [])];
      if (files.length === 0) return;
      event.preventDefault();
      this.attachFiles(files);
    });
    this.addEventListener("dragover", (event) => {
      if (!this.#disabled && event.dataTransfer?.types.includes("Files")) event.preventDefault();
    });
    this.addEventListener("drop", (event) => {
      const files = [...(event.dataTransfer?.files ?? [])];
      if (files.length === 0) return;
      event.preventDefault();
      this.attachFiles(files);
    });
    this.#attach.addEventListener("click", () => this.#chooser.click());
    this.#chooser.addEventListener("change", () => {
      this.attachFiles([...(this.#chooser.files ?? [])]);
      this.#chooser.value = "";
    });
    this.#send.addEventListener("click", () => this.submit());
  }

  /** Writes the box's own words again, in the screens' language. */
  relabel(): void {
    this.words();
    this.look();
  }

  private words(): void {
    this.#box.setAttribute("aria-label", t("composer.message"));
    this.#attach.title = t("composer.attachFiles");
    this.#attach.setAttribute("aria-label", t("composer.attachFiles"));
  }

  set placeholder(text: string) {
    this.#box.placeholder = text;
  }

  set disabled(value: boolean) {
    this.#disabled = value;
    this.#box.disabled = value;
    this.#attach.disabled = value;
    this.drawFiles();
  }

  /** Empties the box and its attachments (the message went). */
  clear(): void {
    this.#box.value = "";
    this.#attachments = [];
    this.#mentions?.reset();
    this.drawFiles();
    this.fit();
  }

  override focus(): void {
    this.#box.focus();
  }

  private get uploading(): boolean {
    return this.#attachments.some((file) => file.id === null && file.error === null);
  }

  private submit(): void {
    if (this.#disabled || this.uploading) return;
    const fileIds = this.#attachments.flatMap((file) => (file.id === null ? [] : [file.id]));
    if (this.#box.value.trim() === "" && fileIds.length === 0) return;
    const body = this.#mentions?.tokens(this.#box.value) ?? this.#box.value;
    this.dispatchEvent(new CustomEvent<ComposerSend>("send", { detail: { body, fileIds } }));
  }

  // Each file is uploaded at once; the message takes the ones that are in.
  private attachFiles(files: readonly File[]): void {
    if (this.#disabled) return;
    for (const file of files) {
      const attachment: Attachment = { name: file.name || t("composer.file"), id: null, error: null };
      this.#attachments.push(attachment);
      void uploadAttachment(file)
        .then(
          (uploaded) => {
            attachment.id = uploaded.id ?? null;
          },
          (error: unknown) => {
            attachment.error = errorText(error);
          },
        )
        .finally(() => this.drawFiles());
    }
    this.drawFiles();
  }

  private drawFiles(): void {
    this.#files.replaceChildren(
      ...this.#attachments.map((file) => {
        const chip = document.createElement("li");
        chip.className = "composer-file";
        chip.classList.toggle("is-error", file.error !== null);
        chip.append(textElement("span", file.name, "composer-file-name"));
        const state = file.error ?? (file.id === null ? t("composer.uploading") : "");
        if (state) chip.append(textElement("span", state, "composer-file-state"));
        const remove = textElement("button", "×", "btn-link");
        remove.type = "button";
        remove.title = t("common.remove");
        remove.setAttribute("aria-label", t("ticketPage.removeNamed", { name: file.name }));
        remove.addEventListener("click", () => {
          this.#attachments = this.#attachments.filter((other) => other !== file);
          this.drawFiles();
        });
        chip.append(remove);
        return chip;
      }),
    );
    this.#files.hidden = this.#attachments.length === 0;
    this.#send.disabled = this.#disabled || this.uploading;
    this.drawReady();
  }

  // The plain look (Send, a framed 📎) or the compact one (one field, ➤).
  private look(): void {
    this.classList.toggle("is-compact", this.#compact);
    this.#send.className = this.#compact ? "composer-send" : "btn-primary";
    this.#send.textContent = this.#compact ? "➤" : t("composer.send");
    this.#send.title = this.#compact ? t("composer.sendEnter") : "";
    this.#send.setAttribute("aria-label", t("composer.send"));
    this.#attach.className = this.#compact ? "composer-attach" : "btn-secondary composer-attach";
  }

  // Something to send: the text, or a file that is in (the compact look lights its ➤).
  private drawReady(): void {
    this.classList.toggle("is-ready", this.#box.value.trim() !== "" || this.#attachments.some((file) => file.id !== null));
  }

  private typing(): void {
    const now = Date.now();
    if (this.#box.value.trim() === "" || now - this.#lastTyping < TYPING_EVERY_MS) return;
    this.#lastTyping = now;
    this.dispatchEvent(new CustomEvent("typing"));
  }

  // As tall as its text; the stylesheet caps it (then it scrolls).
  private fit(): void {
    this.#box.style.height = "auto";
    this.#box.style.height = `${this.#box.scrollHeight}px`;
  }
}

customElements.define("bpm-composer", Composer);
