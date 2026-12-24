import 'dart:async';

import 'package:flutter/material.dart';
import 'package:flutter/services.dart';

import '../api/api_client.dart';
import '../api/models.g.dart';
import '../app_services.dart';
import '../l10n/strings.dart';
import '../realtime/realtime.dart';
import '../shell/navigation.dart';
import '../ui/ui.dart';
import 'channel_info_screen.dart';
import 'chat_hub.dart';
import 'chat_look.dart';
import 'chat_parts.dart';
import 'chat_strings.dart';
import 'composer.dart';
import 'feed.dart';
import 'message_sheet.dart';
import 'thread_screen.dart';

/// A conversation - a channel or a direct message (EXPERIENCE.md §9 "Conversation"). It opens at the first message not
/// read, under the red "New" line (or at the message a push, a hit or a link names: messageId, around; a reply opens its
/// thread over it: threadId, or the reply messageId names); older messages come as the reader scrolls up. Live news
/// bring new messages in without moving what is read, and when the end is in view on screen the conversation is marked
/// read (PUT Read) and its notifications leave the phone. The bar: the avatar, the name, who it is or how many are in
/// it; Meeting when one can be started, Info.
class ConversationScreen extends StatefulWidget {
  const ConversationScreen({super.key, required this.channelId, this.around, this.messageId, this.threadId});
  final String channelId;
  final int? around;
  final String? messageId;
  final String? threadId;

  @override
  State<ConversationScreen> createState() => _ConversationScreenState();
}

class _ConversationScreenState extends State<ConversationScreen> with WidgetsBindingObserver {
  late AppServices _services;
  late ChatHub _hub;
  final _feed = FeedController();
  final _composer = ComposerController();
  final _news = <StreamSubscription<dynamic>>[];
  final _typing = <String, ({String name, DateTime until})>{};
  ChatChannelDto? _channel;
  ChatChannelItemDto? _item;
  String? _problem;
  ApiException? _error;
  int _readUpTo = 0;
  bool _started = false;
  bool _current = false;
  bool _catching = false;
  bool _again = false;
  String _look = '';
  Timer? _countSoon;
  Timer? _typingGone;

  static const _typingShown = Duration(seconds: 6);
  static const _countAfter = Duration(milliseconds: 800);

  String get _id => widget.channelId;

  /// The other person of a conversation of two (the sidebar's row says who).
  String? get _partner => _item?.personId;

  @override
  void didChangeDependencies() {
    super.didChangeDependencies();
    if (!_started) {
      _started = true;
      _services = AppServices.of(context);
      _hub = ChatHub.of(context);
      WidgetsBinding.instance.addPostFrameCallback((_) => _hub.onScreen.value = _id);
      _hub.addListener(_hubChanged);
      _feed.place.addListener(_placeChanged);
      _services.navigation.tab.addListener(_seen);
      WidgetsBinding.instance.addObserver(this);
      _listen();
      unawaited(_services.push.clearThread('channel:$_id'));
      unawaited(_start());
    }
    // Back on top (a thread or Info closed): what is in view may be read now.
    _current = ModalRoute.isCurrentOf(context) ?? false;
    if (_current) _seen();
  }

  @override
  void dispose() {
    WidgetsBinding.instance.removeObserver(this);
    _services.navigation.tab.removeListener(_seen);
    _hub.removeListener(_hubChanged);
    final hub = _hub;
    final id = _id;
    WidgetsBinding.instance.addPostFrameCallback((_) {
      if (hub.onScreen.value == id) hub.onScreen.value = null;
    });
    for (final subscription in _news) {
      unawaited(subscription.cancel());
    }
    _countSoon?.cancel();
    _typingGone?.cancel();
    _feed.place.removeListener(_placeChanged);
    _feed.dispose();
    _composer.dispose();
    super.dispose();
  }

  @override
  void didChangeAppLifecycleState(AppLifecycleState state) {
    if (state == AppLifecycleState.resumed) _seen();
  }

  void _listen() {
    final realtime = _services.realtime;
    bool here(News news) => news.id('channelId') == _id;
    void changed(News news) {
      final id = news.id('id');
      if (here(news) && id != null && _feed.has(id)) unawaited(_refresh(id));
    }

    _news.addAll([
      realtime.on('message.added').listen((news) {
        if (!here(news)) return;
        final parent = news.id('parentId');
        if (parent == null) {
          unawaited(_catchUp());
        } else if (_feed.has(parent)) {
          unawaited(_refresh(parent)); // its count of replies
        }
      }),
      realtime.on('message.changed').listen(changed),
      realtime.on('meeting.changed').listen(changed),
      realtime.on('channel.changed').listen((news) {
        if (here(news)) unawaited(_refreshHeader());
      }),
      // The assistant went on or off: its conversation takes the composer, or the note in its place.
      realtime.on('assistant.switched').listen((_) {
        if (_channel?.kind == 'Assistant') unawaited(_refreshHeader());
      }),
      realtime.on('typing').listen((news) {
        final who = news.id('userId');
        if (here(news) && who != null && who != _hub.userId) _someoneTypes(who, news.id('name') ?? S.someone);
      }),
      // The assistant's answer as far as it came, in the main flow (in a thread it comes finished).
      realtime.on('assistant.text').listen((news) {
        final author = _partner;
        final channel = _channel;
        if (!here(news) || news.id('parentId') != null || author == null || channel == null) return;
        setState(() => _typing.remove(author));
        _feed.showDraft(author, channel.name, news.id('text') ?? '');
      }),
      realtime.reopened.listen((_) {
        unawaited(_catchUp());
        unawaited(_refreshHeader());
      }),
    ]);
  }

  bool get _visible =>
      mounted &&
      _current &&
      _services.navigation.tab.value == AppTab.chat &&
      (WidgetsBinding.instance.lifecycleState ?? AppLifecycleState.resumed) == AppLifecycleState.resumed;

  void _seen() => unawaited(_readToEnd());

  void _placeChanged() {
    setState(() {});
    _seen();
  }

  // Only what the bar shows: the other person's status and position.
  void _hubChanged() {
    final look = '${_hub.presenceOf(_partner)}|${_hub.detailOf(_partner)}';
    if (look != _look && mounted) setState(() => _look = look);
  }

  // A push, a hit or a link may name a message: a reply opens its thread over the conversation.
  Future<void> _start() async {
    var around = widget.around;
    var thread = widget.threadId;
    int? reply;
    final named = widget.messageId;
    if (named != null) {
      try {
        final message = await _hub.api.message(named);
        if (message.parentId != null) {
          thread ??= message.parentId;
          reply = message.number;
        } else {
          around ??= message.number;
        }
      } on ApiException {
        // gone, or no longer visible: the conversation opens as usual
      }
    }
    await _open(around: around);
    if (thread != null && mounted && _channel != null) _openThread(thread, highlight: reply);
  }

  /// Fetches the conversation: around a message, at its latest (latest), or where the unread begin.
  Future<void> _open({int? around, bool latest = false}) async {
    try {
      final chat = await _hub.api.chat(channelId: _id, around: around);
      if (!mounted) return;
      _hub.take(chat);
      final channel = chat.channel;
      if (channel == null) {
        setState(() => _problem = chat.problem.isEmpty ? S.notFound : chat.problem);
        return;
      }
      var messages = channel.messages;
      var hasOlder = channel.hasOlder;
      var hasNewer = channel.hasNewer;
      final lastRead = channel.lastReadNumber;
      // More unread than the latest page holds: it opens where they begin.
      if (around == null && !latest && lastRead > 0 && hasOlder && messages.isNotEmpty && messages.first.number > lastRead) {
        final page = await _hub.api.messages(_id, around: lastRead);
        if (!mounted) return;
        messages = page.messages;
        hasOlder = page.hasOlder;
        hasNewer = page.hasNewer;
      }
      // Never read (just joined a channel with a past): no line, it opens at the latest.
      final firstUnread = lastRead == 0 && hasOlder
          ? null
          : messages.where((m) => m.number > lastRead && m.authorId != chat.userId).firstOrNull?.number;
      if (channel.kind == 'Direct') unawaited(_hub.picker().then((_) {}, onError: (_) {}));
      setState(() {
        _channel = channel;
        _item = _itemOf(chat) ?? _item;
        _problem = null;
        _error = null;
        _readUpTo = lastRead;
      });
      _feed.show(
        messages,
        hasOlder: hasOlder,
        hasNewer: hasNewer,
        openAt: around ?? (latest ? null : firstUnread),
        newLineAt: firstUnread,
        highlight: around,
      );
    } on ApiException catch (e) {
      if (mounted) setState(() => _error = e);
    }
  }

  ChatChannelItemDto? _itemOf(ChatDto chat) =>
      [...chat.channels, ...chat.directs, ?chat.assistant].where((i) => i.id == _id).firstOrNull;

  void _retry() {
    setState(() {
      _error = null;
      _problem = null;
    });
    unawaited(_open(around: widget.around));
  }

  /// The end is in view, on screen: read up to it.
  Future<void> _readToEnd() async {
    if (_channel == null || !_visible || _feed.placing || _feed.place.value != FeedPlace.end) return;
    final last = _feed.lastNumber;
    if (last <= _readUpTo) return;
    final before = _readUpTo;
    _readUpTo = last;
    try {
      final item = await _hub.api.read(_id, last);
      if (mounted) setState(() => _item = item);
      unawaited(_services.push.clearThread('channel:$_id'));
    } on ApiException {
      _readUpTo = before; // asked again the next time the end is seen
    }
  }

  // What was written in the main flow since the last message shown (when the latest are shown).
  Future<void> _catchUp() async {
    if (_channel == null || _feed.hasNewer) return;
    if (_catching) {
      _again = true;
      return;
    }
    _catching = true;
    try {
      do {
        _again = false;
        final page = await _hub.api.messages(_id, after: _feed.lastNumber);
        if (!mounted) return;
        if (page.messages.isEmpty) continue;
        setState(() {
          for (final message in page.messages) {
            _typing.remove(message.authorId);
          }
        });
        final atEnd = _feed.place.value == FeedPlace.end;
        // Come while the reader is up the conversation: unread, under a "New" line.
        if (_feed.newLineAt == null && !atEnd) {
          _feed.newLineAt = page.messages.where((m) => m.authorId != _hub.userId).firstOrNull?.number;
        }
        _feed.addNewer(page.messages, hasNewer: page.hasNewer, follow: true);
        // At the end they are seen as they come; up the conversation they are counted for the pill.
        if (atEnd) {
          _seen();
        } else {
          _countUnreadSoon();
        }
      } while (_again && mounted);
    } on ApiException {
      // the next news or the next reopening asks again
    } finally {
      _catching = false;
    }
  }

  // How many are unread now (the pill says it): the sidebar's row for this conversation.
  void _countUnreadSoon() {
    _countSoon?.cancel();
    _countSoon = Timer(_countAfter, () async {
      try {
        final chat = await _hub.api.chat();
        if (!mounted) return;
        _hub.take(chat);
        setState(() => _item = _itemOf(chat) ?? _item);
      } on ApiException {
        // the pill keeps the count it had
      }
    });
  }

  // Renamed, archived, joined, its people changed: the bar and what may be done follow; the messages stay as they are.
  Future<void> _refreshHeader() async {
    try {
      final chat = await _hub.api.chat(channelId: _id);
      if (!mounted) return;
      _hub.take(chat);
      setState(() {
        final channel = chat.channel;
        if (channel == null) {
          _problem = chat.problem.isEmpty ? S.notFound : chat.problem;
        } else {
          _channel = channel;
          _item = _itemOf(chat) ?? _item;
        }
      });
    } on ApiException {
      // the next news asks again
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

  Future<ChatMessageDto?> _freshLinks(ChatMessageDto message) async {
    try {
      final fresh = await _hub.api.message(message.id);
      if (mounted) _feed.replace(fresh);
      return fresh;
    } on ApiException {
      return null;
    }
  }

  Future<void> _older() async {
    try {
      final page = await _hub.api.messages(_id, before: _feed.firstNumber);
      if (mounted) _feed.addOlder(page.messages, hasOlder: page.hasOlder);
    } on ApiException catch (e) {
      _feed.olderFailed();
      if (mounted) showSnack(context, e.message, tone: Tone.danger);
    }
  }

  Future<void> _newer() async {
    try {
      final page = await _hub.api.messages(_id, after: _feed.lastNumber);
      if (mounted) _feed.addNewer(page.messages, hasNewer: page.hasNewer, follow: false);
    } on ApiException catch (e) {
      _feed.newerFailed();
      if (mounted) showSnack(context, e.message, tone: Tone.danger);
    }
  }

  void _someoneTypes(String userId, String name) {
    setState(() => _typing[userId] = (name: name, until: DateTime.now().add(_typingShown)));
    _expireTyping();
  }

  void _expireTyping() {
    _typingGone?.cancel();
    if (_typing.isEmpty) return;
    final next = _typing.values.map((t) => t.until).reduce((a, b) => a.isBefore(b) ? a : b);
    _typingGone = Timer(next.difference(DateTime.now()), () {
      if (!mounted) return;
      final now = DateTime.now();
      setState(() => _typing.removeWhere((_, t) => !t.until.isAfter(now)));
      _expireTyping();
    });
  }

  String? get _typingText {
    final names = _typing.values.map((t) => t.name).toList();
    String first(String name) => name.split(' ').first;
    return switch (names.length) {
      0 => null,
      1 => C.typingOne(names.single),
      2 => C.typingTwo(first(names[0]), first(names[1])),
      _ => C.typingMany,
    };
  }

  Future<void> _send(Outgoing outgoing, [PendingMessage? again]) async {
    final channel = _channel;
    if (channel == null) return;
    // Writing goes to the latest: a conversation opened at an older message goes there first.
    if (_feed.hasNewer && again == null) await _open(latest: true);
    final pending = again ?? PendingMessage(outgoing, authorId: _hub.userId, authorName: _services.me.me?.name ?? '');
    if (again == null) {
      _feed.send(pending);
    } else {
      _feed.resending(pending);
    }
    unawaited(HapticFeedback.lightImpact());
    try {
      final posted = await _hub.api.post(_id, PostMessageRequest(body: outgoing.body, fileIds: outgoing.fileIds));
      if (!mounted) return;
      _feed.sent(pending, posted);
      if (!channel.isJoined) unawaited(_refreshHeader()); // writing in a public channel joined it
      _seen();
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

  // A change to a message (a reaction, a pin, a removal): shown as the server answered.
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

  void _openThread(String messageId, {int? highlight}) => unawaited(
    Navigator.of(context).push(
      MaterialPageRoute<void>(
        builder: (_) => ThreadScreen(messageId: messageId, highlight: highlight),
      ),
    ),
  );

  // A meeting here: its card comes in like a message, and the meeting opens (prejoin).
  Future<void> _meet() async {
    try {
      final started = await _hub.api.startMeeting(_id);
      if (!mounted) return;
      final card = started.message;
      if (card != null && !_feed.hasNewer) _feed.addNewer([card], follow: true);
      _services.navigation.openMeeting(started.meetingId);
    } on ApiException catch (e) {
      if (mounted) showSnack(context, e.message, tone: Tone.danger);
    }
  }

  Future<void> _info() async {
    final channel = _channel;
    if (channel == null) return;
    final hit = await Navigator.of(context).push<ChatHitDto>(
      MaterialPageRoute(
        builder: (_) => ChannelInfoScreen(channel: channel, partner: _partner, onChanged: _took),
      ),
    );
    if (hit != null && mounted) await _openHit(hit);
  }

  // A change made in Info (muted, renamed, archived, its people): the bar follows; the messages stay.
  void _took(ChatDto chat) {
    _hub.take(chat);
    setState(() {
      _channel = chat.channel ?? _channel;
      _item = _itemOf(chat) ?? _item;
    });
  }

  // A pinned message chosen: brought into view (fetched around it when it is not loaded); a reply opens its thread.
  Future<void> _openHit(ChatHitDto hit) async {
    final message = hit.message;
    if (message == null) return;
    if (!_feed.reveal(hit.openAt)) await _open(around: hit.openAt);
    if (message.parentId != null && mounted) _openThread(message.parentId!, highlight: message.number);
  }

  Future<void> _toLatest() => _feed.hasNewer ? _open(latest: true) : _feed.toEnd();

  Widget? _pill() {
    if (_feed.placing) return null;
    final place = _feed.place.value;
    final unread = _item?.unread ?? 0;
    final away = place != FeedPlace.end || _feed.hasNewer;
    if (unread > 0 && away) return FeedPill(C.newMessages(unread), onTap: () => unawaited(_toLatest()));
    if (place == FeedPlace.far || (_feed.hasNewer && place != FeedPlace.end)) {
      return FeedPill(C.jumpToLatest, onTap: () => unawaited(_toLatest()));
    }
    return null;
  }

  String _subtitle(ChatChannelDto channel) {
    if (channel.kind == 'Assistant') return [if (channel.isMuted) C.muted, channel.topic].join(' · ');
    if (channel.kind != 'Direct') {
      return [
        if (channel.isArchived) C.archived,
        C.members(channel.memberCount),
        if (channel.isMuted) C.muted,
        if (channel.topic.isNotEmpty) channel.topic,
      ].join(' · ');
    }
    final partner = _partner;
    if (partner == null) return channel.people.length > 1 ? C.peopleCount(channel.people.length) : '';
    final status = _hub.presenceOf(partner);
    return [
      if (status == 'Busy' || status == 'Away') S.presence(status),
      if (channel.isMuted) C.muted,
      _hub.detailOf(partner),
    ].where((t) => t.isNotEmpty).join(' · ');
  }

  PreferredSizeWidget _bar(ChatChannelDto? channel) {
    if (channel == null) return const PushedBar(title: '');
    return PushedBar(
      title: channel.name,
      subtitle: _subtitle(channel),
      avatar: Semantics(
        label: switch (channel.kind) {
          'Direct' when _partner != null => S.presence(_hub.presenceOf(_partner)),
          'Direct' => C.groupConversation,
          'Private' => C.privateChannel,
          'Assistant' => channel.name,
          _ => C.channel,
        },
        child: ConversationAvatar(
          kind: channel.kind,
          name: channel.name,
          personId: _partner,
          presence: _partner == null || channel.kind == 'Assistant' ? null : _hub.presenceOf(_partner),
          size: ChatLook.messageAvatar,
        ),
      ),
      actions: [
        if (channel.canMeet)
          IconButton(tooltip: C.startMeeting, onPressed: () => unawaited(_meet()), icon: const Icon(Icons.videocam_outlined)),
        if (channel.kind != 'Assistant')
          IconButton(tooltip: C.info, onPressed: () => unawaited(_info()), icon: const Icon(Icons.info_outline_rounded)),
      ],
    );
  }

  @override
  Widget build(BuildContext context) {
    final channel = _channel;
    return Scaffold(appBar: _bar(channel), body: _body(channel));
  }

  Widget _body(ChatChannelDto? channel) {
    final problem = _problem;
    if (problem != null) return ErrorState(problem, onRetry: _retry);
    if (channel == null) {
      final error = _error;
      return error == null ? const SkeletonList(cards: 3) : ErrorState(error.message, onRetry: _retry);
    }
    final label = channelLabel(channel.kind, channel.name);
    final pill = _pill();
    return Column(
      children: [
        Expanded(
          child: Stack(
            children: [
              MessageFeed(
                controller: _feed,
                menu: MessageMenu(
                  canWrite: channel.canWrite,
                  onReply: (m) => _openThread(m.id),
                  onPin: (m) => unawaited(_change(() => _hub.api.pin(m.id, pinned: !m.isPinned))),
                  onEdit: _composer.edit,
                  onDelete: (m) => unawaited(_delete(m)),
                ),
                start: C.startOf(label),
                onOlder: () => unawaited(_older()),
                onNewer: () => unawaited(_newer()),
                onReact: (m, emoji) => unawaited(_change(() => _hub.api.react(m.id, emoji))),
                onThread: (m) => _openThread(m.id),
                onResend: (pending) => unawaited(_send(pending.outgoing, pending)),
                freshLinks: _freshLinks,
              ),
              if (pill != null)
                Positioned(
                  left: 0,
                  right: 0,
                  bottom: BpmTokens.sm,
                  child: Center(child: pill),
                ),
            ],
          ),
        ),
        TypingLine(text: _typingText),
        if (channel.canWrite)
          Composer(
            controller: _composer,
            placeholder: C.messageIn(label),
            onSend: (outgoing) => unawaited(_send(outgoing)),
            onEdit: _saveEdit,
            onTyping: () => unawaited(_hub.api.typing(_id).catchError((_) {})),
            draftKey: _id,
          )
        else
          // Nobody writes here now (the assistant is off): the server's own sentence.
          ComposerNote(channel.unavailable.isNotEmpty ? channel.unavailable : channel.isArchived ? C.archivedNote : C.cannotWrite),
      ],
    );
  }
}
