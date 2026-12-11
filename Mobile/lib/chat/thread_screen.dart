import 'dart:async';

import 'package:flutter/material.dart';
import 'package:flutter/services.dart';

import '../api/api_client.dart';
import '../api/models.g.dart';
import '../app_services.dart';
import '../realtime/realtime.dart';
import '../ui/ui.dart';
import 'chat_hub.dart';
import 'chat_parts.dart';
import 'chat_strings.dart';
import 'composer.dart';
import 'feed.dart';
import 'message_sheet.dart';

/// A thread (EXPERIENCE.md §9 "Thread"): its message on top, a hairline with the count, the replies, the box "Reply…".
/// Replies do not move the conversation's read marker. Live: a reply written comes in, a change shows; after a lost
/// connection what was missed is fetched. A widget of its own so a meeting's chat - the meeting card's thread - can sit
/// in a sheet (canPin: false there).
class ThreadView extends StatefulWidget {
  const ThreadView({super.key, required this.messageId, this.highlight, this.canPin = true, this.showHead = true, this.onLoaded});

  /// The thread's message, or any reply in it.
  final String messageId;

  /// A reply to bring into view (a push, a hit).
  final int? highlight;
  final bool canPin;

  /// The thread's own message above its replies (false: a meeting's chat, whose message is the meeting's card).
  final bool showHead;

  /// Where the thread is, once known (the screen's bar says it).
  final ValueChanged<ChatThreadDto>? onLoaded;

  @override
  State<ThreadView> createState() => _ThreadViewState();
}

class _ThreadViewState extends State<ThreadView> {
  late AppServices _services;
  late ChatHub _hub;
  final _feed = FeedController();
  final _composer = ComposerController();
  final _news = <StreamSubscription<dynamic>>[];
  ChatThreadDto? _thread;
  ApiException? _error;
  bool _started = false;
  bool _catching = false;
  bool _again = false;

  String? get _rootId => _thread?.root?.id;

  @override
  void didChangeDependencies() {
    super.didChangeDependencies();
    if (_started) return;
    _started = true;
    _services = AppServices.of(context);
    _hub = ChatHub.of(context);
    final realtime = _services.realtime;
    bool inThread(News news) => _rootId != null && (news.id('parentId') == _rootId || news.id('id') == _rootId);
    _news.addAll([
      realtime.on('message.added').listen((news) {
        if (news.id('parentId') == _rootId) unawaited(_catchUp());
      }),
      realtime.on('message.changed').listen((news) => _changed(news, inThread)),
      realtime.on('meeting.changed').listen((news) => _changed(news, inThread)),
      realtime.reopened.listen((_) => unawaited(_catchUp())),
    ]);
    _feed.place.addListener(_placeChanged);
    unawaited(_load(highlight: widget.highlight));
  }

  @override
  void dispose() {
    for (final subscription in _news) {
      unawaited(subscription.cancel());
    }
    _feed.place.removeListener(_placeChanged);
    _feed.dispose();
    _composer.dispose();
    super.dispose();
  }

  void _placeChanged() => setState(() {});

  void _changed(News news, bool Function(News) inThread) {
    final id = news.id('id');
    if (id != null && inThread(news) && _feed.has(id)) unawaited(_refresh(id));
  }

  Future<void> _load({int? highlight}) async {
    try {
      final thread = await _hub.api.thread(widget.messageId);
      if (!mounted) return;
      setState(() {
        _thread = thread;
        _error = null;
      });
      _feed.show(
        thread.replies,
        hasOlder: thread.hasOlder,
        hasNewer: thread.hasNewer,
        head: widget.showHead ? thread.root : null,
        openAt: highlight,
        highlight: highlight,
      );
      widget.onLoaded?.call(thread);
    } on ApiException catch (e) {
      if (mounted) setState(() => _error = e);
    }
  }

  Future<void> _refresh(String messageId) async {
    try {
      final message = await _hub.api.message(messageId);
      if (mounted) _feed.replace(message);
    } on ApiException {
      // the next news asks again
    }
  }

  Future<void> _older() async {
    final root = _rootId;
    if (root == null) return;
    try {
      final page = await _hub.api.thread(root, before: _feed.firstNumber);
      if (mounted) _feed.addOlder(page.replies, hasOlder: page.hasOlder);
    } on ApiException {
      _feed.olderFailed();
    }
  }

  Future<void> _newer() async {
    final thread = _thread;
    if (thread == null) return;
    try {
      final page = await _hub.api.thread(thread.root!.id, after: _feed.lastNumber == 0 ? thread.root!.number : _feed.lastNumber);
      if (mounted) _feed.addNewer(page.replies, hasNewer: page.hasNewer, follow: false);
    } on ApiException {
      _feed.newerFailed();
    }
  }

  // The replies written since the last one shown, and the thread's message as it is now (its count).
  Future<void> _catchUp() async {
    final thread = _thread;
    if (thread == null || _feed.hasNewer) return;
    if (_catching) {
      _again = true;
      return;
    }
    _catching = true;
    try {
      do {
        _again = false;
        final page = await _hub.api.thread(thread.root!.id, after: _feed.lastNumber == 0 ? thread.root!.number : _feed.lastNumber);
        if (!mounted) return;
        if (page.root != null) _feed.replace(page.root!);
        _feed.addNewer(page.replies, hasNewer: page.hasNewer, follow: true);
      } while (_again && mounted);
    } on ApiException {
      // the next news or reopening asks again
    } finally {
      _catching = false;
    }
  }

  Future<void> _send(Outgoing outgoing, [PendingMessage? again]) async {
    final thread = _thread;
    if (thread == null) return;
    if (_feed.hasNewer && again == null) await _load();
    final pending = again ?? PendingMessage(outgoing, authorId: _hub.userId, authorName: _services.me.me?.name ?? '');
    if (again == null) {
      _feed.send(pending);
    } else {
      _feed.resending(pending);
    }
    unawaited(HapticFeedback.lightImpact());
    try {
      final reply = await _hub.api.post(
        thread.channelId,
        PostMessageRequest(body: outgoing.body, parentId: thread.root!.id, fileIds: outgoing.fileIds),
      );
      if (!mounted) return;
      _feed.sent(pending, reply);
      unawaited(_refresh(thread.root!.id));
    } on ApiException catch (e) {
      if (!mounted) return;
      _feed.notSent(pending, e.message);
      unawaited(HapticFeedback.heavyImpact());
    }
  }

  Future<bool> _saveEdit(ChatMessageDto message, String body) async {
    try {
      final edited = await _hub.api.edit(message.id, body);
      if (mounted) _feed.replace(edited);
      return true;
    } on ApiException catch (e) {
      if (mounted) showSnack(context, e.message, tone: Tone.danger);
      return false;
    }
  }

  Future<void> _change(Future<ChatMessageDto> Function() request) async {
    try {
      final message = await request();
      if (mounted) _feed.replace(message);
    } on ApiException catch (e) {
      if (mounted) showSnack(context, e.message, tone: Tone.danger);
    }
  }

  Future<void> _delete(ChatMessageDto message) async {
    if (await confirmDelete(context)) await _change(() => _hub.api.delete(message.id));
  }

  Future<ChatMessageDto?> _freshLinks(ChatMessageDto message) async {
    try {
      final fresh = await _hub.api.message(message.id);
      if (mounted) _feed.replace(fresh);
      return fresh;
    } on ApiException {
      return null;
    }
  }

  @override
  Widget build(BuildContext context) {
    final thread = _thread;
    if (thread == null) {
      final error = _error;
      if (error != null) {
        return ErrorState(
          error.message,
          onRetry: () {
            setState(() => _error = null);
            unawaited(_load(highlight: widget.highlight));
          },
        );
      }
      return const SkeletonList(cards: 3);
    }
    final menu = MessageMenu(
      canWrite: thread.canWrite,
      canPin: widget.canPin,
      onPin: (m) => unawaited(_change(() => _hub.api.pin(m.id, pinned: !m.isPinned))),
      onEdit: _composer.edit,
      onDelete: (m) => unawaited(_delete(m)),
    );
    final far = _feed.place.value == FeedPlace.far || (_feed.hasNewer && _feed.place.value != FeedPlace.end);
    return Column(
      children: [
        Expanded(
          child: Stack(
            children: [
              MessageFeed(
                controller: _feed,
                menu: menu,
                onOlder: () => unawaited(_older()),
                onNewer: () => unawaited(_newer()),
                onReact: (m, emoji) => unawaited(_change(() => _hub.api.react(m.id, emoji))),
                onResend: (pending) => unawaited(_send(pending.outgoing, pending)),
                freshLinks: _freshLinks,
              ),
              if (far && !_feed.placing)
                Positioned(
                  left: 0,
                  right: 0,
                  bottom: BpmTokens.sm,
                  child: Center(child: FeedPill(C.jumpToLatest, onTap: () => unawaited(_feed.hasNewer ? _load() : _feed.toEnd()))),
                ),
            ],
          ),
        ),
        if (thread.canWrite)
          Composer(
            controller: _composer,
            placeholder: C.replyHint,
            onSend: (outgoing) => unawaited(_send(outgoing)),
            onEdit: _saveEdit,
            draftKey: '${thread.channelId}:${thread.root!.id}',
          )
        else
          ComposerNote(thread.root?.isDeleted ?? false ? C.deleted : C.cannotWrite),
      ],
    );
  }
}

/// A thread on its own screen: "Thread" over the conversation's name.
class ThreadScreen extends StatefulWidget {
  const ThreadScreen({super.key, required this.messageId, this.highlight});
  final String messageId;
  final int? highlight;

  @override
  State<ThreadScreen> createState() => _ThreadScreenState();
}

class _ThreadScreenState extends State<ThreadScreen> {
  String? _where;

  @override
  Widget build(BuildContext context) => Scaffold(
    appBar: PushedBar(title: C.thread, subtitle: _where),
    body: ThreadView(
      messageId: widget.messageId,
      highlight: widget.highlight,
      onLoaded: (thread) => setState(() => _where = channelLabel(thread.channelKind, thread.channelName)),
    ),
  );
}
