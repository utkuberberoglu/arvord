import 'dart:io';

import '../api/api_client.dart';
import '../api/models.g.dart';

/// The chat's calls (api/Chat, an attachment's upload) - one method per backend call, like the web's api/chat.ts, so no
/// screen writes a path. Every answer is the server's DTO; what it means is the screens'.
class ChatApi {
  ChatApi(this._api);
  final ApiClient _api;

  /// "Read everything": PUT Read takes the number up to which the person has read and the server keeps at most its
  /// latest one, so a list row can mark a conversation read without knowing its messages.
  static const everything = 0x7fffffff;

  /// The sidebar, and (channelId) that conversation with its latest messages - or (around) the ones around that number.
  Future<ChatDto> chat({String? channelId, int? around}) async =>
      ChatDto.fromJson(await _api.getObject('Chat', {'channel': channelId, 'around': around?.toString()}));

  /// A page of a conversation's main flow: older than before, the ones after a number (catching up), or around one.
  Future<ChatMessagesDto> messages(String channelId, {int? before, int? after, int? around}) async => ChatMessagesDto.fromJson(
    await _api.getObject('Chat/Channels/$channelId/Messages', {
      'before': before?.toString(),
      'after': after?.toString(),
      'around': around?.toString(),
    }),
  );

  Future<ChatMessageDto> message(String messageId) async => ChatMessageDto.fromJson(await _api.getObject('Chat/Messages/$messageId'));

  /// The thread a message is in (or under): its message and a page of its replies.
  Future<ChatThreadDto> thread(String messageId, {int? before, int? after}) async => ChatThreadDto.fromJson(
    await _api.getObject('Chat/Messages/$messageId/Thread', {'before': before?.toString(), 'after': after?.toString()}),
  );

  Future<ChatHitsDto> pinned(String channelId) async => ChatHitsDto.fromJson(await _api.getObject('Chat/Channels/$channelId/Pinned'));

  Future<ChatHitsDto> mentions() async => ChatHitsDto.fromJson(await _api.getObject('Chat/Mentions'));

  Future<ChatHitsDto> search(String words) async => ChatHitsDto.fromJson(await _api.getObject('Chat/Search', {'q': words}));

  Future<ChatBrowseDto> browse() async => ChatBrowseDto.fromJson(await _api.getObject('Chat/Browse'));

  /// The people to write to or mention, and what a private channel's list may hold.
  Future<ChatPickerDto> picker() async => ChatPickerDto.fromJson(await _api.getObject('Chat/Picker'));

  Future<ChatDto> createChannel(CreateChannelRequest request) => _chat(_api.post('Chat/Channels', request.toJson()));

  /// The conversation with these people (the one there is, or a new one); none: a note to oneself.
  Future<ChatDto> openDirect(List<String> userIds) => _chat(_api.post('Chat/Direct', OpenDirectRequest(userIds: userIds).toJson()));

  /// The person's conversation with the assistant (the one there is, on or off, or a new one only while it is on).
  Future<ChatDto> openAssistant() => _chat(_api.post('Chat/Assistant', const <String, Object?>{}));

  /// What is null stays as it is.
  Future<ChatDto> saveChannel(String channelId, SaveChannelRequest request) =>
      _chat(_api.put('Chat/Channels/$channelId', request.toJson()));

  Future<ChatDto> archive(String channelId) => _chat(_api.post('Chat/Channels/$channelId/Archive', const <String, Object?>{}));

  Future<ChatDto> join(String channelId) => _chat(_api.post('Chat/Channels/$channelId/Join', const <String, Object?>{}));

  Future<ChatDto> leave(String channelId) => _chat(_api.post('Chat/Channels/$channelId/Leave', const <String, Object?>{}));

  Future<ChatDto> mute(String channelId, {required bool muted}) =>
      _chat(_api.put('Chat/Channels/$channelId/Mute', MuteRequest(muted: muted).toJson()));

  /// A message, or (parentId) a reply in that message's thread; fileIds: attachments uploaded first.
  Future<ChatMessageDto> post(String channelId, PostMessageRequest request) =>
      _message(_api.post('Chat/Channels/$channelId/Messages', request.toJson()));

  Future<ChatMessageDto> edit(String messageId, String body) =>
      _message(_api.put('Chat/Messages/$messageId', EditMessageRequest(body: body).toJson()));

  Future<ChatMessageDto> delete(String messageId) => _message(_api.delete('Chat/Messages/$messageId'));

  /// Gives the emoji, or takes it back when the person had given it.
  Future<ChatMessageDto> react(String messageId, String emoji) =>
      _message(_api.post('Chat/Messages/$messageId/Reactions', ReactRequest(emoji: emoji).toJson()));

  Future<ChatMessageDto> pin(String messageId, {required bool pinned}) =>
      _message(_api.put('Chat/Messages/$messageId/Pin', PinRequest(pinned: pinned).toJson()));

  /// The person has read up to this number; the answer is the conversation's row afterwards.
  Future<ChatChannelItemDto> read(String channelId, int number) async => ChatChannelItemDto.fromJson(
    (await _api.put('Chat/Channels/$channelId/Read', ReadChannelRequest(number: number).toJson())) as Map<String, dynamic>,
  );

  /// A meeting in the conversation: its card goes in like a message.
  Future<ChatMeetingStartedDto> startMeeting(String channelId) async => ChatMeetingStartedDto.fromJson(
    (await _api.post('Chat/Channels/$channelId/Meeting', const <String, Object?>{})) as Map<String, dynamic>,
  );

  /// "Is typing…" for the conversation's other people (nothing is kept).
  Future<void> typing(String channelId) async {
    await _api.post('Chat/Channels/$channelId/Typing', const <String, Object?>{});
  }

  /// A message's attachment (any file but programs and scripts); its Id goes into the message.
  Future<UploadedFileDto> attach(File file, String name, {void Function(double sent)? onProgress, Future<void>? abort}) async =>
      UploadedFileDto.fromJson(
        (await _api.upload('Files', file, name: name, query: {'attachment': 'true'}, onProgress: onProgress, abort: abort))
            as Map<String, dynamic>,
      );

  static Future<ChatDto> _chat(Future<Object?> answer) async => ChatDto.fromJson((await answer) as Map<String, dynamic>);

  static Future<ChatMessageDto> _message(Future<Object?> answer) async => ChatMessageDto.fromJson((await answer) as Map<String, dynamic>);
}
