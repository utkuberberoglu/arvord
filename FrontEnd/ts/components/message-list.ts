// <bpm-message-list> - messages, the oldest at the top: a line for each day, the writer's initials, name and time over a
// run of their messages, the text (mentions as "@Name", addresses as links), the attachments (an image shown, any other
// file to download), the reactions, "(edited)", "📌 Pinned", a meeting's card (who is in it, Join; over: how long, how
// many), and "This message was deleted." for a removed one. A line
// marks where the unread ones start. In a channel's main flow a message with replies says so ("💬 3 replies"); in a
// thread the message is drawn above its replies (head). Hovering a message offers what the backend allows: React, Reply,
// Pin, and on the caller's own (canEdit) Edit and Delete (asks in the message first). It only draws and announces:
// "older" / "newer" when it is scrolled to an end that has more, "edit" { id, body }, "delete" { id }, "react" { id, emoji },
// "pin" { id, pinned }, "thread" { id }. The screen asks the backend and hands back what it answered.
import { apiUrl } from "../api/http.js";
import type { ChatFileDto, ChatMeetingDto, ChatMessageDto, PersonOptionDto } from "../api/types.js";
import { avatar, linkedText, sizeText, textElement } from "../dom.js";
import { locale, t } from "../i18n.js";
import { MentionPicker, mentionNames } from "./composer.js";
import type { MentionPerson } from "./composer.js";

// A day's line, a message's time, a day in short - in the screens' language (each made once, when first written: the
// language's file is loaded by then).
const FORMATS: Readonly<Record<"day" | "time" | "shortDay", Intl.DateTimeFormatOptions>> = {
  day: { weekday: "long", day: "numeric", month: "long", year: "numeric" },
  time: { hour: "2-digit", minute: "2-digit" },
  shortDay: { day: "numeric", month: "short" },
};
const formats = new Map<string, Intl.DateTimeFormat>();

function formatted(kind: keyof typeof FORMATS, at: Date): string {
  const key = `${locale()} ${kind}`;
  let format = formats.get(key);
  if (format === undefined) {
    format = new Intl.DateTimeFormat(locale(), FORMATS[kind]);
    formats.set(key, format);
  }
  return format.format(at);
}
// A writer's messages this close to each other share one heading.
const RUN_MINUTES = 5;
// Scrolled this near to an end that has more: they are asked for.
const MORE_WITHIN_PX = 80;
// This near to the bottom counts as being there (new ones are then shown at once and read).
const BOTTOM_WITHIN_PX = 40;
// How long the message a hit opened at stays marked.
const HIGHLIGHT_MS = 2500;
const MENTION = /<@([0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{12})>/g;

/** The reactions offered: the backend's one list (ChatDto / MeetingDto.reactions), given by the screen; it takes any other emoji too. */
let offered: readonly string[] = [];

export function offerReactions(list: readonly string[]): void {
  offered = list;
}

export function offeredReactions(): readonly string[] {
  return offered;
}

export interface MessageEdit {
  id: string;
  body: string;
}

export interface MessageReaction {
  id: string;
  emoji: string;
}

export interface MessagePin {
  id: string;
  pinned: boolean;
}

/** How a list is shown (show). */
export interface MessageView {
  userId: string;
  /** The channel can be written in: React, Reply and Pin are offered. */
  canWrite: boolean;
  /** Pin is offered too (default: when it can be written in); a meeting's chat does not pin. */
  canPin?: boolean;
  /** Reply is offered in a main flow (default); a meeting's chat is one thread already. */
  canReply?: boolean;
  /** What the top of a main flow says when nothing is older (default: the start of the conversation) - shown while it is empty too. */
  start?: string;
  hasOlder: boolean;
  hasNewer?: boolean;
  /** The caller's mark in a main flow: the "New" line goes after it. */
  readUpTo?: number;
  /** A thread: its message, drawn above the replies. */
  head?: ChatMessageDto | null;
}

export class MessageList extends HTMLElement {
  #messages: ChatMessageDto[] = [];
  #head: ChatMessageDto | null = null;
  #hasOlder = false;
  #hasNewer = false;
  #canWrite = false;
  #canPin = false;
  #canReply = true;
  #start: string | null = null;
  #readUpTo = Number.MAX_SAFE_INTEGER; // the "New" line goes before the first message by someone else after this
  #userId = "";
  #editing: string | null = null;
  #editor: HTMLElement | null = null; // the open edit box, kept across redraws (its text, caret and mentions stay)
  #confirming: string | null = null;
  #reacting: string | null = null;
  #highlighted: number | null = null;
  #highlightTimer = 0;
  #askedOlder = false;
  #askedNewer = false;
  #draft: HTMLElement | null = null; // a message still being written, last in the list
  /** Everyone who can be mentioned (in an edit). */
  people: readonly MentionPerson[] = [];

  connectedCallback(): void {
    this.classList.add("message-list");
    this.setAttribute("role", "log");
    this.setAttribute("aria-label", t("messageList.messages"));
    this.addEventListener("scroll", () => {
      if (this.scrollTop < MORE_WITHIN_PX && this.#hasOlder && !this.#askedOlder) {
        this.#askedOlder = true;
        this.dispatchEvent(new CustomEvent("older"));
      }
      if (this.#hasNewer && !this.#askedNewer && this.scrollHeight - this.scrollTop - this.clientHeight < MORE_WITHIN_PX) {
        this.#askedNewer = true;
        this.dispatchEvent(new CustomEvent("newer"));
      }
    });
  }

  /** A page of messages (what was shown goes), at its bottom. */
  show(messages: readonly ChatMessageDto[], view: MessageView): void {
    this.#messages = [...messages];
    this.#head = view.head ?? null;
    this.#hasOlder = view.hasOlder;
    this.#hasNewer = view.hasNewer ?? false;
    this.#canWrite = view.canWrite;
    this.#canPin = view.canPin ?? view.canWrite;
    this.#canReply = view.canReply ?? true;
    this.#start = view.start ?? null;
    this.#readUpTo = view.readUpTo ?? Number.MAX_SAFE_INTEGER;
    this.#userId = view.userId;
    this.#editing = null;
    this.#editor = null;
    this.#confirming = null;
    this.#reacting = null;
    this.#highlighted = null;
    this.#askedOlder = false;
    this.#askedNewer = false;
    this.#draft = null;
    this.render();
    this.scrollToBottom();
  }

  /** A message still being written (the assistant's): last in the list, its text as far as it came. The view follows it from the bottom. */
  showDraft(authorName: string, authorId: string, text: string): void {
    const follow = this.atBottom;
    if (this.#draft === null) {
      this.#draft = document.createElement("article");
      this.#draft.className = "message is-first";
      const side = document.createElement("div");
      side.className = "message-side";
      side.append(avatar(authorName, authorId));
      const main = document.createElement("div");
      main.className = "message-main";
      const head = document.createElement("div");
      head.className = "message-head";
      head.append(textElement("strong", authorName));
      main.append(head, textElement("div", "", "message-body"));
      this.#draft.append(side, main);
      this.append(this.#draft);
    }
    this.#draft.querySelector(".message-body")!.textContent = text;
    if (follow) this.scrollToBottom();
  }

  /** The message being written is finished (it comes as a message). */
  clearDraft(): void {
    this.#draft?.remove();
    this.#draft = null;
  }

  /** Newer ones, at the bottom; one already shown is replaced. */
  add(messages: readonly ChatMessageDto[]): void {
    for (const message of messages) {
      const at = this.#messages.findIndex((m) => m.id === message.id);
      if (at >= 0) this.#messages[at] = message;
      else this.#messages.push(message);
    }
    this.#messages.sort((a, b) => (a.number ?? 0) - (b.number ?? 0));
    this.keepingPlace(() => this.render());
  }

  /** Older ones, at the top; the view stays on what it showed. */
  addOlder(messages: readonly ChatMessageDto[], hasOlder: boolean): void {
    const first = this.firstNumber;
    this.#messages = [...messages.filter((m) => first === 0 || (m.number ?? 0) < first), ...this.#messages];
    this.#hasOlder = hasOlder;
    this.#askedOlder = false;
    const fromBottom = this.scrollHeight - this.scrollTop;
    this.render();
    this.scrollTop = this.scrollHeight - fromBottom;
  }

  /** The next ones after the last shown (it was scrolled down to them); the view stays where it was. */
  addNewer(messages: readonly ChatMessageDto[], hasNewer: boolean): void {
    this.#hasNewer = hasNewer;
    this.#askedNewer = false;
    this.add(messages);
  }

  /** A message as the backend has it now (changed, reacted to, pinned); only one that is shown is replaced. */
  replace(message: ChatMessageDto): void {
    if (this.#head?.id === message.id) {
      this.#head = message;
    } else {
      const at = this.#messages.findIndex((m) => m.id === message.id);
      if (at < 0) return;
      this.#messages[at] = message;
    }
    if (this.#editing === message.id) {
      this.#editing = null;
      this.#editor = null;
    }
    if (this.#confirming === message.id) this.#confirming = null;
    if (this.#reacting === message.id) this.#reacting = null;
    this.keepingPlace(() => this.render());
  }

  /** Whether the message is shown here (the thread's message included). */
  has(messageId: string): boolean {
    return this.#head?.id === messageId || this.#messages.some((m) => m.id === messageId);
  }

  /** Stop asking for older ones until the next answer (asking them failed). */
  olderFailed(): void {
    this.#askedOlder = false;
  }

  newerFailed(): void {
    this.#askedNewer = false;
  }

  /** Brings the message with this number into view and marks it for a moment (a hit opened it). */
  highlight(number: number): void {
    this.#highlighted = number;
    this.render();
    this.querySelector<HTMLElement>(`.message[data-number="${number}"]`)?.scrollIntoView({ block: "center" });
    window.clearTimeout(this.#highlightTimer);
    this.#highlightTimer = window.setTimeout(() => {
      this.#highlighted = null;
      this.querySelector(".message.is-highlighted")?.classList.remove("is-highlighted");
    }, HIGHLIGHT_MS);
  }

  get firstNumber(): number {
    return this.#messages[0]?.number ?? 0;
  }

  get lastNumber(): number {
    return this.#messages[this.#messages.length - 1]?.number ?? 0;
  }

  /** There are newer ones than the last one shown (it was opened at a message): new ones are not added at the bottom. */
  get hasNewer(): boolean {
    return this.#hasNewer;
  }

  get atBottom(): boolean {
    return this.scrollHeight - this.scrollTop - this.clientHeight < BOTTOM_WITHIN_PX;
  }

  scrollToBottom(): void {
    this.scrollTop = this.scrollHeight;
  }

  // Redraws without moving what the reader looks at.
  private keepingPlace(redraw: () => void): void {
    const top = this.scrollTop;
    redraw();
    this.scrollTop = top;
  }

  private announce<T>(type: string, detail: T): void {
    this.dispatchEvent(new CustomEvent<T>(type, { detail }));
  }

  private render(): void {
    this.setAttribute("aria-label", t("messageList.messages")); // made before the screens' language was loaded
    const nodes: Node[] = [];
    if (this.#head !== null) {
      nodes.push(this.item(this.#head, true));
      const count = this.#head.replyCount ?? 0;
      nodes.push(textElement("div", count === 0 ? t("messageList.noReplies") : replyCount(count), "message-day"));
      if (this.#hasOlder) nodes.push(textElement("p", t("messageList.olderReplies"), "message-start"));
    } else if (this.#messages.length > 0 || this.#start !== null) {
      nodes.push(textElement("p", this.#hasOlder ? t("messageList.olderMessages") : this.#start ?? t("messageList.start"), "message-start"));
    }
    let previous: ChatMessageDto | null = null;
    let newShown = false;
    for (const message of this.#messages) {
      const newDay = previous === null || dayOf(previous) !== dayOf(message);
      if (newDay) nodes.push(textElement("div", formatted("day", new Date(message.createdAt ?? "")), "message-day"));
      const isNew = !newShown && (message.number ?? 0) > this.#readUpTo && message.authorId !== this.#userId;
      if (isNew) {
        nodes.push(textElement("div", t("messageList.new"), "message-new"));
        newShown = true;
      }
      const startsRun = newDay || isNew || previous === null || previous.authorId !== message.authorId
        || minutesBetween(previous, message) > RUN_MINUTES;
      nodes.push(this.item(message, startsRun));
      previous = message;
    }
    if (this.#hasNewer) nodes.push(textElement("p", t("messageList.newerMessages"), "message-start"));
    if (this.#draft !== null) nodes.push(this.#draft);
    // The edit box moves into the new drawing as it is; it gets its focus back.
    const box = this.#editor?.querySelector("textarea") ?? null;
    const focused = box !== null && box === document.activeElement;
    const caret = box?.selectionStart ?? 0;
    this.replaceChildren(...nodes);
    if (focused && box.isConnected) {
      box.focus();
      box.setSelectionRange(caret, caret);
    }
  }

  private item(message: ChatMessageDto, startsRun: boolean): HTMLElement {
    const at = new Date(message.createdAt ?? "");
    const item = document.createElement("article");
    item.className = startsRun ? "message is-first" : "message";
    item.dataset["number"] = String(message.number ?? 0);
    item.classList.toggle("is-mentioning-me", mentionsReader(message, this.#userId));
    item.classList.toggle("is-highlighted", message.number === this.#highlighted);
    const side = document.createElement("div");
    side.className = "message-side";
    side.append(startsRun ? avatar(message.authorName, message.authorId) : time(at, "message-time-side"));
    const main = document.createElement("div");
    main.className = "message-main";
    if (startsRun) {
      const head = document.createElement("div");
      head.className = "message-head";
      head.append(textElement("strong", message.authorName ?? ""), time(at, "message-time"));
      main.append(head);
    }
    if (message.isPinned) main.append(textElement("p", t("messageList.pinned"), "message-pinned"));
    main.append(this.#editing === message.id ? (this.#editor ??= this.editor(message))
      : message.meeting && !message.isDeleted ? meetingCard(message.meeting)
      : messageBody(message, this.#userId));
    if (!message.isDeleted && this.#editing !== message.id) {
      const files = attachments(message.files ?? []);
      if (files !== null) main.append(files);
      const reactions = this.reactions(message);
      if (reactions !== null) main.append(reactions);
    }
    if (this.#head === null && (message.replyCount ?? 0) > 0) main.append(this.replies(message));
    if (this.#confirming === message.id) main.append(this.confirm(message));
    item.append(side, main);
    const actions = this.actions(message);
    if (actions !== null) item.append(actions);
    return item;
  }

  private actions(message: ChatMessageDto): HTMLElement | null {
    if (message.isDeleted || this.#editing === message.id || this.#confirming === message.id) return null;
    const id = message.id ?? "";
    const buttons: HTMLButtonElement[] = [];
    const add = (label: string, run: () => void): void => {
      const button = textElement("button", label, "btn-link");
      button.type = "button";
      button.addEventListener("click", run);
      buttons.push(button);
    };
    if (this.#canWrite) {
      add(t("messageList.react"), () => {
        this.#reacting = this.#reacting === id ? null : id;
        this.keepingPlace(() => this.render());
      });
      if (this.#head === null && this.#canReply) add(t("messageList.reply"), () => this.announce("thread", { id }));
      if (this.#canPin) add(message.isPinned ? t("messageList.unpin") : t("messageList.pin"), () => this.announce<MessagePin>("pin", { id, pinned: !message.isPinned }));
    }
    if (message.canEdit) {
      add(t("common.edit"), () => {
        this.#editing = id;
        this.#editor = null;
        this.#confirming = null;
        this.#reacting = null;
        this.keepingPlace(() => this.render());
        this.querySelector<HTMLTextAreaElement>(".message-editor textarea")?.focus();
      });
      add(t("common.delete"), () => {
        this.#confirming = id;
        this.#editing = null;
        this.#editor = null;
        this.#reacting = null;
        this.keepingPlace(() => this.render());
      });
    }
    if (buttons.length === 0) return null;
    const actions = document.createElement("div");
    actions.className = "message-actions";
    actions.classList.toggle("is-open", this.#reacting === id);
    actions.append(...buttons);
    if (this.#reacting === id) actions.append(this.palette(id));
    return actions;
  }

  private palette(id: string): HTMLElement {
    const palette = document.createElement("div");
    palette.className = "message-palette";
    palette.setAttribute("role", "group");
    palette.setAttribute("aria-label", t("messageList.chooseReaction"));
    for (const emoji of offered) {
      const button = textElement("button", emoji, "message-emoji");
      button.type = "button";
      button.title = t("messageList.reactWith", { emoji });
      button.addEventListener("click", () => this.announce<MessageReaction>("react", { id, emoji }));
      palette.append(button);
    }
    return palette;
  }

  private reactions(message: ChatMessageDto): HTMLElement | null {
    const reactions = message.reactions ?? [];
    if (reactions.length === 0) return null;
    const row = document.createElement("div");
    row.className = "message-reactions";
    for (const reaction of reactions) {
      const mine = reaction.mine ?? false;
      const chip = textElement("button", `${reaction.emoji ?? ""} ${reaction.count ?? 0}`, "reaction");
      chip.type = "button";
      chip.classList.toggle("is-mine", mine);
      chip.title = (reaction.names ?? []).join(", ");
      chip.setAttribute("aria-pressed", String(mine));
      chip.disabled = !this.#canWrite;
      chip.addEventListener("click", () => this.announce<MessageReaction>("react", { id: message.id ?? "", emoji: reaction.emoji ?? "" }));
      row.append(chip);
    }
    return row;
  }

  private replies(message: ChatMessageDto): HTMLElement {
    const count = message.replyCount ?? 0;
    const last = message.lastReplyAt ? t("messageList.lastReply", { when: shortWhen(new Date(message.lastReplyAt)) }) : "";
    const link = textElement("button", `💬 ${replyCount(count)}${last}`, "message-replies");
    link.type = "button";
    link.addEventListener("click", () => this.announce("thread", { id: message.id ?? "" }));
    return link;
  }

  private editor(message: ChatMessageDto): HTMLElement {
    const editor = document.createElement("div");
    editor.className = "message-editor";
    const box = document.createElement("textarea");
    box.value = mentionNames(message.body ?? "", message.mentions ?? []);
    box.rows = Math.min(8, Math.max(2, box.value.split("\n").length));
    box.setAttribute("aria-label", t("messageList.editMessage"));
    const picker = new MentionPicker(box, editor, () => this.people);
    picker.know(message.mentions ?? []);
    const save = textElement("button", t("common.save"), "btn-primary");
    save.type = "button";
    const cancel = textElement("button", t("common.cancel"), "btn-secondary");
    cancel.type = "button";
    const send = (): void => {
      if (box.value.trim() === "" && (message.files ?? []).length === 0) return;
      this.announce<MessageEdit>("edit", { id: message.id ?? "", body: picker.tokens(box.value) });
    };
    const stop = (): void => {
      this.#editing = null;
      this.#editor = null;
      this.keepingPlace(() => this.render());
    };
    save.addEventListener("click", send);
    cancel.addEventListener("click", stop);
    box.addEventListener("keydown", (event) => {
      if (event.defaultPrevented || picker.open) return; // the list of people has it
      if (event.key === "Enter" && !event.shiftKey && !event.isComposing) {
        event.preventDefault();
        send();
      } else if (event.key === "Escape") {
        stop();
      }
    });
    const buttons = document.createElement("div");
    buttons.className = "message-editor-actions";
    buttons.append(cancel, save);
    editor.prepend(box);
    editor.append(buttons);
    return editor;
  }

  private confirm(message: ChatMessageDto): HTMLElement {
    const bar = document.createElement("div");
    bar.className = "confirm-bar";
    bar.append(textElement("p", t("messageList.deleteQuestion")));
    const actions = document.createElement("div");
    actions.className = "confirm-actions";
    const cancel = textElement("button", t("common.cancel"), "btn-secondary");
    cancel.type = "button";
    cancel.addEventListener("click", () => {
      this.#confirming = null;
      this.keepingPlace(() => this.render());
    });
    const yes = textElement("button", t("common.delete"), "btn-primary");
    yes.type = "button";
    yes.addEventListener("click", () => this.announce("delete", { id: message.id ?? "" }));
    actions.append(cancel, yes);
    bar.append(actions);
    return bar;
  }
}

// A meeting's card: on - who is in it, and Join (its page, in a new tab); over - how long it was and how many came.
function meetingCard(meeting: ChatMeetingDto): HTMLElement {
  const ended = meeting.isEnded ?? false;
  const card = document.createElement("div");
  card.className = "meeting-card";
  card.classList.toggle("is-ended", ended);
  const people = meeting.people ?? [];
  const attended = meeting.attended ?? 0;
  const detail = ended
    ? t(attended === 1 ? "messageList.endedOne" : "messageList.endedMany", { minutes: meeting.minutes ?? 1, count: attended })
    : people.length === 0 ? t("messageList.nobodyIn") : t("messageList.inIt", { names: people.map((p) => p.name ?? "").join(", ") });
  const text = document.createElement("div");
  text.className = "meeting-card-text";
  text.append(textElement("strong", ended ? t("messageList.meetingEnded") : t("messageList.meeting")), textElement("span", detail, "meeting-card-detail"));
  card.append(textElement("span", "📹", "meeting-card-mark"), text);
  if (!ended) {
    const join = textElement("a", t("messageList.join"), "btn-primary");
    join.href = `meeting.html?id=${encodeURIComponent(meeting.id ?? "")}`;
    join.target = "_blank";
    join.rel = "noopener";
    card.append(join);
  }
  return card;
}

/** A conversation that is not a channel: a direct message, or one with the assistant. */
export function isOneToOne(kind: string | null | undefined): boolean {
  return kind === "Direct" || kind === "Assistant";
}

/** A conversation as every place names it: "#sales", "🔒 board", a direct message's people, or the assistant. */
export function channelLabel(kind: string | null | undefined, name: string | null | undefined): string {
  if (isOneToOne(kind)) return name ?? "";
  return kind === "Private" ? `🔒 ${name ?? ""}` : `#${name ?? ""}`;
}

/** A message's text as every list shows it: mentions as "@Name" (the reader's own stands out), addresses as links. */
export function messageBody(message: ChatMessageDto, userId: string): HTMLElement {
  if (message.isDeleted) return textElement("p", t("messageList.deleted"), "message-body is-deleted");
  const text = document.createElement("p");
  text.className = "message-body";
  text.append(...mentionedText(message.body ?? "", message.mentions ?? [], userId));
  if (message.isEdited) text.append(" ", textElement("span", t("messageList.edited"), "message-edited"));
  return text;
}

/** A text with its mentions as "@Name" (the reader's own stands out) and its addresses as links - every list's, and the tickets'. */
export function mentionedText(body: string, mentions: readonly PersonOptionDto[], userId: string): Node[] {
  const names = new Map(mentions.map((p) => [(p.id ?? "").toLowerCase(), p.name ?? t("richText.unknown")]));
  const nodes: Node[] = [];
  let last = 0;
  for (const match of body.matchAll(MENTION)) {
    const at = match.index ?? 0;
    if (at > last) nodes.push(linkedText(body.slice(last, at)));
    const id = (match[1] ?? "").toLowerCase();
    const mention = textElement("span", `@${names.get(id) ?? t("richText.unknown")}`, "mention");
    mention.classList.toggle("is-me", id === userId.toLowerCase());
    nodes.push(mention);
    last = at + match[0].length;
  }
  if (last < body.length) nodes.push(linkedText(body.slice(last)));
  return nodes;
}

function mentionsReader(message: ChatMessageDto, userId: string): boolean {
  return !message.isDeleted && message.authorId !== userId && (message.mentions ?? []).some((p) => p.id === userId);
}

// Images in a row, shown; any other file as a link that downloads it.
function attachments(files: readonly ChatFileDto[]): HTMLElement | null {
  if (files.length === 0) return null;
  const list = document.createElement("div");
  list.className = "message-files";
  for (const file of files) {
    const link = document.createElement("a");
    link.href = apiUrl(file.url ?? "");
    link.title = file.name ?? "";
    if (file.isImage) {
      link.className = "message-image";
      link.target = "_blank";
      link.rel = "noopener";
      const image = document.createElement("img");
      image.src = apiUrl(file.url ?? "");
      image.alt = file.name ?? "";
      image.loading = "lazy";
      link.append(image);
    } else {
      link.className = "message-file";
      link.download = file.name ?? "";
      link.append(textElement("span", "📄", "message-file-mark"), textElement("span", file.name ?? "", "message-file-name"),
        textElement("span", sizeText(file.size ?? 0), "message-file-size"));
    }
    list.append(link);
  }
  return list;
}

function time(at: Date, className: string): HTMLTimeElement {
  const element = textElement("time", formatted("time", at), className);
  element.dateTime = at.toISOString();
  element.title = at.toLocaleString(locale());
  return element;
}

/** Today: its time; another day: the day (a message's time, a conversation's last message in the sidebar). */
export function shortWhen(at: Date): string {
  return at.toDateString() === new Date().toDateString() ? formatted("time", at) : formatted("shortDay", at);
}

// "1 reply", "3 replies".
function replyCount(count: number): string {
  return t(count === 1 ? "messageList.replyOne" : "messageList.replyMany", { count });
}

function dayOf(message: ChatMessageDto): string {
  return new Date(message.createdAt ?? "").toDateString();
}

function minutesBetween(a: ChatMessageDto, b: ChatMessageDto): number {
  return (new Date(b.createdAt ?? "").getTime() - new Date(a.createdAt ?? "").getTime()) / 60_000;
}

customElements.define("bpm-message-list", MessageList);
