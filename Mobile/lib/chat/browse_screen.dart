import 'dart:async';

import 'package:flutter/material.dart';

import '../api/api_client.dart';
import '../api/models.g.dart';
import '../ui/ui.dart';
import 'chat_hub.dart';
import 'chat_look.dart';
import 'chat_parts.dart';
import 'chat_strings.dart';
import 'conversation_screen.dart';

/// Browse channels (EXPERIENCE.md §9): every public channel - its name, topic and members, "Joined" or Join. A tap opens
/// it (a public channel can be read before joining; writing joins it).
class BrowseScreen extends StatefulWidget {
  const BrowseScreen({super.key});

  @override
  State<BrowseScreen> createState() => _BrowseScreenState();
}

class _BrowseScreenState extends State<BrowseScreen> {
  final _words = TextEditingController();
  ChatBrowseDto? _browse;
  ApiException? _error;
  String? _joining;
  bool _asked = false;

  @override
  void didChangeDependencies() {
    super.didChangeDependencies();
    if (_asked) return;
    _asked = true;
    _words.addListener(() => setState(() {}));
    unawaited(_load());
  }

  @override
  void dispose() {
    _words.dispose();
    super.dispose();
  }

  Future<void> _load({bool loud = false}) async {
    try {
      final browse = await ChatHub.of(context).api.browse();
      if (mounted) {
        setState(() {
          _browse = browse;
          _error = null;
        });
      }
    } on ApiException catch (e) {
      if (!mounted) return;
      if (_browse == null) {
        setState(() => _error = e);
      } else if (loud) {
        showSnack(context, e.message, tone: Tone.danger);
      }
    }
  }

  void _open(String channelId) =>
      unawaited(Navigator.of(context).pushReplacement(MaterialPageRoute<void>(builder: (_) => ConversationScreen(channelId: channelId))));

  Future<void> _join(ChatBrowseChannelDto channel) async {
    setState(() => _joining = channel.id);
    try {
      await ChatHub.of(context).api.join(channel.id);
      if (mounted) _open(channel.id);
    } on ApiException catch (e) {
      if (mounted) showSnack(context, e.message, tone: Tone.danger);
    } finally {
      if (mounted) setState(() => _joining = null);
    }
  }

  @override
  Widget build(BuildContext context) {
    final browse = _browse;
    final error = _error;
    return Scaffold(
      appBar: const PushedBar(title: C.browseChannels),
      body: Column(
        children: [
          Padding(
            padding: const EdgeInsets.all(BpmTokens.edge),
            child: ChatSearchField(controller: _words, hint: C.findChannels),
          ),
          Expanded(
            child: browse == null
                ? (error == null
                      ? const SkeletonList()
                      : ErrorState(
                          error.message,
                          onRetry: () {
                            setState(() => _error = null);
                            unawaited(_load());
                          },
                        ))
                : _list(browse.channels),
          ),
        ],
      ),
    );
  }

  Widget _list(List<ChatBrowseChannelDto> all) {
    final words = searchFold(_words.text.trim()).split(RegExp(r'\s+')).where((w) => w.isNotEmpty).toList();
    final channels = all.where((c) => words.every(searchFold('${c.name} ${c.topic}').contains)).toList();
    return RefreshIndicator(
      onRefresh: () => _load(loud: true),
      child: channels.isEmpty
          ? ListView(
              physics: const AlwaysScrollableScrollPhysics(),
              children: [EmptyState(words.isEmpty ? C.noBrowse : C.nothingFound(_words.text.trim()))],
            )
          : ListView.separated(
              physics: const AlwaysScrollableScrollPhysics(),
              itemCount: channels.length,
              separatorBuilder: (_, _) => const Divider(indent: BpmTokens.edge),
              itemBuilder: (context, i) => _ChannelRow(
                channel: channels[i],
                joining: _joining == channels[i].id,
                onOpen: () => _open(channels[i].id),
                onJoin: _joining == null ? () => unawaited(_join(channels[i])) : null,
              ),
            ),
    );
  }
}

class _ChannelRow extends StatelessWidget {
  const _ChannelRow({required this.channel, required this.joining, required this.onOpen, this.onJoin});
  final ChatBrowseChannelDto channel;
  final bool joining;
  final VoidCallback onOpen;
  final VoidCallback? onJoin;

  @override
  Widget build(BuildContext context) {
    final text = Theme.of(context).textTheme;
    final line = [C.members(channel.memberCount), if (channel.isArchived) C.archived].join(' · ');
    return Material(
      type: MaterialType.transparency,
      child: InkWell(
        onTap: onOpen,
        child: Padding(
          padding: const EdgeInsets.symmetric(horizontal: BpmTokens.edge, vertical: BpmTokens.sm),
          child: Row(
            children: [
              const EntityAvatar(icon: EntityIcons.channel, size: ChatLook.rowAvatar, neutral: true),
              const SizedBox(width: BpmTokens.md),
              Expanded(
                child: Column(
                  crossAxisAlignment: CrossAxisAlignment.start,
                  children: [
                    Text(channelLabel('Public', channel.name), maxLines: 1, overflow: TextOverflow.ellipsis, style: text.titleSmall),
                    if (channel.topic.isNotEmpty) Text(channel.topic, maxLines: 1, overflow: TextOverflow.ellipsis, style: text.bodySmall),
                    Text(line, style: text.bodySmall),
                  ],
                ),
              ),
              const SizedBox(width: BpmTokens.sm),
              if (channel.isJoined)
                const ToneChip(label: C.joined, icon: Icons.check_rounded, tone: Tone.success)
              else if (!channel.isArchived)
                OutlinedButton(
                  style: OutlinedButton.styleFrom(minimumSize: ChatLook.compactButton, tapTargetSize: MaterialTapTargetSize.padded),
                  onPressed: onJoin,
                  child: joining
                      ? const SizedBox.square(dimension: 18, child: CircularProgressIndicator(strokeWidth: 2))
                      : const Text(C.join),
                ),
            ],
          ),
        ),
      ),
    );
  }
}
