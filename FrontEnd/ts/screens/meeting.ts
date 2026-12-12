import { deleteMessage, editMessage, getChatPicker, getMessage, getThread, postMessage, react } from "../api/chat.js";
import {
  downloadAttendance, getAttendance, getMeeting, joinMeeting, letIn, lockMeeting, lowerHand, muteEveryone, mutePerson, removePerson,
  turnAway,
} from "../api/meetings.js";
import { apiUrl } from "../api/http.js";
import { onNews, onReopened } from "../api/realtime.js";
import type { News } from "../api/realtime.js";
import type { MeetingDto } from "../api/types.js";
import "../components/composer.js";
import type { Composer, ComposerSend, MentionPerson } from "../components/composer.js";
import type { MeetingHostAction, MeetingLeft, MeetingManage, MeetingRoom } from "../components/meeting-room.js";
import { channelLabel, offerReactions } from "../components/message-list.js";
import type { MessageEdit, MessageList, MessageReaction } from "../components/message-list.js";
import { element, errorText, formatDate, hideError, showError, textElement } from "../dom.js";
import { t } from "../i18n.js";
import { getCurrentUserId } from "../session.js";

// A meeting's page (meeting.html?id=; user decisions 2026-10-15 and 2026-10-27; Sally): where it was started, who
// started it, who is in it, and the room - the camera's picture before going in, the meeting inside. The media library is
// loaded here only, when the room is shown (components/meeting-room.ts; meeting.html maps it). Whether the caller may go
// in is the backend's (MeetingDto.CanJoin, Problem); a locked meeting is knocked on and waited at until a host answers
// (news "meeting.room" says something changed: the page asks again). A host's choices in the room go to the backend
// here; who runs it, its lock and its door come back from it. The Chat panel is the meeting's card's thread in its
// conversation (the chat's own list and box; the backend lets whoever is in the meeting read and write it). Hosts see who
// came (Attendance) and may download it.

const id = new URLSearchParams(location.search).get("id") ?? "";
let meeting: MeetingDto = {};
let room: MeetingRoom | null = null;
let waiting = false; // knocking at a locked meeting
let chatList: MessageList | null = null;
let chatBox: Composer | null = null;
let chatLoaded = false;
let unread = 0;
let people: MentionPerson[] = [];

export async function renderMeeting(): Promise<void> {
  if (id === "") {
    showError(new Error(t("meetingPage.noneChosen")));
    return;
  }
  try {
    meeting = await getMeeting(id);
  } catch (error) {
    showError(error);
    return;
  }
  offerReactions(meeting.reactions ?? []);
  drawHead();
  wireAttendance();
  onNews("meeting.room", (data) => {
    if (data["meetingId"] === id) void refresh();
  });
  onReopened(() => void refresh());
  if (!meeting.canJoin) {
    problem(meeting.problem ?? t("meetingPage.cannotJoin"));
    return;
  }
  await import("../components/meeting-room.js");
  room = element<MeetingRoom>("meeting-room");
  room.hidden = false;
  room.manage = manageOf(meeting);
  room.addEventListener("join", () => void enter());
  room.addEventListener("left", (event) => void left((event as CustomEvent<MeetingLeft>).detail.reason));
  room.addEventListener("host", (event) => void act((event as CustomEvent<MeetingHostAction>).detail));
  room.addEventListener("chat", () => void openChat());
  onNews("message.added", (data) => void chatNews(data));
  onNews("message.changed", (data) => void chatChanged(data));
  // Not waited for: it asks the browser for the camera and microphone, the person's answer - the page is drawn (main.ts).
  void room.prepare();
}

// In with a pass from the backend (the media connection opens on this server's own address) - or, locked, knocking.
async function enter(): Promise<void> {
  if (room === null) return;
  hideError();
  try {
    const pass = await joinMeeting(id);
    if (pass.waiting) {
      waiting = true;
      room.knocking();
      return;
    }
    waiting = false;
    const media = new URL(apiUrl(pass.path ?? ""), location.href);
    media.protocol = media.protocol === "https:" ? "wss:" : "ws:";
    await room.enter(media.href, pass.pass ?? "");
  } catch (error) {
    room.back(errorText(error));
  }
}

// Out of the room: going in again is offered while the meeting is on.
async function left(reason: string): Promise<void> {
  if (room === null) return;
  try {
    meeting = await getMeeting(id);
    drawHead();
    room.manage = manageOf(meeting);
    if (!meeting.canJoin) {
      room.hidden = true;
      problem(meeting.problem ?? reason);
      return;
    }
  } catch {
    // offered again all the same
  }
  await room.prepare();
  room.back(reason);
}

// Something changed in the room or at its door: the meeting again; a knocker hears the host's answer.
async function refresh(): Promise<void> {
  try {
    meeting = await getMeeting(id);
  } catch {
    return; // the next news asks again
  }
  drawHead();
  if (room !== null) room.manage = manageOf(meeting);
  // Just in (the chat is open from the start): its thread is the caller's now.
  if (room !== null && room.chatOpen && !chatLoaded && meeting.chat?.threadId) void openChat();
  if (attendanceOpen()) void loadAttendance();
  if (!waiting || room === null) return;
  if (!meeting.canJoin) {
    waiting = false;
    room.back(meeting.problem ?? t("meetingPage.ended"));
  } else if (meeting.door === "TurnedAway") {
    waiting = false;
    room.back(t("meetingPage.turnedAway"));
  } else if (meeting.door !== "Waiting") {
    void enter(); // let in, or the meeting was opened
  }
}

// A host's choice; the answer is the meeting as it is now.
async function act(choice: MeetingHostAction): Promise<void> {
  hideError();
  const who = choice.userId ?? "";
  try {
    switch (choice.action) {
      case "lock": meeting = await lockMeeting(id, true); break;
      case "unlock": meeting = await lockMeeting(id, false); break;
      case "let-in": meeting = await letIn(id, who); break;
      case "turn-away": meeting = await turnAway(id, who); break;
      case "mute": meeting = await mutePerson(id, who); break;
      case "mute-all": meeting = await muteEveryone(id); break;
      case "lower-hand": meeting = await lowerHand(id, who); break;
      case "remove": meeting = await removePerson(id, who); break;
    }
    if (room !== null) room.manage = manageOf(meeting);
  } catch (error) {
    showError(error);
  }
}

function manageOf(shown: MeetingDto): MeetingManage {
  return {
    isHost: shown.isHost === true,
    isLocked: shown.isLocked === true,
    hosts: shown.hosts ?? [],
    knocking: shown.knocking ?? [],
  };
}

// ---- The chat: the meeting's card's thread ----

async function openChat(): Promise<void> {
  if (room === null) return;
  unread = 0;
  room.chatUnread = 0;
  const pane = room.chatPane;
  const chat = meeting.chat;
  if (!chat?.threadId) {
    pane.replaceChildren(textElement("p", t("meetingPage.chatOpening"), "meeting-chat-note")); // in, but not heard of yet: refresh brings it
    return;
  }
  if (chatList === null || chatBox === null) {
    const list = document.createElement("bpm-message-list") as MessageList;
    const box = document.createElement("bpm-composer") as Composer;
    box.compact = true;
    box.placeholder = t("meetingPage.messageEveryone");
    pane.replaceChildren(list, box);
    wireChat(list, box, chat.channelId ?? "", chat.threadId);
    chatList = list;
    chatBox = box;
    void loadPeople();
  }
  if (!chatLoaded) await loadChat(chat.threadId);
}

async function loadChat(threadId: string): Promise<void> {
  if (chatList === null || chatBox === null) return;
  try {
    const thread = await getThread(threadId);
    // Only the messages (Sally): no card above them, no Reply or Pin - one thread, everyone in the meeting reads it.
    chatList.show(thread.replies ?? [], {
      userId: getCurrentUserId() ?? "",
      canWrite: thread.canWrite === true,
      canPin: false,
      canReply: false,
      start: t("meetingPage.chatStart"),
      hasOlder: thread.hasOlder ?? false,
    });
    chatBox.disabled = thread.canWrite !== true;
    chatLoaded = true;
  } catch (error) {
    room?.chatPane.replaceChildren(textElement("p", errorText(error), "meeting-chat-note"));
    chatList = null;
    chatBox = null;
  }
}

function wireChat(list: MessageList, box: Composer, channelId: string, threadId: string): void {
  list.addEventListener("older", async () => {
    try {
      const page = await getThread(threadId, { before: list.firstNumber });
      list.addOlder(page.replies ?? [], page.hasOlder ?? false);
    } catch {
      list.olderFailed();
    }
  });
  list.addEventListener("edit", (event) => void change(() => {
    const { id: messageId, body } = (event as CustomEvent<MessageEdit>).detail;
    return editMessage(messageId, body);
  }));
  list.addEventListener("delete", (event) => void change(() => deleteMessage((event as CustomEvent<{ id: string }>).detail.id)));
  list.addEventListener("react", (event) => void change(() => {
    const { id: messageId, emoji } = (event as CustomEvent<MessageReaction>).detail;
    return react(messageId, emoji);
  }));
  box.addEventListener("send", async (event) => {
    const { body, fileIds } = (event as CustomEvent<ComposerSend>).detail;
    hideError();
    try {
      const message = await postMessage(channelId, { body, parentId: threadId, fileIds });
      list.add([message]);
      list.scrollToBottom();
      box.clear();
    } catch (error) {
      showError(error);
    }
  });
}

async function change(send: () => ReturnType<typeof getMessage>): Promise<void> {
  try {
    chatList?.replace(await send());
  } catch (error) {
    showError(error);
  }
}

// A reply in the meeting's thread: shown at once when the chat is loaded; counted while its panel is closed.
async function chatNews(data: News): Promise<void> {
  const threadId = meeting.chat?.threadId;
  if (!threadId || data["parentId"] !== threadId) return;
  if (room !== null && !room.chatOpen) {
    unread += 1;
    room.chatUnread = unread;
  }
  if (chatList === null || !chatLoaded) return;
  try {
    const page = await getThread(threadId, { after: chatList.lastNumber });
    chatList.add(page.replies ?? []);
    if (chatList.atBottom) chatList.scrollToBottom();
  } catch {
    // shown when the chat is opened again
  }
}

async function chatChanged(data: News): Promise<void> {
  const messageId = data["id"];
  const threadId = meeting.chat?.threadId;
  if (chatList === null || typeof messageId !== "string" || !threadId) return;
  if (data["parentId"] !== threadId && messageId !== threadId) return;
  if (!chatList.has(messageId)) return;
  try {
    chatList.replace(await getMessage(messageId));
  } catch {
    // removed, or no longer theirs to see
  }
}

// The people to mention, asked for once the chat is opened.
async function loadPeople(): Promise<void> {
  if (people.length > 0) return;
  try {
    people = ((await getChatPicker()).people ?? []).flatMap((p) => (p.userId ? [{ id: p.userId, name: p.name ?? "", detail: p.detail }] : []));
    if (chatBox !== null) chatBox.people = people;
    if (chatList !== null) chatList.people = people;
  } catch {
    // nobody to offer after "@" yet
  }
}

// ---- Attendance (a host): who came, when, for how long ----

function wireAttendance(): void {
  const section = element<HTMLDetailsElement>("meeting-attendance");
  section.addEventListener("toggle", () => {
    if (section.open) void loadAttendance();
  });
  element("attendance-download").addEventListener("click", async () => {
    hideError();
    try {
      await downloadAttendance(id, element<HTMLSelectElement>("attendance-format").value);
    } catch (error) {
      showError(error);
    }
  });
}

function attendanceOpen(): boolean {
  return element<HTMLDetailsElement>("meeting-attendance").open;
}

async function loadAttendance(): Promise<void> {
  try {
    const attendance = await getAttendance(id);
    const rows = attendance.people ?? [];
    element("attendance-rows").replaceChildren(...rows.map((person) => {
      const row = document.createElement("tr");
      row.append(
        textElement("td", person.name ?? ""),
        textElement("td", formatDate(person.firstJoined)),
        textElement("td", person.isIn ? t("meetingPage.inNow") : formatDate(person.lastLeft)),
        textElement("td", minutesText(person.minutes ?? 0)),
        textElement("td", String(person.joins ?? 0)),
      );
      return row;
    }));
    element("attendance-empty").hidden = rows.length > 0;
    const format = element<HTMLSelectElement>("attendance-format");
    if (format.options.length === 0) format.replaceChildren(...(attendance.exportFormats ?? []).map((f) => new Option(f, f)));
  } catch (error) {
    showError(error);
  }
}

function minutesText(minutes: number): string {
  if (minutes < 1) return t("meetingPage.underMinute");
  const hours = Math.floor(minutes / 60);
  const rest = minutes % 60;
  return hours === 0 ? t("meetingPage.minutes", { minutes: rest }) : rest === 0 ? t("meetingPage.hours", { hours })
    : t("meetingPage.hoursMinutes", { hours, minutes: rest });
}

// ---- The heading ----

function drawHead(): void {
  const where = meeting.channelId ? channelLabel(meeting.channelKind, meeting.channelName) : "";
  const title = where ? t("meetingPage.meetingIn", { where }) : t("messageList.meeting");
  element("meeting-title").textContent = title;
  document.title = `Arvord · ${title}`;
  const inIt = meeting.people ?? [];
  const parts = [t("meetingPage.startedBy", { name: meeting.startedBy ?? "", moment: formatDate(meeting.startedAt) })];
  if (meeting.isEnded) parts.push(t("meetingPage.endedAt", { moment: formatDate(meeting.endedAt) }));
  else parts.push(inIt.length === 0 ? t("meetingPage.nobodyIn") : t("meetingPage.inIt", { names: inIt.map((p) => p.name ?? "").join(", ") }));
  if (meeting.isLocked && !meeting.isEnded) parts.push(t("meetingPage.locked"));
  element("meeting-meta").textContent = parts.join(" · ");
  const back = element<HTMLAnchorElement>("meeting-back");
  back.hidden = !meeting.channelId;
  if (meeting.channelId) back.href = `chat.html?channel=${encodeURIComponent(meeting.channelId)}`;
  element("meeting-attendance").hidden = meeting.isHost !== true;
}

function problem(text: string): void {
  const line = element("meeting-problem");
  line.textContent = text;
  line.hidden = false;
}
