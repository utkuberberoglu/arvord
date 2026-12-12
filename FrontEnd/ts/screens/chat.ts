import {
  archiveChannel,
  browseChannels,
  createChannel,
  deleteMessage,
  editMessage,
  getChat,
  getChatPicker,
  getMentions,
  getMessage,
  getMessages,
  getPinned,
  getThread,
  joinChannel,
  leaveChannel,
  markRead,
  muteChannel,
  openAssistant,
  openDirect,
  pinMessage,
  postMessage,
  react,
  saveChannel,
  searchMessages,
  sendTyping,
  startMeeting,
} from "../api/chat.js";
import { onNews, onReopened } from "../api/realtime.js";
import type {
  ChatBrowseChannelDto,
  ChatChannelDto,
  ChatChannelItemDto,
  ChatDto,
  ChatHitDto,
  ChatMessageDto,
  ChatPickerDto,
  ChatThreadDto,
  PersonOptionDto,
} from "../api/types.js";
import { askForNotifications, canAskForNotifications, showingConversation } from "../alerts.js";
import type { AssigneePicker } from "../components/assignee-picker.js";
import type { Composer, ComposerSend, MentionPerson } from "../components/composer.js";
import { channelLabel, isOneToOne, messageBody, offerReactions, shortWhen } from "../components/message-list.js";
import type { MessageEdit, MessageList, MessagePin, MessageReaction } from "../components/message-list.js";
import { avatar, element, errorText, formatDate, hideError, showError, showMenu, textElement, withStatus } from "../dom.js";
import type { MenuEntry } from "../dom.js";
import { t, type TextKey } from "../i18n.js";

// The chat (user decision 2026-10-15): on the left the caller's channels and direct messages with how many they have
// not read (and how many of those mention them; a muted one is greyed out) and who is online, in the middle the one
// open - its messages and the box to write in - and on the right, when asked, a message's thread, the pinned messages,
// the messages that mention the caller or a search. Everything shown comes from the backend (api/Chat): the screen
// draws it and sends what is asked. The live connection says only that something changed (a message, a reply, a
// channel renamed, someone typing, someone online); the screen then fetches it. What one reads is marked as read when
// the bottom of the channel is in view. Opened from a notification (?channel=&around=&thread=&reply=), it opens there.

type SidePanel = "thread" | "pinned" | "mentions" | "search";

let shown: ChatDto = {};
let picker: ChatPickerDto | null = null;
let people: MentionPerson[] = [];
let editingChannel: string | null = null; // the channel the channel window changes (null: a new one)
let side: SidePanel | null = null;
let thread: ChatThreadDto | null = null; // the thread open on the right
let presence = new Map<string, string>(); // of the people the sidebar shows, the ones online and how (the backend's; news "presence")
let typingTimer = 0;
let sidebarTimer = 0;
const TYPING_SHOWN_MS = 6000;
const SIDEBAR_AFTER_MS = 300;
const SIDE_TITLES: Record<SidePanel, TextKey> = {
  thread: "chatPage.thread",
  pinned: "chatPage.pinnedMessages",
  mentions: "chatPage.mentions",
  search: "chatPage.searchMessages",
};

const list = (): MessageList => element<MessageList>("chat-messages");
const composer = (): Composer => element<Composer>("chat-composer");
const threadList = (): MessageList => element<MessageList>("chat-thread-messages");
const threadComposer = (): Composer => element<Composer>("chat-thread-composer");
const current = (): ChatChannelDto | null => shown.channel ?? null;
const userId = (): string => shown.userId ?? "";

export async function renderChat(): Promise<void> {
  // The boxes to write in were made before the screens' language was loaded: their words now.
  composer().relabel();
  threadComposer().relabel();
  wireSidebar();
  wireChannel();
  wireThread();
  wireSide();
  wireDialogs();
  wireNews();
  // A notification opens the channel at its message, and a reply in its thread.
  const query = new URLSearchParams(location.search);
  const around = Number(query.get("around")) || undefined;
  await load(() => getChat(query.get("channel"), around), around);
  const threadOf = query.get("thread");
  if (threadOf) await openThread(threadOf, Number(query.get("reply")) || undefined);
}

// target: the message number the channel was opened at (a hit) - it is brought into view.
async function load(send: () => Promise<ChatDto>, target?: number): Promise<void> {
  hideError();
  try {
    const before = current()?.id;
    shown = await send();
    offerReactions(shown.reactions ?? []);
    presence = new Map(Object.entries(shown.presence ?? {}));
    const id = shown.channel?.id;
    history.replaceState(null, "", id ? `chat.html?channel=${id}` : "chat.html");
    // A thread or the pinned messages belong to the channel they were opened in; mentions and search stay.
    if ((side === "thread" && thread?.channelId !== id) || (side === "pinned" && before !== id)) closeSide();
    drawSidebar();
    drawChannel(target);
  } catch (error) {
    showError(error);
  }
}

const openChannel = (channelId: string): Promise<void> => load(() => getChat(channelId));

// The people to mention, asked for the first time a box to write in is used.
async function ensurePeople(): Promise<void> {
  if (people.length > 0) return;
  try {
    people = ((await loadPicker()).people ?? []).flatMap((p) => (p.userId ? [{ id: p.userId, name: p.name ?? "", detail: p.detail }] : []));
    composer().people = people;
    threadComposer().people = people;
    list().people = people;
    threadList().people = people;
  } catch {
    // nobody to offer after "@" yet; asked again the next time
  }
}

// ---- The sidebar ------------------------------------------------------------------------------
// (Sally, 2026-10-31) One box finds anything - a channel, a conversation, anyone in the organization, the words of a
// message - with Mentions beside it; then the assistant (its conversation once it exists, on or off - read only and
// without its dot while off; before that, while it is on); then Channels, Direct messages (the
// latest first, each with its last message and when; "+": a conversation with several people) and People (everyone else
// in the organization, by name - user decision 2026-10-15, kept). The sections fold; what is folded is remembered in this
// browser. No hints in an empty section.

const FOLDED_KEY = "bpm.chat.folded";
// The people a search lists at most (the box narrows them as one types).
const FOUND_PEOPLE = 20;

function wireSidebar(): void {
  // A section's "+" sits in its heading: it must not fold the section.
  element("chat-direct-add").addEventListener("click", (event) => {
    event.preventDefault();
    void openDirectDialog();
  });
  element("chat-channel-add").addEventListener("click", (event) => {
    event.preventDefault();
    const rect = (event.currentTarget as HTMLElement).getBoundingClientRect();
    showMenu(element("chat-menu"), rect.left, rect.bottom + 4, [
      { label: t("chatPage.createChannel"), run: () => void openChannelDialog(null) },
      { label: t("chatPage.browseChannels"), run: () => void openBrowseDialog() },
    ]);
  });
  const filter = element<HTMLInputElement>("chat-filter");
  filter.addEventListener("input", drawResults);
  filter.addEventListener("keydown", (event) => {
    if (event.key === "Enter") {
      event.preventDefault();
      element("chat-results-list").querySelector<HTMLButtonElement>("button")?.click();
    } else if (event.key === "Escape") {
      filter.value = "";
      drawResults();
    }
  });
  element("chat-mentions-open").addEventListener("click", () => void showMentions());
  for (const section of document.querySelectorAll<HTMLDetailsElement>(".chat-section")) {
    section.open = !folded().has(section.dataset["section"] ?? "");
    section.addEventListener("toggle", () => keepFolded(section));
  }
  // Browser notifications: asked once, with a click (the browser keeps the answer).
  const notifyBar = element("chat-notify");
  notifyBar.hidden = !canAskForNotifications();
  element("chat-notify-on").addEventListener("click", async () => {
    await askForNotifications();
    notifyBar.hidden = !canAskForNotifications();
  });
}

function folded(): Set<string> {
  try {
    return new Set(JSON.parse(localStorage.getItem(FOLDED_KEY) ?? "[]") as string[]);
  } catch {
    return new Set();
  }
}

function keepFolded(section: HTMLDetailsElement): void {
  const names = folded();
  const name = section.dataset["section"] ?? "";
  if (section.open) names.delete(name);
  else names.add(name);
  try {
    localStorage.setItem(FOLDED_KEY, JSON.stringify([...names]));
  } catch {
    // storage unavailable: the sections open as they are next time
  }
}

function drawSidebar(): void {
  const channels = shown.channels ?? [];
  const directs = shown.directs ?? [];
  const everyone = shown.people ?? [];
  element("chat-assistant").replaceChildren(...(shown.assistant ? [assistantItem(shown.assistant)] : []));
  element("chat-channels").replaceChildren(...channels.map(channelItem));
  element("chat-directs").replaceChildren(...directs.map((item) => directItem(item)));
  element("chat-people").replaceChildren(...everyone.map(personItem));
  element("chat-people-section").hidden = everyone.length === 0;
  const mentions = shown.unreadMentions ?? 0;
  const count = element("chat-mentions-count");
  count.textContent = String(mentions);
  count.hidden = mentions === 0;
  element("chat-mentions-open").title = mentionsTitle(mentions);
  drawResults();
}

// While the box has words: the conversations whose name has them, then the people (the sidebar's People: everyone the
// caller has no conversation of their own with), and last the search for those words in the messages (so Enter, which
// takes the first row, searches when no name fits); the sections come back when it is emptied.
function drawResults(): void {
  const words = element<HTMLInputElement>("chat-filter").value.trim().toLocaleLowerCase().split(/\s+/).filter(Boolean);
  const searching = words.length > 0;
  element("chat-sections").hidden = searching;
  element("chat-results").hidden = !searching;
  if (!searching) return;
  const fits = (text: string): boolean => words.every((word) => text.toLocaleLowerCase().includes(word));
  const assistant = shown.assistant && fits(shown.assistant.name ?? "") ? [assistantItem(shown.assistant)] : [];
  const conversations = [...(shown.channels ?? []), ...(shown.directs ?? [])].filter((c) => fits(c.name ?? ""));
  const found = (shown.people ?? [])
    .filter((p) => fits(`${p.name ?? ""} ${p.detail ?? ""}`))
    .slice(0, FOUND_PEOPLE)
    .map(personItem);
  element("chat-results-list").replaceChildren(
    ...assistant,
    ...conversations.map((c) => (c.kind === "Direct" ? directItem(c) : channelItem(c))),
    ...found,
    searchItem(element<HTMLInputElement>("chat-filter").value.trim()),
  );
}

function searchItem(words: string): HTMLElement {
  const button = document.createElement("button");
  button.type = "button";
  button.className = "chat-item";
  button.append(textElement("span", "⌕", "chat-item-mark"), textElement("span", t("chatPage.searchFor", { words }), "chat-item-name"));
  button.addEventListener("click", () => void jump(() => openSearch(words)));
  return row(button);
}

// A person's initials, with their status as a dot (green available, red busy, amber away; none: offline).
function face(name: string | null | undefined, personId: string | null | undefined): HTMLElement {
  return withStatus(avatar(name, personId), personId ? presence.get(personId) : undefined);
}

// Busy and Away are said in words too, beside the name (not only by colour).
function statusWord(personId: string | null | undefined): HTMLElement[] {
  const status = personId ? presence.get(personId) : undefined;
  return status === "Busy" || status === "Away"
    ? [textElement("span", status === "Busy" ? t("userMenu.busy") : t("userMenu.away"), `chat-item-status is-${status.toLowerCase()}`)] : [];
}

// A person without a conversation yet: choosing them opens it (the backend opens the one there is, or a new one).
function personItem(person: PersonOptionDto): HTMLElement {
  const button = document.createElement("button");
  button.type = "button";
  button.className = "chat-item";
  button.append(face(person.name, person.id), textElement("span", person.name ?? "", "chat-item-name"), ...statusWord(person.id));
  if (person.detail) button.title = person.detail;
  button.addEventListener("click", () => void jump(() => load(() => openDirect({ userIds: [person.id ?? ""] }))));
  return row(button);
}

// A channel: its mark, its name, how many are unread (or how many mention the caller); muted: greyed, no count.
function channelItem(item: ChatChannelItemDto): HTMLElement {
  const button = conversationButton(item);
  button.append(textElement("span", markOf(item.kind), "chat-item-mark"), textElement("span", item.name ?? "", "chat-item-name"));
  appendCounts(button, item);
  return row(button);
}

// A direct message on two lines: who (online or not) and when its last message came; under it, the start of that message.
function directItem(item: ChatChannelItemDto, open?: () => Promise<void>): HTMLElement {
  const button = conversationButton(item, open);
  button.classList.add("is-direct");
  const lines = document.createElement("span");
  lines.className = "chat-item-lines";
  const top = document.createElement("span");
  top.className = "chat-item-top";
  top.append(textElement("span", item.name ?? "", "chat-item-name"), ...statusWord(item.personId));
  if (item.lastAt) top.append(textElement("time", shortWhen(new Date(item.lastAt)), "chat-item-when"));
  lines.append(top);
  if (item.lastText) lines.append(textElement("span", item.lastIsMine ? t("chatPage.youSaid", { text: item.lastText }) : item.lastText, "chat-item-last"));
  button.append(face(item.name, item.personId), lines);
  appendCounts(button, item);
  return row(button);
}

// The assistant looks like a direct message (its dot: on or off); choosing it opens its conversation, the first time a new
// one (only while it is on).
function assistantItem(item: ChatChannelItemDto): HTMLElement {
  return directItem(item, () => load(() => openAssistant()));
}

function conversationButton(item: ChatChannelItemDto, open = (): Promise<void> => openChannel(item.id ?? "")): HTMLButtonElement {
  const muted = item.isMuted ?? false;
  const button = document.createElement("button");
  button.type = "button";
  button.className = "chat-item";
  button.classList.toggle("is-active", item.id === current()?.id);
  button.classList.toggle("is-unread", (item.unread ?? 0) > 0 && !muted);
  button.classList.toggle("is-muted", muted);
  button.addEventListener("click", () => void jump(open));
  return button;
}

// Muted: a bell crossed out, and only what mentions the caller is counted.
function appendCounts(button: HTMLButtonElement, item: ChatChannelItemDto): void {
  const unread = item.unread ?? 0;
  const mentions = item.mentions ?? 0;
  const muted = item.isMuted ?? false;
  if (muted) {
    const mark = textElement("span", "🔕", "chat-item-muted");
    mark.title = t("chatPage.muted");
    button.append(mark);
  }
  if (mentions > 0) {
    const badge = textElement("span", `@${mentions}`, "chat-unread is-mention");
    badge.title = mentionsTitle(mentions);
    button.append(badge);
  } else if (unread > 0 && !muted) {
    button.append(textElement("span", String(unread), "chat-unread"));
  }
}

// "1 unread message mentions you", "3 unread messages mention you".
function mentionsTitle(count: number): string {
  return t(count === 1 ? "chatPage.mentionsOne" : "chatPage.mentionsMany", { count });
}

function row(button: HTMLButtonElement): HTMLLIElement {
  const item = document.createElement("li");
  item.append(button);
  return item;
}

// Going somewhere from the box empties it (the sections come back).
async function jump(go: () => Promise<void>): Promise<void> {
  const filter = element<HTMLInputElement>("chat-filter");
  if (filter.value !== "") {
    filter.value = "";
    drawResults();
  }
  await go();
}

function markOf(kind: string | null | undefined): string {
  return kind === "Private" ? "🔒" : "#";
}

// The sidebar again, soon (several news in a row ask once); the open channel stays as it is on the screen (it is sent
// only so that the sidebar lists it while it is open) - only whether the caller muted it is taken.
function refreshSidebarSoon(): void {
  window.clearTimeout(sidebarTimer);
  sidebarTimer = window.setTimeout(async () => {
    try {
      takeSidebar(await getChat(current()?.id ?? null));
    } catch {
      // the next news asks again
    }
  }, SIDEBAR_AFTER_MS);
}

// The sidebar of an answer (and the open channel's muting), drawn; the open channel's messages stay as they are.
function takeSidebar(fresh: ChatDto): void {
  shown.channels = fresh.channels ?? [];
  shown.directs = fresh.directs ?? [];
  if (fresh.assistant) shown.assistant = fresh.assistant;
  else delete shown.assistant;
  shown.people = fresh.people ?? [];
  shown.unreadMentions = fresh.unreadMentions ?? 0;
  presence = new Map(Object.entries(fresh.presence ?? {}));
  const open = current();
  const answered = fresh.channel ?? null;
  if (open !== null && answered !== null && answered.id === open.id) open.isMuted = answered.isMuted ?? false;
  drawSidebar();
  if (open !== null) drawHead();
}

function replaceItem(item: ChatChannelItemDto): void {
  shown.channels = (shown.channels ?? []).map((i) => (i.id === item.id ? item : i));
  shown.directs = (shown.directs ?? []).map((i) => (i.id === item.id ? item : i));
  // Its picture and last message stay: only what was read changed.
  if (shown.assistant?.id === item.id) shown.assistant = { ...shown.assistant, unread: item.unread, mentions: item.mentions };
  drawSidebar();
}

// ---- The open channel -------------------------------------------------------------------------

// What every list of messages announces: a change to one of them, or its thread to open.
function wireList(messages: MessageList): void {
  messages.addEventListener("edit", (event) => {
    const { id, body } = (event as CustomEvent<MessageEdit>).detail;
    void change(() => editMessage(id, body));
  });
  messages.addEventListener("delete", (event) => {
    const { id } = (event as CustomEvent<{ id: string }>).detail;
    void change(() => deleteMessage(id));
  });
  messages.addEventListener("react", (event) => {
    const { id, emoji } = (event as CustomEvent<MessageReaction>).detail;
    void change(() => react(id, emoji));
  });
  messages.addEventListener("pin", (event) => {
    const { id, pinned } = (event as CustomEvent<MessagePin>).detail;
    void change(() => pinMessage(id, pinned)).then(() => {
      if (side === "pinned") void showPinned();
    });
  });
  messages.addEventListener("thread", (event) => void openThread((event as CustomEvent<{ id: string }>).detail.id));
  messages.addEventListener("focusin", () => void ensurePeople());
}

function wireChannel(): void {
  const messages = list();
  wireList(messages);
  messages.addEventListener("older", () => void older());
  messages.addEventListener("newer", () => void newer());
  messages.addEventListener("scroll", () => {
    if (messages.atBottom) void readToBottom();
  });
  const box = composer();
  box.addEventListener("send", (event) => void send((event as CustomEvent<ComposerSend>).detail));
  box.addEventListener("typing", () => {
    const id = current()?.id;
    if (id) void sendTyping(id).catch(() => undefined);
  });
  box.addEventListener("focusin", () => void ensurePeople());
  element("chat-join-button").addEventListener("click", () => {
    const id = current()?.id;
    if (id) void load(() => joinChannel(id));
  });
  element("chat-pinned-button").addEventListener("click", () => {
    if (side === "pinned") closeSide();
    else void showPinned();
  });
  element("chat-meeting-button").addEventListener("click", () => void meet());
  element("chat-menu-button").addEventListener("click", (event) => {
    const rect = (event.currentTarget as HTMLElement).getBoundingClientRect();
    showMenu(element("chat-menu"), rect.left, rect.bottom + 4, menuEntries());
  });
  element("chat-confirm-no").addEventListener("click", () => {
    element("chat-confirm").hidden = true;
  });
  element("chat-confirm-yes").addEventListener("click", () => {
    const id = current()?.id;
    element("chat-confirm").hidden = true;
    if (id) void load(() => archiveChannel(id));
  });
  document.addEventListener("visibilitychange", () => void readToBottom());
}

function drawChannel(target?: number): void {
  const channel = current();
  element("chat-empty").hidden = channel !== null;
  element("chat-view").hidden = channel === null;
  element("chat-empty-text").textContent = shown.problem ?? t("chatPage.choose");
  element("chat-confirm").hidden = true;
  element("chat-typing").textContent = "";
  showingConversation(channel?.id ?? null);
  if (channel === null) {
    document.title = t("chatPage.docTitle");
    return;
  }
  drawHead();
  const label = channelLabel(channel.kind, channel.name);
  list().show(channel.messages ?? [], {
    userId: userId(),
    canWrite: channel.canWrite ?? false,
    hasOlder: channel.hasOlder ?? false,
    hasNewer: channel.hasNewer ?? false,
    readUpTo: channel.lastReadNumber ?? 0,
  });
  if (target) list().highlight(target);
  const box = composer();
  box.disabled = !channel.canWrite;
  box.placeholder = channel.canWrite
    ? t("chatPage.messageTo", { name: label })
    : channel.isArchived ? t("chatPage.channelArchived") : t("chatPage.cannotWrite");
  // Nobody writes here now (the assistant is off): the backend's sentence in the box's place; what was typed stays in it.
  const unavailable = channel.unavailable ?? "";
  element("chat-unavailable").textContent = unavailable;
  element("chat-unavailable").hidden = unavailable === "";
  box.hidden = unavailable !== "";
  void readToBottom();
}

// The open channel's heading: its name, topic, people, whether it is muted, and what may be done in it.
function drawHead(): void {
  const channel = current();
  if (channel === null) return;
  document.title = `Arvord · ${channelLabel(channel.kind, channel.name)}`;
  element("chat-mark").textContent = isOneToOne(channel.kind) ? "" : markOf(channel.kind);
  element("chat-title").textContent = channel.name ?? "";
  element("chat-topic").textContent = channel.topic ?? "";
  const meta = isOneToOne(channel.kind) ? [] : [members(channel.memberCount ?? 0)];
  if (channel.isMuted) meta.push(t("chatPage.muted"));
  element("chat-meta").textContent = meta.join(" · ");
  element("chat-pinned-button").classList.toggle("is-active", side === "pinned");
  element("chat-meeting-button").hidden = !channel.canMeet;
  element("chat-menu-button").hidden = menuEntries().length === 0;
  element("chat-join").hidden = !(channel.kind === "Public" && !channel.isJoined && !channel.isArchived);
  element("chat-archived").hidden = !channel.isArchived;
}

// A meeting in the open conversation: its page opens in a new tab - opened at once, before the answer, so the browser
// does not block it - and its card comes into the conversation.
async function meet(): Promise<void> {
  const channel = current();
  if (channel === null) return;
  const tab = window.open("", "_blank");
  hideError();
  try {
    const started = await startMeeting(channel.id ?? "");
    const page = `meeting.html?id=${encodeURIComponent(started.meetingId ?? "")}`;
    if (tab) tab.location.href = page;
    else location.href = page;
    if (started.message && !list().hasNewer) {
      list().add([started.message]);
      list().scrollToBottom();
    }
  } catch (error) {
    tab?.close();
    showError(error);
  }
}

function menuEntries(): MenuEntry[] {
  const channel = current();
  if (channel === null) return [];
  const entries: MenuEntry[] = [];
  // Muting is for a conversation in the sidebar (an archived one has left it).
  if (channel.isJoined && !channel.isArchived) {
    const muted = channel.isMuted ?? false;
    entries.push({ label: muted ? t("chatPage.unmute") : t("chatPage.mute"), run: () => void mute(!muted) });
  }
  if (isOneToOne(channel.kind)) return entries;
  if (channel.canManage && !channel.isArchived) {
    entries.push({ label: t("chatPage.editChannelAsk"), run: () => void openChannelDialog(channel.id ?? null) });
    entries.push({
      label: t("chatPage.archiveChannelAsk"),
      run: () => {
        element("chat-confirm-text").textContent = t("chatPage.archiveQuestion", { name: channel.name ?? "" });
        element("chat-confirm").hidden = false;
      },
    });
  }
  if (channel.kind === "Public" && channel.isJoined) {
    entries.push({ label: t("chatPage.leaveChannel"), run: () => void load(() => leaveChannel(channel.id ?? "")) });
  }
  return entries;
}

// Muted: not bold, no notifications, not in the menu's count (what mentions the caller still is).
async function mute(muted: boolean): Promise<void> {
  const channel = current();
  if (channel === null) return;
  hideError();
  try {
    takeSidebar(await muteChannel(channel.id ?? "", muted));
  } catch (error) {
    showError(error);
  }
}

async function send(message: ComposerSend): Promise<void> {
  const channel = current();
  if (channel === null) return;
  const box = composer();
  box.disabled = true;
  hideError();
  try {
    const posted = await postMessage(channel.id ?? "", { body: message.body, fileIds: message.fileIds });
    box.clear();
    // Writing in a public channel joined it; a channel opened at an older message goes to its latest.
    if (!channel.isJoined || list().hasNewer) {
      await openChannel(channel.id ?? "");
      return;
    }
    list().add([posted]);
    list().scrollToBottom();
    await readToBottom();
  } catch (error) {
    showError(error);
  } finally {
    box.disabled = !(current()?.canWrite ?? false);
    box.focus();
  }
}

// A change to a message (edited, removed, reacted to, pinned): wherever it is shown, as the backend answered.
async function change(request: () => Promise<ChatMessageDto>): Promise<void> {
  hideError();
  try {
    showChanged(await request());
  } catch (error) {
    showError(error);
  }
}

function showChanged(message: ChatMessageDto): void {
  list().replace(message);
  threadList().replace(message);
  if (thread !== null && thread.root?.id === message.id) thread.root = message;
}

// A message as it is now (news said it changed, or a reply was written under it).
async function refreshMessage(messageId: string): Promise<void> {
  try {
    showChanged(await getMessage(messageId));
  } catch {
    // the next news asks again
  }
}

async function older(): Promise<void> {
  const channel = current();
  if (channel === null) return;
  try {
    const page = await getMessages(channel.id ?? "", { before: list().firstNumber });
    list().addOlder(page.messages ?? [], page.hasOlder ?? false);
  } catch (error) {
    list().olderFailed();
    showError(error);
  }
}

// The channel was opened at a message and is scrolled down: the ones after it.
async function newer(): Promise<void> {
  const channel = current();
  if (channel === null) return;
  try {
    const page = await getMessages(channel.id ?? "", { after: list().lastNumber });
    list().addNewer(page.messages ?? [], page.hasNewer ?? false);
  } catch (error) {
    list().newerFailed();
    showError(error);
  }
}

// The bottom of the channel is in view: it is read up to its last message.
async function readToBottom(): Promise<void> {
  const channel = current();
  if (channel === null || document.visibilityState !== "visible" || !list().atBottom) return;
  const last = list().lastNumber;
  if (last <= (channel.lastReadNumber ?? 0)) return;
  channel.lastReadNumber = last;
  try {
    replaceItem(await markRead(channel.id ?? "", last));
  } catch {
    channel.lastReadNumber = 0; // asked again the next time the bottom is seen
  }
}

// What was written in the open channel's main flow since its last message shown (when it shows its latest ones).
async function catchUp(): Promise<void> {
  const channel = current();
  if (channel === null || list().hasNewer) return;
  const wasAtBottom = list().atBottom;
  try {
    const page = await getMessages(channel.id ?? "", { after: list().lastNumber });
    const messages = page.messages ?? [];
    if (messages.length === 0) return;
    element("chat-typing").textContent = "";
    list().clearDraft();
    list().addNewer(messages, page.hasNewer ?? false);
    if (wasAtBottom) {
      list().scrollToBottom();
      await readToBottom();
    } else {
      refreshSidebarSoon();
    }
  } catch {
    // the next news or reopening asks again
  }
}

function showTyping(name: string): void {
  element("chat-typing").textContent = t("chatPage.typing", { name });
  window.clearTimeout(typingTimer);
  typingTimer = window.setTimeout(() => {
    element("chat-typing").textContent = "";
  }, TYPING_SHOWN_MS);
}

// ---- A thread (the right panel) ---------------------------------------------------------------

function wireThread(): void {
  const replies = threadList();
  wireList(replies);
  replies.addEventListener("older", () => void olderReplies());
  const box = threadComposer();
  box.addEventListener("send", (event) => void sendReply((event as CustomEvent<ComposerSend>).detail));
  box.addEventListener("focusin", () => void ensurePeople());
}

// highlight: the reply to bring into view (a hit opened it).
async function openThread(messageId: string, highlight?: number): Promise<void> {
  hideError();
  try {
    const opened = await getThread(messageId);
    thread = opened;
    showSide("thread");
    element("chat-side-meta").textContent = channelLabel(opened.channelKind, opened.channelName);
    const replies = threadList();
    replies.show(opened.replies ?? [], {
      userId: userId(),
      canWrite: opened.canWrite ?? false,
      hasOlder: opened.hasOlder ?? false,
      hasNewer: opened.hasNewer ?? false,
      head: opened.root ?? null,
    });
    if (highlight) replies.highlight(highlight);
    const box = threadComposer();
    box.disabled = !opened.canWrite;
    box.placeholder = opened.canWrite ? t("chatPage.replyHint") : opened.root?.isDeleted ? t("messageList.deleted") : t("chatPage.cannotWrite");
    if (opened.canWrite && !highlight) box.focus();
  } catch (error) {
    showError(error);
  }
}

async function sendReply(message: ComposerSend): Promise<void> {
  const open = thread;
  if (open === null) return;
  const box = threadComposer();
  box.disabled = true;
  hideError();
  try {
    const reply = await postMessage(open.channelId ?? "", { body: message.body, parentId: open.root?.id, fileIds: message.fileIds });
    box.clear();
    threadList().add([reply]);
    threadList().scrollToBottom();
    await refreshMessage(open.root?.id ?? ""); // its count of replies
    if (open.channelId === current()?.id && !current()?.isJoined) await openChannel(open.channelId ?? ""); // writing joined it
  } catch (error) {
    showError(error);
  } finally {
    box.disabled = !(thread?.canWrite ?? false);
    box.focus();
  }
}

async function olderReplies(): Promise<void> {
  const open = thread;
  if (open === null) return;
  try {
    const page = await getThread(open.root?.id ?? "", { before: threadList().firstNumber });
    threadList().addOlder(page.replies ?? [], page.hasOlder ?? false);
  } catch (error) {
    threadList().olderFailed();
    showError(error);
  }
}

// The replies written in the open thread since its last one shown.
async function catchUpThread(): Promise<void> {
  const open = thread;
  if (open === null) return;
  const replies = threadList();
  const wasAtBottom = replies.atBottom;
  try {
    const page = await getThread(open.root?.id ?? "", { after: replies.lastNumber || (open.root?.number ?? 0) });
    replies.addNewer(page.replies ?? [], page.hasNewer ?? false);
    if (wasAtBottom) replies.scrollToBottom();
  } catch {
    // the next news or reopening asks again
  }
}

// ---- The right panel: pinned messages, mentions, search ---------------------------------------

function wireSide(): void {
  element("chat-side-close").addEventListener("click", closeSide);
}

function showSide(panel: SidePanel): void {
  side = panel;
  if (panel !== "thread") thread = null;
  element("chat-side").hidden = false;
  element("chat-layout").classList.add("has-side");
  element("chat-side-title").textContent = t(SIDE_TITLES[panel]);
  element("chat-side-meta").textContent = "";
  element("chat-thread").hidden = panel !== "thread";
  element("chat-hits").hidden = panel === "thread";
  element("chat-mentions-open").classList.toggle("is-active", panel === "mentions");
  element("chat-pinned-button").classList.toggle("is-active", panel === "pinned");
  note(null);
}

function closeSide(): void {
  side = null;
  thread = null;
  element("chat-side").hidden = true;
  element("chat-layout").classList.remove("has-side");
  element("chat-mentions-open").classList.remove("is-active");
  element("chat-pinned-button").classList.remove("is-active");
}

// The panel's line of text (why nothing is listed, what to do); null: none.
function note(text: string | null): void {
  const line = element("chat-side-note");
  line.hidden = text === null;
  line.textContent = text ?? "";
}

async function showPinned(): Promise<void> {
  const channel = current();
  if (channel === null) return;
  showSide("pinned");
  element("chat-side-meta").textContent = channelLabel(channel.kind, channel.name);
  element("chat-hits").replaceChildren();
  try {
    const found = await getPinned(channel.id ?? "");
    drawHits(found.hits ?? [], t("chatPage.nothingPinned"));
  } catch (error) {
    note(errorText(error));
  }
}

async function showMentions(): Promise<void> {
  if (side !== "mentions") {
    showSide("mentions");
    element("chat-hits").replaceChildren();
  }
  try {
    const found = await getMentions();
    drawHits(found.hits ?? [], t("chatPage.noMentions"));
  } catch (error) {
    note(errorText(error));
  }
}

// The messages with all of these words (the sidebar's one box asked), in the panel on the right.
async function openSearch(words: string): Promise<void> {
  showSide("search");
  element("chat-side-meta").textContent = `“${words}”`;
  element("chat-hits").replaceChildren();
  note(t("chatPage.searching"));
  try {
    const found = await searchMessages(words);
    if (found.unavailable) {
      note(found.unavailable);
      return;
    }
    drawHits(found.hits ?? [], t("chatPage.noHits"));
  } catch (error) {
    note(errorText(error));
  }
}

function drawHits(hits: readonly ChatHitDto[], none: string): void {
  element("chat-hits").replaceChildren(...hits.map(hitItem));
  note(hits.length === 0 ? none : null);
}

// A message found: where it is, who wrote it when, its text; anywhere on it opens it in its channel.
function hitItem(hit: ChatHitDto): HTMLElement {
  const message = hit.message ?? {};
  const row = document.createElement("li");
  row.className = "chat-hit";
  const open = textElement("button", `${channelLabel(hit.channelKind, hit.channelName)}${message.parentId ? t("chatPage.inThread") : ""}`, "btn-link chat-hit-where");
  open.type = "button";
  open.addEventListener("click", () => void openHit(hit));
  const head = document.createElement("div");
  head.className = "chat-hit-head";
  head.append(avatar(message.authorName, message.authorId), textElement("strong", message.authorName ?? ""), textElement("span", formatDate(message.createdAt), "message-time"));
  row.append(open, head, messageBody(message, userId()));
  const files = message.files ?? [];
  if (files.length > 0) row.append(textElement("p", `📎 ${files.map((f) => f.name ?? "").join(", ")}`, "chat-hit-files"));
  row.addEventListener("click", (event) => {
    if (event.target instanceof Element && event.target.closest("a, button") !== null) return;
    void openHit(hit);
  });
  return row;
}

// Opens a hit's channel at it (the main flow at its thread's message for a reply), and the reply in its thread.
async function openHit(hit: ChatHitDto): Promise<void> {
  const message = hit.message ?? {};
  const channelId = hit.channelId ?? "";
  const shownAt = message.parentId ?? message.id ?? "";
  if (current()?.id === channelId && list().has(shownAt)) list().highlight(hit.openAt ?? 0);
  else await load(() => getChat(channelId, hit.openAt), hit.openAt);
  if (message.parentId) await openThread(message.parentId, message.number);
}

// ---- News from the live connection -----------------------------------------------------------------

function wireNews(): void {
  const isOpen = (data: Record<string, unknown>): boolean => data["channelId"] === current()?.id;
  const idOf = (data: Record<string, unknown>, key: string): string | null => {
    const value = data[key];
    return typeof value === "string" ? value : null;
  };
  onNews("message.added", (data) => {
    const parentId = idOf(data, "parentId");
    if (parentId !== null) {
      // A reply: the open thread gets it, the message it is under shows its new count.
      if (thread?.root?.id === parentId) void catchUpThread();
      if (list().has(parentId) || thread?.root?.id === parentId) void refreshMessage(parentId);
      return;
    }
    if (isOpen(data)) void catchUp();
    else refreshSidebarSoon();
  });
  onNews("message.changed", (data) => {
    const id = idOf(data, "id");
    if (id !== null && (list().has(id) || threadList().has(id))) void refreshMessage(id);
    if (side === "pinned" && isOpen(data)) void showPinned();
  });
  onNews("mentioned", () => {
    if (side === "mentions") void showMentions();
  });
  // Someone came into a meeting or went, or it ended: its card follows.
  onNews("meeting.changed", (data) => {
    const id = idOf(data, "id");
    if (id !== null && (list().has(id) || threadList().has(id))) void refreshMessage(id);
  });
  onNews("channel.changed", (data) => {
    const id = current()?.id;
    if (id && isOpen(data)) void openChannel(id);
    else refreshSidebarSoon();
  });
  onNews("channel.read", () => refreshSidebarSoon());
  onNews("typing", (data) => {
    if (isOpen(data) && data["userId"] !== shown.userId) showTyping(String(data["name"] ?? t("chatPage.someone")));
  });
  // The assistant's answer as far as it came, in the open conversation's main flow (in a thread it comes finished).
  onNews("assistant.text", (data) => {
    const assistant = shown.assistant;
    if (!isOpen(data) || idOf(data, "parentId") !== null || !assistant) return;
    element("chat-typing").textContent = "";
    list().showDraft(assistant.name ?? "", assistant.personId ?? "", String(data["text"] ?? ""));
  });
  // The assistant went on or off: its row (and dot) follows, and its conversation, when open, takes the box or the note.
  onNews("assistant.switched", () => {
    const open = current();
    if (open?.kind === "Assistant" && open.id) void openChannel(open.id);
    else refreshSidebarSoon();
  });
  // Whose status changed (came online, went, busy, away): the dots follow.
  onNews("presence", (data) => {
    const statuses = data["statuses"];
    if (typeof statuses !== "object" || statuses === null) return;
    for (const [id, status] of Object.entries(statuses as Record<string, unknown>)) {
      if (status === "Offline" || typeof status !== "string") presence.delete(id);
      else presence.set(id, status);
    }
    drawSidebar();
  });
  onReopened(() => {
    void catchUp();
    void catchUpThread();
    refreshSidebarSoon();
  });
}

// ---- Windows ------------------------------------------------------------------------------------

function wireDialogs(): void {
  for (const dialog of document.querySelectorAll<HTMLDialogElement>("dialog")) {
    dialog.querySelectorAll("[data-close]").forEach((button) => button.addEventListener("click", () => dialog.close()));
  }
  const channelForm = element("channel-dialog").querySelector("form")!;
  channelForm.addEventListener("change", () => {
    element("channel-people-field").hidden = kindChosen() !== "Private" && editingChannelKind() !== "Private";
  });
  channelForm.addEventListener("submit", (event) => {
    event.preventDefault();
    void submitChannel(channelForm);
  });
  const directForm = element("direct-dialog").querySelector("form")!;
  directForm.addEventListener("submit", (event) => {
    event.preventDefault();
    void submitDirect();
  });
}

async function loadPicker(): Promise<ChatPickerDto> {
  picker ??= await getChatPicker();
  return picker;
}

function kindChosen(): string {
  return element("channel-dialog").querySelector<HTMLInputElement>("input[name=kind]:checked")?.value ?? "Public";
}

function editingChannelKind(): string | null {
  return editingChannel !== null ? current()?.kind ?? null : null;
}

async function openChannelDialog(channelId: string | null): Promise<void> {
  const dialog = element<HTMLDialogElement>("channel-dialog");
  const form = dialog.querySelector("form")!;
  editingChannel = channelId;
  const channel = channelId !== null ? current() : null;
  form.reset();
  dialogError(dialog, null);
  element("channel-dialog-title").textContent = channel ? t("chatPage.editChannel") : t("chatPage.newChannel");
  element("channel-submit").textContent = channel ? t("common.save") : t("common.create");
  element("channel-kind").hidden = channel !== null;
  (form.elements.namedItem("name") as HTMLInputElement).value = channel?.name ?? "";
  (form.elements.namedItem("topic") as HTMLInputElement).value = channel?.topic ?? "";
  const members = element<AssigneePicker>("channel-people");
  members.forMembers = true;
  members.value = channel?.list ?? [];
  element("channel-people-field").hidden = (channel?.kind ?? "Public") !== "Private";
  dialog.showModal();
  try {
    members.options = (await loadPicker()).targets ?? [];
  } catch (error) {
    dialogError(dialog, error);
  }
}

async function submitChannel(form: HTMLFormElement): Promise<void> {
  const dialog = element<HTMLDialogElement>("channel-dialog");
  const name = (form.elements.namedItem("name") as HTMLInputElement).value;
  const topic = (form.elements.namedItem("topic") as HTMLInputElement).value;
  const members = element<AssigneePicker>("channel-people").request;
  try {
    if (editingChannel !== null) {
      const isPrivate = current()?.kind === "Private";
      shown = await saveChannel(editingChannel, { name, topic, people: isPrivate ? members : null });
    } else {
      const kind = kindChosen();
      shown = await createChannel({ kind, name, topic, people: kind === "Private" ? members : null });
    }
    dialog.close();
    await load(async () => shown);
  } catch (error) {
    dialogError(dialog, error);
  }
}

async function openDirectDialog(): Promise<void> {
  const dialog = element<HTMLDialogElement>("direct-dialog");
  dialogError(dialog, null);
  const members = element<AssigneePicker>("direct-people");
  members.forMembers = true;
  members.value = [];
  dialog.showModal();
  try {
    members.options = (await loadPicker()).people ?? [];
  } catch (error) {
    dialogError(dialog, error);
  }
}

async function submitDirect(): Promise<void> {
  const dialog = element<HTMLDialogElement>("direct-dialog");
  const userIds = element<AssigneePicker>("direct-people").value
    .map((p) => p.userId)
    .filter((id): id is string => typeof id === "string");
  try {
    const opened = await openDirect({ userIds });
    dialog.close();
    await load(async () => opened);
  } catch (error) {
    dialogError(dialog, error);
  }
}

async function openBrowseDialog(): Promise<void> {
  const dialog = element<HTMLDialogElement>("browse-dialog");
  dialogError(dialog, null);
  element("browse-list").replaceChildren();
  element("browse-none").hidden = true;
  dialog.showModal();
  try {
    const channels = (await browseChannels()).channels ?? [];
    element("browse-list").replaceChildren(...channels.map((c) => browseRow(c, dialog)));
    element("browse-none").hidden = channels.length > 0;
  } catch (error) {
    dialogError(dialog, error);
  }
}

function browseRow(channel: ChatBrowseChannelDto, dialog: HTMLDialogElement): HTMLElement {
  const row = document.createElement("li");
  row.className = "chat-browse-row";
  const text = document.createElement("div");
  text.className = "chat-browse-text";
  text.append(textElement("strong", `#${channel.name ?? ""}`));
  const meta = [members(channel.memberCount ?? 0)];
  if (channel.isArchived) meta.push(t("chatPage.archivedWord"));
  text.append(textElement("span", meta.join(" · "), "chat-meta"));
  if (channel.topic) text.append(textElement("span", channel.topic, "chat-topic"));
  const open = textElement("button", channel.isJoined || channel.isArchived ? t("common.open") : t("messageList.join"), channel.isJoined || channel.isArchived ? "btn-secondary" : "btn-primary");
  open.type = "button";
  open.addEventListener("click", () => {
    dialog.close();
    const id = channel.id ?? "";
    void load(() => (channel.isJoined || channel.isArchived ? getChat(id) : joinChannel(id)));
  });
  row.append(text, open);
  return row;
}

// "1 member", "5 members".
function members(count: number): string {
  return t(count === 1 ? "chatPage.memberOne" : "chatPage.memberMany", { count });
}

// A window's error line (null: hidden); the backend's 4xx message is shown as it is.
function dialogError(dialog: HTMLDialogElement, error: unknown): void {
  const line = dialog.querySelector<HTMLElement>("[data-error]");
  if (line === null) return;
  line.hidden = error === null;
  line.textContent = error === null ? "" : errorText(error);
}
