import 'dart:async';

import 'package:flutter/material.dart';

import '../api/api_client.dart';
import '../api/models.g.dart';
import '../app_services.dart';
import '../l10n/strings.dart';
import '../prefs.dart';
import '../shell/navigation.dart';
import '../ui/ui.dart';
import 'browse_screen.dart';
import 'chat_api.dart';
import 'chat_hub.dart';
import 'chat_look.dart';
import 'chat_parts.dart';
import 'chat_strings.dart';
import 'conversation_rows.dart';
import 'hits_screen.dart';
import 'jump_to_screen.dart';
import 'new_channel_screen.dart';
import 'new_message_screen.dart';
import 'person_sheet.dart';

/// Chat, the tab's root (EXPERIENCE.md §9 "Conversation list"; Sally, 2026-10-31, as on the web): one search field with
/// Mentions and its unread count beside it; the assistant (its conversation once it exists, on or off; before that while it
/// is on); then the folding sections -
/// Channels ("+": create or browse), Direct messages ("+": a conversation with several people; the latest first, who with
/// their status, when and the last message) and People (everyone else in the company, online first; a tap opens the
/// conversation). No hints in an empty section. Counts, order and names are the server's (GET api/Chat); live news fetch it
/// again, a few at a time, and only while the list is on screen. A long press on a conversation: Mute, Mark as read, Leave.
class ChatListScreen extends StatefulWidget {
  const ChatListScreen({super.key});

  @override
  State<ChatListScreen> createState() => _ChatListScreenState();
}

enum _RowChoice { mute, read, leave }

class _ChatListScreenState extends State<ChatListScreen> {
  late AppServices _services;
  late ChatHub _hub;
  final _news = <StreamSubscription<dynamic>>[];
  ChatDto? _chat;
  ApiException? _error;
  Set<String> _folded = const {};
  Timer? _soon;
  bool _started = false;
  bool _current = true;
  bool _stale = false;
  String? _opening;

  static const _changes = [
    'message.added',
    'message.changed',
    'channel.changed',
    'channel.read',
    'mentioned',
    'notify',
    'assistant.switched', // its row comes, goes, or shows it is off
  ];

  // A row's text starts after its padding and avatar: the hairline between rows starts there too.
  static const _textStart = BpmTokens.md + ChatLook.rowAvatar + BpmTokens.md;
  static const _assistant = 'assistant';

  @override
  void didChangeDependencies() {
    super.didChangeDependencies();
    if (!_started) {
      _started = true;
      _services = AppServices.of(context);
      _hub = ChatHub.of(context);
      _folded = _services.prefs.list(Prefs.chatFolded).toSet();
      for (final type in _changes) {
        _news.add(_services.realtime.on(type).listen((_) => _changed()));
      }
      _news.add(_services.realtime.reopened.listen((_) => _changed()));
      _services.navigation.tab.addListener(_backInView);
      _hub.addListener(_presenceChanged);
      // The tabs are all built at start: the list is fetched the first time it shows.
      _stale = true;
    }
    // A conversation over it closed: news missed meanwhile are fetched now.
    _current = ModalRoute.isCurrentOf(context) ?? true;
    _backInView();
  }

  @override
  void dispose() {
    _soon?.cancel();
    for (final subscription in _news) {
      unawaited(subscription.cancel());
    }
    _services.navigation.tab.removeListener(_backInView);
    _hub.removeListener(_presenceChanged);
    super.dispose();
  }

  bool get _visible => mounted && _current && _services.navigation.tab.value == AppTab.chat;

  // News while the list is covered (a conversation over it, another tab) are fetched once it shows again.
  void _changed() {
    if (_visible) {
      _loadSoon();
    } else {
      _stale = true;
    }
  }

  void _backInView() {
    if (!_stale || !_visible) return;
    if (_chat == null) {
      _stale = false;
      unawaited(_load());
    } else {
      _loadSoon();
    }
  }

  void _presenceChanged() {
    if (mounted) setState(() {});
  }

  void _loadSoon() {
    _stale = false;
    _soon?.cancel();
    _soon = Timer(const Duration(milliseconds: 300), () => unawaited(_load()));
  }

  Future<void> _load({bool loud = false}) async {
    try {
      final chat = await _hub.api.chat();
      if (mounted) _take(chat);
    } on ApiException catch (e) {
      if (!mounted) return;
      if (_chat == null) {
        setState(() => _error = e);
      } else if (loud) {
        showSnack(context, e.message, tone: Tone.danger);
      }
    }
  }

  void _take(ChatDto chat) {
    _hub.take(chat);
    setState(() {
      _chat = chat;
      _error = null;
    });
  }

  void _fold(String section) {
    setState(() => _folded = _folded.contains(section) ? ({..._folded}..remove(section)) : {..._folded, section});
    unawaited(_services.prefs.set(Prefs.chatFolded, _folded.toList()));
  }

  void _push(Widget screen) => unawaited(Navigator.of(context).push(MaterialPageRoute<void>(builder: (_) => screen)));

  void _jumpTo() {
    final chat = _chat;
    if (chat != null) _push(JumpToScreen(chat: chat));
  }

  Future<void> _openPerson(String personId) async {
    setState(() => _opening = personId);
    final id = await directWith(context, personId);
    if (!mounted) return;
    setState(() => _opening = null);
    if (id != null) _services.navigation.openConversation(id);
  }

  Future<void> _openAssistant() async {
    if (_opening != null) return;
    setState(() => _opening = _assistant);
    final id = await assistantConversation(context);
    if (!mounted) return;
    setState(() => _opening = null);
    if (id != null) _services.navigation.openConversation(id);
  }

  Future<void> _rowMenu(ChatChannelItemDto item) async {
    final choice = await showModalBottomSheet<_RowChoice>(
      context: context,
      builder: (sheet) {
        final text = Theme.of(sheet).textTheme;
        return SafeArea(
          child: Column(
            mainAxisSize: MainAxisSize.min,
            children: [
              ListTile(
                leading: Icon(
                  item.isMuted ? Icons.notifications_active_outlined : Icons.notifications_off_outlined,
                  color: BpmTokens.textMuted,
                ),
                title: Text(item.isMuted ? C.unmute : C.mute),
                onTap: () => Navigator.of(sheet).pop(_RowChoice.mute),
              ),
              if (item.unread > 0 || item.mentions > 0)
                ListTile(
                  leading: const Icon(Icons.done_all_rounded, color: BpmTokens.textMuted),
                  title: const Text(C.markRead),
                  onTap: () => Navigator.of(sheet).pop(_RowChoice.read),
                ),
              if (item.kind == 'Public')
                ListTile(
                  leading: const Icon(Icons.logout_rounded, color: BpmTokens.errorInk),
                  title: Text(C.leaveChannel, style: text.titleSmall?.copyWith(color: BpmTokens.errorInk)),
                  onTap: () => Navigator.of(sheet).pop(_RowChoice.leave),
                ),
            ],
          ),
        );
      },
    );
    if (choice == null || !mounted) return;
    try {
      switch (choice) {
        case _RowChoice.mute:
          _take(await _hub.api.mute(item.id, muted: !item.isMuted));
        case _RowChoice.read:
          final row = await _hub.api.read(item.id, ChatApi.everything);
          unawaited(_services.push.clearThread('channel:${item.id}'));
          final chat = _chat;
          if (mounted && chat != null) {
            setState(() {
              chat.channels = [for (final i in chat.channels) i.id == row.id ? row : i];
              chat.directs = [for (final i in chat.directs) i.id == row.id ? row : i];
              if (chat.assistant?.id == row.id) chat.assistant = row;
            });
          }
        case _RowChoice.leave:
          _take(await _hub.api.leave(item.id));
      }
    } on ApiException catch (e) {
      if (mounted) showSnack(context, e.message, tone: Tone.danger);
    }
  }

  @override
  Widget build(BuildContext context) => Scaffold(appBar: const RootBar(title: S.chat), body: _body());

  Widget _body() {
    final chat = _chat;
    if (chat == null) {
      final error = _error;
      if (error == null) return const SkeletonList();
      return ErrorState(
        error.message,
        onRetry: () {
          setState(() => _error = null);
          unawaited(_load());
        },
      );
    }
    final assistant = chat.assistant;
    return RefreshIndicator(
      onRefresh: () => _load(loud: true),
      child: CustomScrollView(
        physics: const AlwaysScrollableScrollPhysics(),
        slivers: [
          SliverToBoxAdapter(
            child: _SearchRow(onSearch: _jumpTo, mentions: chat.unreadMentions, onMentions: () => _push(const MentionsScreen())),
          ),
          if (assistant != null)
            SliverPadding(
              padding: const EdgeInsets.fromLTRB(BpmTokens.edge, BpmTokens.sm, BpmTokens.edge, 0),
              sliver: DecoratedSliver(
                decoration: _card,
                sliver: SliverToBoxAdapter(
                  child: ConversationRow(
                    item: assistant,
                    presence: _hub.presenceOf(assistant.personId), // a dot while it is on, none while it is off
                    onTap: () => unawaited(_openAssistant()),
                    // Before its first opening it has no row of its own to change.
                    onLongPress: assistant.lastText.isEmpty ? null : () => unawaited(_rowMenu(assistant)),
                  ),
                ),
              ),
            ),
          ..._section(
            'channels',
            C.channels,
            chat.channels,
            trailing: _AddChannel(onCreate: () => _push(const NewChannelScreen()), onBrowse: () => _push(const BrowseScreen())),
            row: _conversation,
          ),
          ..._section(
            'directs',
            C.directMessages,
            chat.directs,
            trailing: IconButton(
              tooltip: C.addDirect,
              onPressed: () => _push(const NewMessageScreen()),
              icon: const Icon(Icons.add_rounded, color: BpmTokens.textMuted),
            ),
            row: _conversation,
          ),
          if (chat.people.isNotEmpty)
            ..._section(
              'people',
              C.people,
              chat.people,
              row: (person) => PersonRow(
                person: person,
                presence: _hub.presenceOf(person.id),
                busy: _opening == person.id,
                onTap: _opening == null ? () => unawaited(_openPerson(person.id)) : null,
              ),
            ),
          const SliverToBoxAdapter(child: SizedBox(height: BpmTokens.xl)),
        ],
      ),
    );
  }

  static final _card = BoxDecoration(
    color: BpmTokens.surface,
    borderRadius: BorderRadius.circular(BpmTokens.radiusCard),
    border: Border.all(color: BpmTokens.hairline),
    boxShadow: BpmTokens.cardShadow,
  );

  Widget _conversation(ChatChannelItemDto item) => ConversationRow(
    item: item,
    presence: item.personId == null ? null : _hub.presenceOf(item.personId),
    onTap: () => _services.navigation.openConversation(item.id),
    onLongPress: () => unawaited(_rowMenu(item)),
  );

  List<Widget> _section<T>(String key, String title, List<T> items, {required Widget Function(T) row, Widget? trailing}) {
    final folded = _folded.contains(key);
    return [
      SliverToBoxAdapter(
        child: SectionHeader(
          title: title,
          folded: folded,
          onToggle: () => _fold(key),
          trailing: trailing,
          foldLabel: C.fold(title),
          unfoldLabel: C.unfold(title),
        ),
      ),
      if (!folded && items.isNotEmpty)
        SliverPadding(
          padding: const EdgeInsets.symmetric(horizontal: BpmTokens.edge),
          sliver: DecoratedSliver(
            decoration: _card,
            sliver: SliverList.separated(
              itemCount: items.length,
              itemBuilder: (context, i) => row(items[i]),
              separatorBuilder: (_, _) => const Divider(indent: _textStart),
            ),
          ),
        ),
    ];
  }
}

/// The chat's one search - a field to the eye, a tap opens it - and Mentions beside it, with how many unread messages
/// mention the reader on its corner.
class _SearchRow extends StatelessWidget {
  const _SearchRow({required this.onSearch, required this.mentions, required this.onMentions});
  final VoidCallback onSearch;
  final int mentions;
  final VoidCallback onMentions;

  @override
  Widget build(BuildContext context) => Padding(
    padding: const EdgeInsets.fromLTRB(BpmTokens.edge, BpmTokens.md, BpmTokens.edge, 0),
    child: Row(
      children: [
        Expanded(
          child: Semantics(
            button: true,
            label: C.searchLabel,
            onTap: onSearch,
            excludeSemantics: true,
            child: Material(
              color: BpmTokens.fill,
              borderRadius: BorderRadius.circular(BpmTokens.radiusCard),
              child: InkWell(
                onTap: onSearch,
                borderRadius: BorderRadius.circular(BpmTokens.radiusCard),
                child: SizedBox(
                  height: BpmTokens.touch,
                  child: Padding(
                    padding: const EdgeInsets.symmetric(horizontal: BpmTokens.md),
                    child: Row(
                      children: [
                        const Icon(Icons.search_rounded, size: 20, color: BpmTokens.textMuted),
                        const SizedBox(width: BpmTokens.sm),
                        Text(C.search, style: Theme.of(context).textTheme.bodyMedium?.copyWith(color: BpmTokens.textMuted)),
                      ],
                    ),
                  ),
                ),
              ),
            ),
          ),
        ),
        const SizedBox(width: BpmTokens.sm),
        Semantics(
          button: true,
          label: mentions > 0 ? '${C.mentions}, ${C.unreadMentions(mentions)}' : C.mentions,
          onTap: onMentions,
          excludeSemantics: true,
          child: Stack(
            clipBehavior: Clip.none,
            children: [
              SizedBox.square(
                dimension: BpmTokens.touch,
                child: BpmCard(
                  padding: EdgeInsets.zero,
                  onTap: onMentions,
                  child: const Center(child: Icon(Icons.alternate_email_rounded, size: 20, color: BpmTokens.textMuted)),
                ),
              ),
              if (mentions > 0)
                Positioned(top: -BpmTokens.xs, right: -BpmTokens.xs, child: IgnorePointer(child: ChatCount('$mentions', mention: true))),
            ],
          ),
        ),
      ],
    ),
  );
}

/// The Channels section's "+": Create a channel, Browse channels.
class _AddChannel extends StatelessWidget {
  const _AddChannel({required this.onCreate, required this.onBrowse});
  final VoidCallback onCreate;
  final VoidCallback onBrowse;

  @override
  Widget build(BuildContext context) => PopupMenuButton<bool>(
    tooltip: C.addChannel,
    icon: const Icon(Icons.add_rounded, color: BpmTokens.textMuted),
    onSelected: (create) => create ? onCreate() : onBrowse(),
    itemBuilder: (_) => const [
      PopupMenuItem(value: true, child: Text(C.createChannel)),
      PopupMenuItem(value: false, child: Text(C.browseChannels)),
    ],
  );
}
