import 'dart:async';

import 'package:flutter/material.dart';

import '../api/api_client.dart';
import '../api/models.g.dart';
import '../app_services.dart';
import '../l10n/strings.dart';
import '../ui/ui.dart';
import 'chat_hub.dart';
import 'chat_look.dart';
import 'chat_strings.dart';
import 'conversation_screen.dart';

/// New message (EXPERIENCE.md §9): "To" with the people chosen as chips (several make a group conversation), the people
/// matching what is typed with their status; first, a note to oneself. Next opens the conversation - the one there is
/// with these people, or a new one (it shows in the list once something is written in it).
class NewMessageScreen extends StatefulWidget {
  const NewMessageScreen({super.key});

  @override
  State<NewMessageScreen> createState() => _NewMessageScreenState();
}

class _NewMessageScreenState extends State<NewMessageScreen> {
  final _words = TextEditingController();
  final _chosen = <FlowAssigneeDto>[];
  List<FlowAssigneeDto>? _people;
  ApiException? _error;
  bool _opening = false;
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

  Future<void> _load() async {
    final hub = ChatHub.of(context);
    try {
      await hub.picker();
      if (mounted) setState(() => _people = hub.people);
    } on ApiException catch (e) {
      if (mounted) setState(() => _error = e);
    }
  }

  void _choose(FlowAssigneeDto person) => setState(() {
    _chosen.add(person);
    _words.clear();
  });

  /// Opens the conversation with these people (none: the note to oneself).
  Future<void> _open(List<String> userIds) async {
    setState(() => _opening = true);
    try {
      final chat = await ChatHub.of(context).api.openDirect(userIds);
      final id = chat.channel?.id;
      if (!mounted || id == null) return;
      unawaited(Navigator.of(context).pushReplacement(MaterialPageRoute<void>(builder: (_) => ConversationScreen(channelId: id))));
    } on ApiException catch (e) {
      if (mounted) showSnack(context, e.message, tone: Tone.danger);
    } finally {
      if (mounted) setState(() => _opening = false);
    }
  }

  @override
  Widget build(BuildContext context) {
    final hub = ChatHub.of(context);
    final text = Theme.of(context).textTheme;
    final me = AppServices.of(context).me.me?.name ?? '';
    final chosen = {for (final p in _chosen) p.userId};
    final words = searchFold(_words.text.trim()).split(RegExp(r'\s+')).where((w) => w.isNotEmpty).toList();
    final people = (_people ?? const <FlowAssigneeDto>[])
        .where((p) => !chosen.contains(p.userId) && words.every(searchFold('${p.name} ${p.detail}').contains))
        .toList();
    return Scaffold(
      appBar: PushedBar(
        title: C.newMessage,
        actions: [
          TextButton(
            onPressed: _chosen.isEmpty || _opening ? null : () => unawaited(_open([for (final p in _chosen) p.userId!])),
            child: const Text(C.next),
          ),
        ],
      ),
      body: Column(
        children: [
          Padding(
            padding: const EdgeInsets.fromLTRB(BpmTokens.edge, BpmTokens.sm, BpmTokens.edge, BpmTokens.sm),
            child: Wrap(
              spacing: BpmTokens.xs,
              runSpacing: BpmTokens.xs,
              crossAxisAlignment: WrapCrossAlignment.center,
              children: [
                Text(C.to, style: text.labelMedium?.copyWith(color: BpmTokens.textStrong)),
                for (final person in _chosen)
                  InputChip(
                    label: Text(person.name),
                    avatar: PersonAvatar(name: person.name, userId: person.userId, size: ChatLook.smallAvatar),
                    onDeleted: () => setState(() => _chosen.remove(person)),
                    deleteButtonTooltipMessage: S.remove,
                  ),
                TextField(
                  controller: _words,
                  autofocus: true,
                  decoration: const InputDecoration.collapsed(hintText: C.findPeople),
                  style: text.bodyLarge,
                ),
              ],
            ),
          ),
          const Divider(),
          if (_opening) const LinearProgressIndicator(),
          Expanded(
            child: _people == null
                ? (_error == null
                      ? const SkeletonList()
                      : ErrorState(
                          _error!.message,
                          onRetry: () {
                            setState(() => _error = null);
                            unawaited(_load());
                          },
                        ))
                : ListView(
                    children: [
                      if (words.isEmpty && _chosen.isEmpty)
                        _PersonChoice(
                          userId: hub.userId,
                          name: C.you(me),
                          detail: C.noteToSelf,
                          presence: hub.presenceOf(hub.userId),
                          onTap: _opening ? null : () => unawaited(_open(const [])),
                        ),
                      for (final person in people)
                        _PersonChoice(
                          userId: person.userId,
                          name: person.name,
                          detail: person.detail,
                          presence: hub.presenceOf(person.userId),
                          onTap: () => _choose(person),
                        ),
                    ],
                  ),
          ),
        ],
      ),
    );
  }
}

class _PersonChoice extends StatelessWidget {
  const _PersonChoice({required this.userId, required this.name, required this.detail, required this.presence, this.onTap});
  final String? userId;
  final String name;
  final String detail;
  final String presence;
  final VoidCallback? onTap;

  @override
  Widget build(BuildContext context) => ListTile(
    onTap: onTap,
    leading: PersonAvatar(name: name, userId: userId, size: ChatLook.rowAvatar, presence: presence),
    title: Text(name, maxLines: 1, overflow: TextOverflow.ellipsis),
    subtitle: detail.isEmpty ? null : Text(detail, maxLines: 1, overflow: TextOverflow.ellipsis),
  );
}
