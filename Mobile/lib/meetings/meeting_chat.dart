import 'dart:async';

import 'package:flutter/foundation.dart';

import '../api/models.g.dart';
import '../realtime/realtime.dart';

/// A meeting's chat: its card's thread in the conversation it was started in (the web's meeting.ts). Whoever is in the
/// meeting may read it and write in it - post, edit and delete their own, react; not pin, no replies to replies - even
/// when the conversation is not theirs to see (the backend's one exception, ChatService.OpenThreadAsync). The messages
/// themselves are the chat's ThreadView (chat_sheet.dart); here only what the stage needs: which thread, and how many
/// replies came while the chat was closed (the Chat button's dot).
class MeetingChat extends ChangeNotifier {
  MeetingChat(Realtime realtime, MeetingChatDto chat) : threadId = chat.threadId {
    _listening = realtime.on('message.added').listen(_added);
  }

  final String threadId;
  late final StreamSubscription<News> _listening;

  /// New replies since the chat was last open.
  int unread = 0;

  /// The chat is on screen: what comes is seen.
  bool _open = false;

  void opened() {
    _open = true;
    unread = 0;
    notifyListeners();
  }

  void closed() => _open = false;

  void _added(News news) {
    if (_open || news.id('parentId') != threadId) return;
    unread += 1;
    notifyListeners();
  }

  @override
  void dispose() {
    unawaited(_listening.cancel());
    super.dispose();
  }
}
