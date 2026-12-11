import 'dart:math';

import 'package:flutter/material.dart';

import '../chat/chat_hub.dart';
import '../chat/thread_screen.dart';
import '../ui/ui.dart';
import 'meeting_chat.dart';
import 'meeting_look.dart';
import 'meeting_session.dart';
import 'meeting_sheets.dart';
import 'meetings_strings.dart';

/// The meeting's chat over the stage (EXPERIENCE.md §12): a sheet at half height that can grow, with the thread as the
/// chat shows every thread (ThreadView: the same cells, box, mentions, files and reactions) - no card above the
/// messages, no pin, no replies.
Future<void> showMeetingChat(BuildContext context, MeetingSession session) => showModalBottomSheet<void>(
  context: context,
  isScrollControlled: true,
  builder: (sheet) => _ChatSheet(session: session),
);

class _ChatSheet extends StatefulWidget {
  const _ChatSheet({required this.session});
  final MeetingSession session;

  @override
  State<_ChatSheet> createState() => _ChatSheetState();
}

class _ChatSheetState extends State<_ChatSheet> {
  MeetingChat? _chat;
  bool _expanded = false;

  @override
  void initState() {
    super.initState();
    widget.session.addListener(_sessionChanged);
    _attach();
  }

  @override
  void didChangeDependencies() {
    super.didChangeDependencies();
    // The long press offers the meeting's palette (the server's one list, as the chat's).
    if (widget.session.meeting.reactions.isNotEmpty) ChatHub.of(context).offer(widget.session.meeting.reactions);
  }

  @override
  void dispose() {
    _chat?.closed();
    widget.session.removeListener(_sessionChanged);
    super.dispose();
  }

  // In, but not heard of yet: the chat comes with the meeting's next answer.
  void _sessionChanged() {
    if (_attach()) setState(() {});
  }

  bool _attach() {
    final chat = widget.session.chat;
    if (identical(chat, _chat)) return false;
    _chat?.closed();
    _chat = chat;
    // Opening it tells the stage (its unread dot): after this frame, not while the sheet builds.
    if (chat != null) WidgetsBinding.instance.addPostFrameCallback((_) => chat.opened());
    return true;
  }

  @override
  Widget build(BuildContext context) {
    final size = MediaQuery.sizeOf(context);
    final keyboard = MediaQuery.viewInsetsOf(context).bottom;
    final top = MediaQuery.paddingOf(context).top;
    final wanted = size.height * (_expanded ? MeetingLook.sheetMax : MeetingLook.sheetHalf);
    final chat = _chat;
    return Padding(
      padding: EdgeInsets.only(bottom: keyboard),
      child: SizedBox(
        height: min(wanted, size.height - keyboard - top),
        child: Column(
          crossAxisAlignment: CrossAxisAlignment.stretch,
          children: [
            SheetTitle(
              Mt.chat,
              trailing: IconButton(
                tooltip: _expanded ? Mt.smaller : Mt.larger,
                onPressed: () => setState(() => _expanded = !_expanded),
                icon: Icon(_expanded ? Icons.close_fullscreen_rounded : Icons.open_in_full_rounded),
              ),
            ),
            const Divider(),
            Expanded(
              child: chat == null ? const EmptyState(Mt.chatSoon) : ThreadView(messageId: chat.threadId, canPin: false, showHead: false),
            ),
          ],
        ),
      ),
    );
  }
}
