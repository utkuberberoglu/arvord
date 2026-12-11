import 'dart:async';

import 'package:flutter/material.dart';
import 'package:flutter/rendering.dart';

import '../api/models.g.dart';
import '../ui/ui.dart';
import 'chat_hub.dart';
import 'chat_strings.dart';
import 'message_cell.dart';
import 'message_sheet.dart';

/// What the composer hands over to be sent: the text as the server keeps it (mentions as <@Id>), the attachments that are
/// in, and - to show it until the server answers - their names and the people it mentions.
class Outgoing {
  const Outgoing({required this.body, required this.fileIds, required this.files, required this.mentions});
  final String body;
  final List<String> fileIds;
  final List<ChatFileDto> files;
  final List<PersonOptionDto> mentions;
}

/// A message being sent (EXPERIENCE.md §9): in the feed at once with "Sending…"; "Not sent · Retry" when it failed - it is
/// never sent again by itself.
class PendingMessage {
  PendingMessage(this.outgoing, {required String authorId, required String authorName})
    : key = 'pending-${_next++}',
      shown = ChatMessageDto(
        authorId: authorId,
        authorName: authorName,
        body: outgoing.body,
        createdAt: DateTime.now().toUtc(),
        files: outgoing.files,
        mentions: outgoing.mentions,
      );

  static var _next = 0;
  final String key;
  final Outgoing outgoing;

  /// How it looks meanwhile.
  final ChatMessageDto shown;

  /// Why it did not go (null: on its way).
  String? error;

  bool get failed => error != null;
}

/// Where the reader is: at the end of what is loaded, within a screen of it, or further up.
enum FeedPlace { end, near, far }

/// What a feed of messages shows and where it stands (MessageFeed draws it; the screen asks the server and hands the
/// answers in): the messages oldest first and the ones being sent after them, a thread's own message on top, whether
/// older or newer ones exist, the "New" line, the message just opened at.
///
/// The feed is held at an anchor: the messages before it grow upwards from it, the ones after it downwards, so older
/// pages arriving above, newer ones below, a picture or a reaction changing elsewhere never move what is read. It opens
/// with the anchor at the first unread message (or the one opened at) on a reading line near the top; once the reader
/// is at the end, everything joins the part above and the anchor is the bottom, where new messages join without a jump.
class FeedController extends ChangeNotifier {
  final scroll = ScrollController();
  final place = ValueNotifier(FeedPlace.end);

  final _messages = <ChatMessageDto>[];
  final _pending = <PendingMessage>[];
  ChatMessageDto? _draft;
  String? _anchorKey;
  bool _placing = false;
  bool _settling = false;
  bool _disposed = false;
  Timer? _unmark;

  bool hasOlder = false;
  bool hasNewer = false;
  bool loadingOlder = false;
  bool loadingNewer = false;

  /// A thread's own message, above its replies.
  ChatMessageDto? head;

  /// The number of the first message not read when it opened: the "New" line goes above it.
  int? newLineAt;

  /// The message opened at (a search, a push, a link): it glows for a moment.
  int? highlighted;

  static const _readingLine = 0.2;
  static const _endSlack = 40.0;
  static const _markFor = Duration(milliseconds: 2500);
  static const _askAgainAfter = Duration(seconds: 3);
  static const _draftKey = 'draft';

  int get length => _messages.length + _pending.length + (_draft == null ? 0 : 1);
  bool get placing => _placing;

  /// The message drawn at an index - the ones being sent come after the messages, as they look meanwhile, and last a
  /// message still being written.
  ChatMessageDto at(int index) {
    if (index < _messages.length) return _messages[index];
    final sending = index - _messages.length;
    return sending < _pending.length ? _pending[sending].shown : _draft!;
  }

  PendingMessage? pendingAt(int index) {
    final sending = index - _messages.length;
    return sending >= 0 && sending < _pending.length ? _pending[sending] : null;
  }

  /// A message still being written (the assistant's): nothing can be done with it yet.
  bool isDraftAt(int index) => _draft != null && index == length - 1;

  String keyAt(int index) {
    if (index < _messages.length) return _messages[index].id;
    final sending = index - _messages.length;
    return sending < _pending.length ? _pending[sending].key : _draftKey;
  }

  int indexOfKey(String key) {
    for (var i = 0; i < length; i++) {
      if (keyAt(i) == key) return i;
    }
    return -1;
  }

  /// Where the part below the anchor starts (the length: nothing below it).
  int get anchor {
    final key = _anchorKey;
    if (key == null) return length;
    final at = indexOfKey(key);
    return at < 0 ? length : at;
  }

  int get firstNumber => _messages.isEmpty ? 0 : _messages.first.number;
  int get lastNumber => _messages.isEmpty ? 0 : _messages.last.number;

  bool has(String messageId) => head?.id == messageId || _messages.any((m) => m.id == messageId);

  bool get atEnd => !scroll.hasClients || scroll.position.pixels >= scroll.position.maxScrollExtent - _endSlack;

  /// A page to show (the messages that were there go; the ones being sent stay). openAt: the number to open at - the
  /// first unread one, or a message a hit or a push named; null: at the end.
  void show(
    List<ChatMessageDto> messages, {
    required bool hasOlder,
    required bool hasNewer,
    ChatMessageDto? head,
    int? openAt,
    int? newLineAt,
    int? highlight,
  }) {
    _messages
      ..clear()
      ..addAll(messages);
    _draft = null;
    this.hasOlder = hasOlder;
    this.hasNewer = hasNewer;
    this.head = head;
    this.newLineAt = newLineAt;
    loadingOlder = false;
    loadingNewer = false;
    _anchorKey = openAt == null ? null : _messages.where((m) => m.number >= openAt).firstOrNull?.id;
    _mark(highlight);
    _placeAfterFrame();
  }

  /// Brings a message that is loaded to the reading line and marks it; false when it is not loaded.
  bool reveal(int number) {
    final target = _messages.where((m) => m.number == number).firstOrNull;
    if (target == null) return false;
    _anchorKey = target.id;
    _mark(number);
    _placeAfterFrame();
    return true;
  }

  /// Older messages, above; what is read stays where it is.
  void addOlder(List<ChatMessageDto> older, {required bool hasOlder}) {
    final first = firstNumber;
    final known = {for (final m in _messages) m.id};
    _messages.insertAll(0, older.where((m) => !known.contains(m.id) && (first == 0 || m.number < first)));
    this.hasOlder = hasOlder;
    loadingOlder = false;
    notifyListeners();
  }

  /// Asking failed: asked again a little later, when the reader is still near that end.
  void olderFailed() => Future<void>.delayed(_askAgainAfter, () => loadingOlder = false);

  void newerFailed() => Future<void>.delayed(_askAgainAfter, () => loadingNewer = false);

  /// Newer messages, below (one already shown is replaced). follow: they are live - a reader at the end sees them come;
  /// otherwise (a page asked for by scrolling) they wait below.
  void addNewer(List<ChatMessageDto> newer, {bool? hasNewer, required bool follow}) {
    final wasEnd = atEnd;
    final added = <String>{};
    // The finished message takes the place of the one being written.
    final draft = _draft;
    if (draft != null && newer.any((m) => m.authorId == draft.authorId)) {
      _draft = null;
      if (_anchorKey == _draftKey) _anchorKey = null;
    }
    for (final message in newer) {
      final at = _messages.indexWhere((m) => m.id == message.id);
      if (at >= 0) {
        _messages[at] = message;
      } else {
        _messages.add(message);
        added.add(message.id);
      }
    }
    if (hasNewer != null) this.hasNewer = hasNewer;
    loadingNewer = false;
    if (added.isNotEmpty) {
      _messages.sort((a, b) => a.number.compareTo(b.number));
      // At the end and following: they join above the anchor (the bottom) and show at once; else they wait below it.
      if (_anchorKey == null && !(follow && wasEnd)) _anchorKey = _messages.firstWhere((m) => added.contains(m.id)).id;
    }
    notifyListeners();
    if (added.isNotEmpty && follow && wasEnd && _anchorKey != null) _toEndAfterFrame();
  }

  /// A message as the server has it now (edited, reacted to, pinned, its card changed); false when it is not shown.
  bool replace(ChatMessageDto message) {
    if (head?.id == message.id) {
      head = message;
    } else {
      final at = _messages.indexWhere((m) => m.id == message.id);
      if (at < 0) return false;
      _messages[at] = message;
    }
    notifyListeners();
    return true;
  }

  /// The text so far of a message still being written. A reader at the end follows it; further up, it waits below.
  void showDraft(String authorId, String authorName, String text) {
    final wasEnd = atEnd;
    final first = _draft == null;
    _draft = ChatMessageDto(authorId: authorId, authorName: authorName, body: text, createdAt: DateTime.now().toUtc());
    if (first && !wasEnd && _anchorKey == null) _anchorKey = _draftKey;
    notifyListeners();
    if (wasEnd && _anchorKey != null) _toEndAfterFrame();
  }

  /// A message just written: it shows at once at the end, and the feed goes there.
  void send(PendingMessage pending) {
    _pending.add(pending);
    notifyListeners();
    _toEndAfterFrame();
  }

  /// The server took it: the message it became takes its place.
  void sent(PendingMessage pending, ChatMessageDto message) {
    final wasAnchor = _anchorKey == pending.key;
    _pending.remove(pending);
    if (!_messages.any((m) => m.id == message.id)) {
      _messages
        ..add(message)
        ..sort((a, b) => a.number.compareTo(b.number));
    }
    if (wasAnchor) _anchorKey = message.id;
    notifyListeners();
  }

  void notSent(PendingMessage pending, String error) {
    pending.error = error;
    notifyListeners();
  }

  void resending(PendingMessage pending) {
    pending.error = null;
    notifyListeners();
  }

  void discard(PendingMessage pending) {
    if (_anchorKey == pending.key) {
      final next = _pending.indexOf(pending) + 1;
      _anchorKey = next < _pending.length ? _pending[next].key : null;
    }
    _pending.remove(pending);
    notifyListeners();
  }

  /// To the end of what is loaded (the pill, a message sent) - the screen loads the latest first when there are newer.
  Future<void> toEnd() async {
    // The end of a long feed is only estimated until it is laid out: a few strides get there.
    for (var stride = 0; stride < 3 && !_disposed && scroll.hasClients && !_atMax; stride++) {
      final position = scroll.position;
      if (position.maxScrollExtent - position.pixels > position.viewportDimension * 2) {
        position.jumpTo(position.maxScrollExtent - position.viewportDimension);
      }
      await position.animateTo(position.maxScrollExtent, duration: const Duration(milliseconds: 200), curve: Curves.easeOut);
    }
    settle();
  }

  /// At the very end and still: everything joins the part above the anchor - a short conversation can then not be
  /// scrolled off the screen, and new messages join at the bottom without moving anything.
  void settle() {
    if (_disposed || _anchorKey == null || !_atMax) return;
    _anchorKey = null;
    notifyListeners();
    // The same picture, held from the other side: where the reader is is measured once it is laid out so.
    _settling = true;
    scroll.jumpTo(0);
    WidgetsBinding.instance.addPostFrameCallback((_) {
      _settling = false;
      measure();
    });
  }

  /// Where the reader is (the screen's pills and its read marker follow it).
  void measure() {
    if (_disposed || _settling || _placing || !scroll.hasClients) return;
    final position = scroll.position;
    final away = position.maxScrollExtent - position.pixels;
    place.value = away <= _endSlack
        ? FeedPlace.end
        : away < position.viewportDimension
        ? FeedPlace.near
        : FeedPlace.far;
  }

  bool get _atMax => scroll.hasClients && scroll.position.pixels >= scroll.position.maxScrollExtent - 0.5;

  // Drawn first unseen, then put on its reading line - the reader never sees it jump. Where the reader is, is not known
  // until then (and a change to it once known is what tells the screen to read).
  void _placeAfterFrame() {
    _placing = true;
    place.value = FeedPlace.far;
    notifyListeners();
    WidgetsBinding.instance.addPostFrameCallback((_) => _place());
  }

  void _place() {
    if (_disposed) return;
    if (scroll.hasClients) {
      final position = scroll.position;
      final reading = position.viewportDimension * (1 - _readingLine);
      if (_anchorKey != null && reading < position.maxScrollExtent) {
        position.jumpTo(reading);
      } else {
        // All of it fits below the reading line: it is the end already.
        _anchorKey = null;
        position.jumpTo(0);
      }
    }
    _placing = false;
    notifyListeners();
    WidgetsBinding.instance.addPostFrameCallback((_) => measure());
  }

  void _toEndAfterFrame() => WidgetsBinding.instance.addPostFrameCallback((_) => unawaited(toEnd()));

  void _mark(int? number) {
    highlighted = number;
    _unmark?.cancel();
    if (number == null) return;
    _unmark = Timer(_markFor, () {
      highlighted = null;
      if (!_disposed) notifyListeners();
    });
  }

  @override
  void dispose() {
    _disposed = true;
    _unmark?.cancel();
    scroll.dispose();
    place.dispose();
    super.dispose();
  }
}

/// A feed of messages (DESIGN.md "Chat"): day lines, the "New" line, runs by one writer, the cells; at the top the start
/// of the conversation - or a thread's own message with its count of replies -, a small wheel while older ones load.
/// Older messages are asked for as the reader nears the top, newer ones (when it opened at an older message) near the
/// bottom. A long press opens the message's sheet - the reactions offered and the menu's actions, the same ones a screen
/// reader gets. One feed for a conversation, a thread and a meeting's chat.
class MessageFeed extends StatefulWidget {
  const MessageFeed({
    super.key,
    required this.controller,
    required this.menu,
    this.start = C.startOfConversation,
    this.onOlder,
    this.onNewer,
    this.onReact,
    this.onThread,
    this.onResend,
    this.freshLinks,
  });

  final FeedController controller;
  final MessageMenu menu;

  /// What the top says when nothing is older ("This is the start of #hr-team.").
  final String start;
  final VoidCallback? onOlder;
  final VoidCallback? onNewer;
  final void Function(ChatMessageDto message, String emoji)? onReact;

  /// Opens a message's thread (null: no "N replies" links - a thread itself).
  final ValueChanged<ChatMessageDto>? onThread;
  final ValueChanged<PendingMessage>? onResend;
  final Future<ChatMessageDto?> Function(ChatMessageDto message)? freshLinks;

  @override
  State<MessageFeed> createState() => _MessageFeedState();
}

class _MessageFeedState extends State<MessageFeed> {
  static const _forward = ValueKey('forward');
  static const _top = ValueKey('top');
  static const _runGap = Duration(minutes: 5);

  FeedController get _feed => widget.controller;

  @override
  void initState() {
    super.initState();
    _feed.addListener(_changed);
  }

  @override
  void didUpdateWidget(MessageFeed oldWidget) {
    super.didUpdateWidget(oldWidget);
    if (oldWidget.controller != widget.controller) {
      oldWidget.controller.removeListener(_changed);
      widget.controller.addListener(_changed);
    }
  }

  @override
  void dispose() {
    _feed.removeListener(_changed);
    super.dispose();
  }

  void _changed() => setState(() {});

  // Near an end that has more: it is asked for (once until the answer).
  void _edges(ScrollMetrics metrics) {
    _feed.measure();
    if (_feed.hasOlder &&
        !_feed.loadingOlder &&
        widget.onOlder != null &&
        metrics.pixels <= metrics.minScrollExtent + metrics.viewportDimension) {
      _feed.loadingOlder = true;
      widget.onOlder!();
    }
    if (_feed.hasNewer &&
        !_feed.loadingNewer &&
        widget.onNewer != null &&
        metrics.pixels >= metrics.maxScrollExtent - metrics.viewportDimension) {
      _feed.loadingNewer = true;
      widget.onNewer!();
    }
  }

  bool _scrolled(ScrollNotification notification) {
    if (notification.depth != 0) return false;
    _edges(notification.metrics);
    if (notification is ScrollEndNotification) _feed.settle();
    return false;
  }

  bool _canReact(ChatMessageDto message) => widget.menu.canWrite && widget.onReact != null && !message.isDeleted;

  void _openSheet(ChatMessageDto message) {
    final actions = widget.menu.of(context, message);
    final react = _canReact(message);
    if (actions.isEmpty && !react) return;
    unawaited(
      showMessageSheet(
        context,
        message: message,
        actions: actions,
        reactions: react ? ChatHub.of(context).reactions : const [],
        onReact: react ? (emoji) => widget.onReact!(message, emoji) : null,
      ),
    );
  }

  void _pendingSheet(PendingMessage pending) => unawaited(
    showModalBottomSheet<void>(
      context: context,
      builder: (sheet) => SafeArea(
        child: Column(
          mainAxisSize: MainAxisSize.min,
          children: [
            if (widget.onResend != null)
              ListTile(
                leading: const Icon(Icons.refresh_rounded, color: BpmTokens.textMuted),
                title: const Text(C.retry),
                onTap: () {
                  Navigator.of(sheet).pop();
                  widget.onResend!(pending);
                },
              ),
            ListTile(
              leading: const Icon(Icons.delete_outline_rounded, color: BpmTokens.errorInk),
              title: Text(C.deleteDraft, style: Theme.of(sheet).textTheme.titleSmall?.copyWith(color: BpmTokens.errorInk)),
              onTap: () {
                Navigator.of(sheet).pop();
                _feed.discard(pending);
              },
            ),
          ],
        ),
      ),
    ),
  );

  @override
  Widget build(BuildContext context) {
    final anchor = _feed.anchor;
    final length = _feed.length;
    return Opacity(
      opacity: _feed.placing ? 0 : 1,
      child: NotificationListener<ScrollMetricsNotification>(
        onNotification: (notification) {
          if (notification.depth == 0) _edges(notification.metrics);
          return false;
        },
        child: NotificationListener<ScrollNotification>(
          onNotification: _scrolled,
          child: CustomScrollView(
            controller: _feed.scroll,
            center: _forward,
            anchor: 1,
            // One screen below the anchor is laid out, so the reading line is placed on what is really there.
            scrollCacheExtent: const ScrollCacheExtent.viewport(1),
            keyboardDismissBehavior: ScrollViewKeyboardDismissBehavior.onDrag,
            slivers: [
              SliverList.builder(
                itemCount: anchor + 1,
                itemBuilder: (context, i) => i == anchor ? _beginning(context) : _entry(context, anchor - 1 - i),
                findChildIndexCallback: (key) {
                  if (key == _top) return anchor;
                  final at = key is ValueKey<String> ? _feed.indexOfKey(key.value) : -1;
                  return at >= 0 && at < anchor ? anchor - 1 - at : null;
                },
              ),
              SliverList.builder(
                key: _forward,
                itemCount: length - anchor,
                itemBuilder: (context, i) => _entry(context, anchor + i),
                findChildIndexCallback: (key) {
                  final at = key is ValueKey<String> ? _feed.indexOfKey(key.value) : -1;
                  return at >= anchor ? at - anchor : null;
                },
              ),
            ],
          ),
        ),
      ),
    );
  }

  // The top: a thread's own message with its count of replies, or the start of the conversation; a wheel while older
  // ones come.
  Widget _beginning(BuildContext context) {
    final head = _feed.head;
    final text = Theme.of(context).textTheme;
    const wheel = Padding(
      padding: EdgeInsets.all(BpmTokens.md),
      child: Center(child: SizedBox.square(dimension: 20, child: CircularProgressIndicator(strokeWidth: 2))),
    );
    return KeyedSubtree(
      key: _top,
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.stretch,
        children: [
          if (head != null) ...[
            _cell(context, head, startsGroup: true),
            _RepliesLine(count: head.replyCount),
            if (_feed.hasOlder) ...[wheel, Text(C.olderReplies, textAlign: TextAlign.center, style: text.bodySmall)],
          ] else if (_feed.hasOlder)
            wheel
          else
            Padding(
              padding: const EdgeInsets.fromLTRB(BpmTokens.edgeThread, BpmTokens.xl, BpmTokens.edgeThread, BpmTokens.sm),
              child: Text(widget.start, style: text.bodyMedium?.copyWith(color: BpmTokens.textMuted)),
            ),
        ],
      ),
    );
  }

  Widget _entry(BuildContext context, int index) {
    final message = _feed.at(index);
    final pending = _feed.pendingAt(index);
    final previous = index > 0 ? _feed.at(index - 1) : null;
    final newDay = previous == null || !_sameDay(previous.createdAt, message.createdAt);
    final isNew = pending == null && message.number == _feed.newLineAt;
    final startsRun =
        previous == null ||
        newDay ||
        isNew ||
        previous.authorId != message.authorId ||
        previous.meeting != null ||
        message.meeting != null ||
        message.createdAt.difference(previous.createdAt) > _runGap;
    return KeyedSubtree(
      key: ValueKey(_feed.keyAt(index)),
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.stretch,
        children: [
          if (newDay) DaySeparator(message.createdAt),
          if (isNew) const NewLine(),
          if (_feed.isDraftAt(index))
            MessageCell(message: message, startsGroup: startsRun)
          else if (pending == null)
            _cell(context, message, startsGroup: startsRun)
          else
            MessageCell(
              message: pending.shown,
              startsGroup: startsRun,
              onLongPress: pending.failed ? () => _pendingSheet(pending) : null,
              footer: _PendingState(pending: pending, onResend: widget.onResend),
            ),
        ],
      ),
    );
  }

  Widget _cell(BuildContext context, ChatMessageDto message, {required bool startsGroup}) {
    final react = _canReact(message);
    return MessageCell(
      message: message,
      startsGroup: startsGroup,
      highlighted: message.number == _feed.highlighted,
      actions: [
        if (react) MessageAction(C.react, Icons.add_reaction_outlined, () => _openSheet(message)),
        ...widget.menu.of(context, message),
      ],
      onLongPress: message.isDeleted ? null : () => _openSheet(message),
      onReact: react ? (emoji) => widget.onReact!(message, emoji) : null,
      onAddReaction: react ? () => _openSheet(message) : null,
      onReplies: widget.onThread == null || message.id == _feed.head?.id ? null : () => widget.onThread!(message),
      freshLinks: widget.freshLinks == null ? null : () => widget.freshLinks!(message),
    );
  }

  static bool _sameDay(DateTime a, DateTime b) {
    final x = a.toLocal();
    final y = b.toLocal();
    return x.year == y.year && x.month == y.month && x.day == y.day;
  }
}

/// A hairline with "2 replies" under a thread's own message.
class _RepliesLine extends StatelessWidget {
  const _RepliesLine({required this.count});
  final int count;

  @override
  Widget build(BuildContext context) => Padding(
    padding: const EdgeInsets.symmetric(horizontal: BpmTokens.edgeThread, vertical: BpmTokens.sm),
    child: Row(
      children: [
        Text(count == 0 ? C.noReplies : C.replies(count), style: Theme.of(context).textTheme.labelMedium),
        const SizedBox(width: BpmTokens.sm),
        const Expanded(child: Divider()),
      ],
    ),
  );
}

/// Under a message being sent: "Sending…", or "Not sent · Retry" with the server's reason.
class _PendingState extends StatelessWidget {
  const _PendingState({required this.pending, this.onResend});
  final PendingMessage pending;
  final ValueChanged<PendingMessage>? onResend;

  @override
  Widget build(BuildContext context) {
    final text = Theme.of(context).textTheme;
    if (!pending.failed) {
      return Padding(
        padding: const EdgeInsets.only(top: BpmTokens.xs),
        child: Row(
          children: [
            const Icon(Icons.schedule_rounded, size: 16, color: BpmTokens.textMuted),
            const SizedBox(width: BpmTokens.xs),
            Text(C.sending, style: text.labelMedium),
          ],
        ),
      );
    }
    final ink = text.labelMedium?.copyWith(color: BpmTokens.errorInk);
    return Column(
      crossAxisAlignment: CrossAxisAlignment.start,
      children: [
        Row(
          children: [
            const Icon(Icons.error_outline_rounded, size: 16, color: BpmTokens.errorInk),
            const SizedBox(width: BpmTokens.xs),
            Text('${C.notSent} · ', style: ink),
            if (onResend != null)
              TextButton(
                onPressed: () => onResend!(pending),
                style: TextButton.styleFrom(padding: EdgeInsets.zero, minimumSize: const Size(BpmTokens.touch, BpmTokens.touch)),
                child: Text(C.retry, style: text.labelMedium?.copyWith(color: BpmTokens.link)),
              ),
          ],
        ),
        Text(pending.error!, style: text.bodySmall?.copyWith(color: BpmTokens.errorInk)),
      ],
    );
  }
}
