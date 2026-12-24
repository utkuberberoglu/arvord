// The chat: channels, direct messages, their messages and threads - one function per backend call (api/Chat).
import { del, get, post, put } from "./http.js";
import type {
  ChatBadgeDto,
  ChatBrowseDto,
  ChatChannelItemDto,
  ChatDto,
  ChatHitsDto,
  ChatMeetingStartedDto,
  ChatMessageDto,
  ChatMessagesDto,
  ChatNoticeDto,
  ChatPickerDto,
  ChatThreadDto,
  CreateChannelRequest,
  OpenDirectRequest,
  PostMessageRequest,
  SaveChannelRequest,
} from "./types.js";

/** Which messages of a flow: older than before, written after a number (catching up), or around one. */
export interface MessagePage {
  before?: number;
  after?: number;
  around?: number;
}

function pageQuery(page: MessagePage): string {
  const query = new URLSearchParams();
  if (page.before !== undefined) query.set("before", String(page.before));
  if (page.after !== undefined) query.set("after", String(page.after));
  if (page.around !== undefined) query.set("around", String(page.around));
  const text = query.toString();
  return text ? `?${text}` : "";
}

/**
 * The sidebar, and the channel asked for with its latest messages - or (around) with the ones around that message number.
 * None asked: the sidebar alone.
 */
export function getChat(channelId?: string | null, around?: number | null): Promise<ChatDto> {
  if (!channelId) return get<ChatDto>("Chat");
  const query = around ? `&around=${around}` : "";
  return get<ChatDto>(`Chat?channel=${encodeURIComponent(channelId)}${query}`);
}

/** A page of a channel's main flow. */
export function getMessages(channelId: string, page: MessagePage): Promise<ChatMessagesDto> {
  return get<ChatMessagesDto>(`Chat/Channels/${channelId}/Messages${pageQuery(page)}`);
}

export function getMessage(messageId: string): Promise<ChatMessageDto> {
  return get<ChatMessageDto>(`Chat/Messages/${messageId}`);
}

/** What a browser notification says about a message (the "notify" news names it). */
export function getNotice(messageId: string): Promise<ChatNoticeDto> {
  return get<ChatNoticeDto>(`Chat/Messages/${messageId}/Notice`);
}

/** The menu's Chat badge (the backend counts). */
export function getChatBadge(): Promise<ChatBadgeDto> {
  return get<ChatBadgeDto>("Chat/Badge");
}

/** The thread a message is in (or under): the message and a page of its replies. */
export function getThread(messageId: string, page: MessagePage = {}): Promise<ChatThreadDto> {
  return get<ChatThreadDto>(`Chat/Messages/${messageId}/Thread${pageQuery(page)}`);
}

/** The channel's pinned messages, the latest pinned first. */
export function getPinned(channelId: string): Promise<ChatHitsDto> {
  return get<ChatHitsDto>(`Chat/Channels/${channelId}/Pinned`);
}

/** Messages that mention the caller, the latest first. */
export function getMentions(): Promise<ChatHitsDto> {
  return get<ChatHitsDto>("Chat/Mentions");
}

/** Messages with every word, in the channels the caller sees, the latest first. */
export function searchMessages(q: string): Promise<ChatHitsDto> {
  return get<ChatHitsDto>(`Chat/Search?q=${encodeURIComponent(q)}`);
}

export function browseChannels(): Promise<ChatBrowseDto> {
  return get<ChatBrowseDto>("Chat/Browse");
}

/** What the pickers offer: people to write to or mention, and what a private channel's list may hold. */
export function getChatPicker(): Promise<ChatPickerDto> {
  return get<ChatPickerDto>("Chat/Picker");
}

export function createChannel(request: CreateChannelRequest): Promise<ChatDto> {
  return post<ChatDto>("Chat/Channels", request);
}

export function openDirect(request: OpenDirectRequest): Promise<ChatDto> {
  return post<ChatDto>("Chat/Direct", request);
}

/** The caller's conversation with the assistant: the one there is (on or off), or a new one (only while it is on). */
export function openAssistant(): Promise<ChatDto> {
  return post<ChatDto>("Chat/Assistant", {});
}

export function saveChannel(channelId: string, request: SaveChannelRequest): Promise<ChatDto> {
  return put<ChatDto>(`Chat/Channels/${channelId}`, request);
}

export function archiveChannel(channelId: string): Promise<ChatDto> {
  return post<ChatDto>(`Chat/Channels/${channelId}/Archive`, {});
}

export function joinChannel(channelId: string): Promise<ChatDto> {
  return post<ChatDto>(`Chat/Channels/${channelId}/Join`, {});
}

export function leaveChannel(channelId: string): Promise<ChatDto> {
  return post<ChatDto>(`Chat/Channels/${channelId}/Leave`, {});
}

/** A message, or (parentId) a reply in a message's thread; fileIds: attachments uploaded first. */
export function postMessage(channelId: string, message: PostMessageRequest): Promise<ChatMessageDto> {
  return post<ChatMessageDto>(`Chat/Channels/${channelId}/Messages`, message);
}

export function editMessage(messageId: string, body: string): Promise<ChatMessageDto> {
  return put<ChatMessageDto>(`Chat/Messages/${messageId}`, { body });
}

export function deleteMessage(messageId: string): Promise<ChatMessageDto> {
  return del<ChatMessageDto>(`Chat/Messages/${messageId}`);
}

/** Gives the emoji, or takes it back when the caller had given it. */
export function react(messageId: string, emoji: string): Promise<ChatMessageDto> {
  return post<ChatMessageDto>(`Chat/Messages/${messageId}/Reactions`, { emoji });
}

export function pinMessage(messageId: string, pinned: boolean): Promise<ChatMessageDto> {
  return put<ChatMessageDto>(`Chat/Messages/${messageId}/Pin`, { pinned });
}

/** The caller has read up to this number; the answer is the channel's sidebar row afterwards. */
export function markRead(channelId: string, number: number): Promise<ChatChannelItemDto> {
  return put<ChatChannelItemDto>(`Chat/Channels/${channelId}/Read`, { number });
}

/** Starts a meeting in the conversation: its card goes in like a message; the answer names the meeting. */
export function startMeeting(channelId: string): Promise<ChatMeetingStartedDto> {
  return post<ChatMeetingStartedDto>(`Chat/Channels/${channelId}/Meeting`, {});
}

/** Mutes the conversation for the caller, or unmutes it; the answer is the screen afterwards. */
export function muteChannel(channelId: string, muted: boolean): Promise<ChatDto> {
  return put<ChatDto>(`Chat/Channels/${channelId}/Mute`, { muted });
}

/** "Is typing…" for the channel's other people (nothing is kept). */
export function sendTyping(channelId: string): Promise<void> {
  return post<void>(`Chat/Channels/${channelId}/Typing`, {});
}
