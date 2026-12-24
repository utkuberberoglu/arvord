import 'dart:async';

import 'package:flutter/material.dart';

import '../api/api_client.dart';
import '../api/models.g.dart';
import '../app_services.dart';
import '../ui/ui.dart';
import 'chat_hub.dart';
import 'chat_parts.dart';
import 'chat_strings.dart';
import 'message_cell.dart';

/// Opens a message found (a mention, a search hit) in its conversation: the main flow around it - for a reply, around
/// its thread's message - and a reply's thread over it, the reply marked.
void openHit(BuildContext context, ChatHitDto hit) {
  final message = hit.message;
  AppServices.of(
    context,
  ).navigation.openConversation(hit.channelId, around: hit.openAt, messageId: message?.parentId == null ? null : message!.id);
}

/// A message found and where it is (EXPERIENCE.md §9 "Mentions, Search, Pinned"): the conversation's name ("in a
/// thread" for a reply), then the message as the conversation shows it - the searched words bold. A tap opens it.
class HitTile extends StatelessWidget {
  const HitTile({super.key, required this.hit, required this.onTap, this.found = const [], this.showWhere = true});
  final ChatHitDto hit;
  final VoidCallback onTap;
  final List<String> found;

  /// Pinned messages are all of one conversation: no name over each.
  final bool showWhere;

  @override
  Widget build(BuildContext context) {
    final message = hit.message;
    if (message == null) return const SizedBox.shrink();
    final text = Theme.of(context).textTheme;
    final reply = message.parentId != null;
    final where = showWhere ? (reply ? '${hit.channelName} · ${C.inThread}' : hit.channelName) : (reply ? C.threadReply : '');
    return Material(
      type: MaterialType.transparency,
      child: InkWell(
        onTap: onTap,
        child: Padding(
          padding: const EdgeInsets.symmetric(vertical: BpmTokens.sm),
          child: Column(
            crossAxisAlignment: CrossAxisAlignment.stretch,
            children: [
              if (where.isNotEmpty)
                Padding(
                  padding: const EdgeInsets.symmetric(horizontal: BpmTokens.edgeThread),
                  child: Row(
                    children: [
                      if (showWhere) ...[
                        Icon(_iconOf(hit.channelKind), size: 16, color: BpmTokens.textMuted),
                        const SizedBox(width: BpmTokens.xs),
                      ],
                      Flexible(
                        child: Text(where, maxLines: 1, overflow: TextOverflow.ellipsis, style: text.labelMedium),
                      ),
                    ],
                  ),
                ),
              MessageCell(message: message, found: found),
            ],
          ),
        ),
      ),
    );
  }

  static IconData _iconOf(String kind) => switch (kind) {
    'Direct' => Icons.person_outline_rounded,
    'Assistant' => Icons.auto_awesome_outlined,
    'Private' => EntityIcons.privateChannel,
    _ => EntityIcons.channel,
  };
}

/// One list of hits: pull to refresh, the sentence when there are none, each hit a tap away.
class _Hits extends StatelessWidget {
  const _Hits({required this.hits, required this.none, required this.onRefresh, required this.onTap, this.showWhere = true});
  final List<ChatHitDto> hits;
  final String none;
  final Future<void> Function() onRefresh;
  final ValueChanged<ChatHitDto> onTap;
  final bool showWhere;

  @override
  Widget build(BuildContext context) => RefreshIndicator(
    onRefresh: onRefresh,
    child: hits.isEmpty
        ? ListView(physics: const AlwaysScrollableScrollPhysics(), children: [EmptyState(none)])
        : ListView.separated(
            physics: const AlwaysScrollableScrollPhysics(),
            itemCount: hits.length,
            separatorBuilder: (_, _) => const Divider(),
            itemBuilder: (context, i) => HitTile(hit: hits[i], showWhere: showWhere, onTap: () => onTap(hits[i])),
          ),
  );
}

/// Loads a list of hits on open, again on pull and on the news that change it.
mixin _HitsLoad<W extends StatefulWidget> on State<W> {
  ChatHitsDto? hits;
  ApiException? error;
  late ChatHub hub;
  final _news = <StreamSubscription<dynamic>>[];
  bool _started = false;

  Future<ChatHitsDto> fetch();

  /// The news that bring new hits.
  List<String> get news => const [];

  @override
  void didChangeDependencies() {
    super.didChangeDependencies();
    if (_started) return;
    _started = true;
    hub = ChatHub.of(context);
    final realtime = AppServices.of(context).realtime;
    for (final type in news) {
      _news.add(realtime.on(type).listen((_) => unawaited(load())));
    }
    _news.add(realtime.reopened.listen((_) => unawaited(load())));
    unawaited(load());
  }

  @override
  void dispose() {
    for (final subscription in _news) {
      unawaited(subscription.cancel());
    }
    super.dispose();
  }

  Future<void> load({bool loud = false}) async {
    try {
      final found = await fetch();
      if (mounted) {
        setState(() {
          hits = found;
          error = null;
        });
      }
    } on ApiException catch (e) {
      if (!mounted) return;
      if (hits == null) {
        setState(() => error = e);
      } else if (loud) {
        showSnack(context, e.message, tone: Tone.danger);
      }
    }
  }

  Widget loaded(Widget Function(ChatHitsDto hits) build) {
    final shown = hits;
    if (shown != null) return build(shown);
    final failed = error;
    if (failed == null) return const SkeletonList();
    return ErrorState(
      failed.message,
      onRetry: () {
        setState(() => error = null);
        unawaited(load());
      },
    );
  }
}

/// Mentions: the messages that mention the person, the latest first, each with its conversation; a new mention (live)
/// comes in.
class MentionsScreen extends StatefulWidget {
  const MentionsScreen({super.key});

  @override
  State<MentionsScreen> createState() => _MentionsScreenState();
}

class _MentionsScreenState extends State<MentionsScreen> with _HitsLoad {
  @override
  List<String> get news => const ['mentioned'];

  @override
  Future<ChatHitsDto> fetch() => hub.api.mentions();

  @override
  Widget build(BuildContext context) => Scaffold(
    appBar: const PushedBar(title: C.mentions),
    body: loaded(
      (found) => _Hits(hits: found.hits, none: C.nobodyMentioned, onRefresh: () => load(loud: true), onTap: (hit) => openHit(context, hit)),
    ),
  );
}

/// A conversation's pinned messages, the latest pinned first; choosing one goes back to the conversation with it.
class PinnedScreen extends StatefulWidget {
  const PinnedScreen({super.key, required this.channelId, required this.label});
  final String channelId;
  final String label;

  @override
  State<PinnedScreen> createState() => _PinnedScreenState();
}

class _PinnedScreenState extends State<PinnedScreen> with _HitsLoad {
  @override
  List<String> get news => const ['message.changed'];

  @override
  Future<ChatHitsDto> fetch() => hub.api.pinned(widget.channelId);

  @override
  Widget build(BuildContext context) => Scaffold(
    appBar: PushedBar(title: C.pinnedMessages, subtitle: widget.label),
    body: loaded(
      (found) => _Hits(
        hits: found.hits,
        none: C.noPinned,
        showWhere: false,
        onRefresh: () => load(loud: true),
        onTap: (hit) => Navigator.of(context).pop(hit),
      ),
    ),
  );
}

/// Search messages: every word, in the conversations the person can see (the server's full-text search; when the
/// server has none it says so). The hits are grouped by conversation, the words bold. The words come from the chat's one
/// search field (Jump to): going back changes them.
class SearchScreen extends StatefulWidget {
  const SearchScreen({super.key, required this.words});
  final String words;

  @override
  State<SearchScreen> createState() => _SearchScreenState();
}

class _SearchScreenState extends State<SearchScreen> {
  ChatHitsDto? _found;
  ApiException? _error;
  bool _started = false;

  String get _searched => widget.words;

  @override
  void didChangeDependencies() {
    super.didChangeDependencies();
    if (_started) return;
    _started = true;
    unawaited(_search());
  }

  Future<void> _search() async {
    if (_error != null) setState(() => _error = null);
    try {
      final found = await ChatHub.of(context).api.search(_searched);
      if (mounted) setState(() => _found = found);
    } on ApiException catch (e) {
      if (mounted) setState(() => _error = e);
    }
  }

  @override
  Widget build(BuildContext context) => Scaffold(
    appBar: PushedBar(title: C.searchMessages, subtitle: '“$_searched”'),
    body: _results(),
  );

  Widget _results() {
    final error = _error;
    if (error != null) return ErrorState(error.message, onRetry: () => unawaited(_search()));
    final found = _found;
    if (found == null) return const SkeletonList();
    if (found.unavailable.isNotEmpty) return EmptyState(found.unavailable);
    if (found.hits.isEmpty) return EmptyState(C.noMatch(_searched));
    // Grouped by conversation, in the order the server found them.
    final groups = <String, List<ChatHitDto>>{};
    for (final hit in found.hits) {
      groups.putIfAbsent(hit.channelId, () => []).add(hit);
    }
    final words = _searched.split(RegExp(r'\s+')).where((w) => w.isNotEmpty).toList();
    return ListView(
      children: [
        for (final group in groups.values) ...[
          ListHeader(channelLabel(group.first.channelKind, group.first.channelName)),
          for (final hit in group) HitTile(hit: hit, found: words, showWhere: false, onTap: () => openHit(context, hit)),
        ],
      ],
    );
  }
}
