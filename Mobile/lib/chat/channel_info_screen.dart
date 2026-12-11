import 'dart:async';

import 'package:flutter/material.dart';

import '../api/api_client.dart';
import '../api/models.g.dart';
import '../l10n/strings.dart';
import '../ui/ui.dart';
import 'chat_hub.dart';
import 'chat_look.dart';
import 'chat_parts.dart';
import 'chat_strings.dart';
import 'hits_screen.dart';
import 'person_sheet.dart';
import 'who_can_see_screen.dart';

/// A conversation's info (EXPERIENCE.md §9 "Info and management"): what it is - the channel's name, topic, Public or
/// Private and how many are in it; a direct message's person or people -, Mute, Pinned messages, Leave; and for whoever
/// manages a channel (CanManage, the server's) its name, topic, who can see a private one, Archive. Every change returns
/// the conversation as the server has it now, handed to the conversation (onChanged). Choosing a pinned message closes
/// Info with it, and the conversation shows it.
class ChannelInfoScreen extends StatefulWidget {
  const ChannelInfoScreen({super.key, required this.channel, this.partner, required this.onChanged});
  final ChatChannelDto channel;

  /// The other person of a conversation of two.
  final String? partner;
  final ValueChanged<ChatDto> onChanged;

  @override
  State<ChannelInfoScreen> createState() => _ChannelInfoScreenState();
}

class _ChannelInfoScreenState extends State<ChannelInfoScreen> {
  late ChatChannelDto _channel = widget.channel;
  bool _busy = false;

  bool get _direct => _channel.kind == 'Direct';

  Future<bool> _apply(Future<ChatDto> Function() request) async {
    setState(() => _busy = true);
    try {
      final chat = await request();
      if (!mounted) return false;
      widget.onChanged(chat);
      final channel = chat.channel;
      if (channel != null) setState(() => _channel = channel);
      return true;
    } on ApiException catch (e) {
      if (mounted) showSnack(context, e.message, tone: Tone.danger);
      return false;
    } finally {
      if (mounted) setState(() => _busy = false);
    }
  }

  Future<void> _pinned() async {
    final hit = await Navigator.of(context).push<ChatHitDto>(
      MaterialPageRoute(
        builder: (_) => PinnedScreen(channelId: _channel.id, label: channelLabel(_channel.kind, _channel.name)),
      ),
    );
    if (hit != null && mounted) Navigator.of(context).pop(hit);
  }

  Future<void> _edit({required bool name}) async {
    final api = ChatHub.of(context).api;
    final chat = await showDialog<ChatDto>(
      context: context,
      builder: (_) => _TextDialog(
        title: name ? C.editName : C.editTopic,
        initial: name ? _channel.name : _channel.topic,
        prefix: name ? '#' : null,
        save: (value) => api.saveChannel(_channel.id, name ? SaveChannelRequest(name: value) : SaveChannelRequest(topic: value)),
      ),
    );
    if (chat == null || !mounted) return;
    widget.onChanged(chat);
    final channel = chat.channel;
    if (channel != null) setState(() => _channel = channel);
  }

  Future<void> _who() async {
    final api = ChatHub.of(context).api;
    final chosen = await Navigator.of(
      context,
    ).push<List<FlowAssigneeDto>>(MaterialPageRoute(builder: (_) => WhoCanSeeScreen(initial: _channel.list)));
    if (chosen == null || !mounted) return;
    await _apply(() => api.saveChannel(_channel.id, SaveChannelRequest(people: Assignees.requestOf(chosen))));
  }

  Future<void> _archive() async {
    final api = ChatHub.of(context).api;
    final sure = await showDialog<bool>(
      context: context,
      builder: (dialog) => AlertDialog(
        title: const Text(C.archiveChannel),
        content: Text(C.archiveAsk(_channel.name)),
        actions: [
          OutlinedButton(onPressed: () => Navigator.of(dialog).pop(false), child: const Text(S.cancel)),
          FilledButton(
            style: FilledButton.styleFrom(backgroundColor: BpmTokens.error),
            onPressed: () => Navigator.of(dialog).pop(true),
            child: const Text(C.archive),
          ),
        ],
      ),
    );
    if (sure == true && mounted) await _apply(() => api.archive(_channel.id));
  }

  Future<void> _leave() async {
    final api = ChatHub.of(context).api;
    if (await _apply(() => api.leave(_channel.id)) && mounted) Navigator.of(context).popUntil((route) => route.isFirst);
  }

  @override
  Widget build(BuildContext context) {
    final hub = ChatHub.of(context);
    final text = Theme.of(context).textTheme;
    final channel = _channel;
    final manage = channel.canManage && !channel.isArchived && !_direct;
    final danger = text.titleSmall?.copyWith(color: BpmTokens.errorInk);
    return Scaffold(
      appBar: PushedBar(title: _direct ? C.conversationInfo : C.channelInfo),
      body: ListenableBuilder(
        listenable: hub,
        builder: (context, _) => ListView(
          padding: const EdgeInsets.only(bottom: BpmTokens.xl),
          children: [
            if (_busy) const LinearProgressIndicator(),
            _Heading(channel: channel, partner: widget.partner),
            if (_direct && channel.people.length > 1) ...[
              ListHeader(C.peopleCount(channel.people.length)),
              for (final person in channel.people)
                ListTile(
                  leading: PersonAvatar(name: person.name, userId: person.id, size: ChatLook.rowAvatar, presence: hub.presenceOf(person.id)),
                  title: Text(person.id == hub.userId ? C.you(person.name) : person.name),
                  subtitle: hub.detailOf(person.id).isEmpty ? null : Text(hub.detailOf(person.id)),
                  onTap: () => showPersonSheet(context, personId: person.id, name: person.name),
                ),
            ],
            if (channel.kind == 'Private' && channel.canManage) ...[
              ListHeader(C.whoCanSee, action: manage ? C.edit : null, onAction: manage ? () => unawaited(_who()) : null),
              // Read here; changed with Edit (the list is sent whole).
              for (final target in channel.list) AssigneeRow(target: target),
            ],
            const Divider(),
            if (channel.isJoined && !channel.isArchived)
              SwitchListTile(
                title: const Text(C.mute),
                subtitle: const Text(C.muteLine),
                value: channel.isMuted,
                onChanged: _busy ? null : (muted) => unawaited(_apply(() => hub.api.mute(channel.id, muted: muted))),
              ),
            ListTile(
              leading: const Icon(Icons.push_pin_outlined, color: BpmTokens.textMuted),
              title: const Text(C.pinnedMessages),
              trailing: const Icon(Icons.chevron_right_rounded),
              onTap: () => unawaited(_pinned()),
            ),
            if (manage) ...[
              ListTile(
                leading: const Icon(Icons.edit_outlined, color: BpmTokens.textMuted),
                title: const Text(C.editName),
                subtitle: Text(channelLabel(channel.kind, channel.name)),
                onTap: () => unawaited(_edit(name: true)),
              ),
              ListTile(
                leading: const Icon(Icons.short_text_rounded, color: BpmTokens.textMuted),
                title: const Text(C.editTopic),
                subtitle: Text(channel.topic.isEmpty ? C.noTopic : channel.topic),
                onTap: () => unawaited(_edit(name: false)),
              ),
              ListTile(
                leading: const Icon(Icons.archive_outlined, color: BpmTokens.errorInk),
                title: Text(C.archiveChannel, style: danger),
                onTap: _busy ? null : () => unawaited(_archive()),
              ),
            ],
            if (channel.kind == 'Public' && channel.isJoined)
              ListTile(
                leading: const Icon(Icons.logout_rounded, color: BpmTokens.errorInk),
                title: Text(C.leaveChannel, style: danger),
                onTap: _busy ? null : () => unawaited(_leave()),
              ),
          ],
        ),
      ),
    );
  }
}

/// What the conversation is: its avatar and name; a channel's kind, topic and how many are in it; the person of a
/// conversation of two with their status and position.
class _Heading extends StatelessWidget {
  const _Heading({required this.channel, this.partner});
  final ChatChannelDto channel;
  final String? partner;

  @override
  Widget build(BuildContext context) {
    final hub = ChatHub.of(context);
    final text = Theme.of(context).textTheme;
    final status = partner == null ? null : hub.presenceOf(partner);
    final lines = switch (channel.kind) {
      'Direct' when partner != null => [S.presence(status!), hub.detailOf(partner)],
      'Direct' => <String>[],
      'Private' => [C.canSee(channel.memberCount), channel.topic],
      _ => [C.members(channel.memberCount), channel.topic],
    };
    return Padding(
      padding: const EdgeInsets.all(BpmTokens.edge),
      child: Row(
        children: [
          ConversationAvatar(kind: channel.kind, name: channel.name, personId: partner, presence: status, size: ChatLook.headingAvatar),
          const SizedBox(width: BpmTokens.lg),
          Expanded(
            child: Column(
              crossAxisAlignment: CrossAxisAlignment.start,
              children: [
                Text(channel.name, style: text.headlineSmall),
                if (channel.kind != 'Direct' || channel.isArchived)
                  Padding(
                    padding: const EdgeInsets.symmetric(vertical: BpmTokens.xs),
                    child: Wrap(
                      spacing: BpmTokens.xs,
                      children: [
                        if (channel.kind != 'Direct')
                          ToneChip(
                            label: channel.kind == 'Private' ? C.private : C.public,
                            icon: channel.kind == 'Private' ? EntityIcons.privateChannel : EntityIcons.channel,
                          ),
                        if (channel.isArchived) const ToneChip(label: C.archived, tone: Tone.attention),
                      ],
                    ),
                  ),
                for (final line in lines)
                  if (line.isNotEmpty) Text(line, style: text.bodySmall),
              ],
            ),
          ),
        ],
      ),
    );
  }
}

/// A channel's name or topic changed in a dialog; Save sends it, and the server's refusal shows under the field.
class _TextDialog extends StatefulWidget {
  const _TextDialog({required this.title, required this.initial, required this.save, this.prefix});
  final String title;
  final String initial;
  final String? prefix;
  final Future<ChatDto> Function(String value) save;

  @override
  State<_TextDialog> createState() => _TextDialogState();
}

class _TextDialogState extends State<_TextDialog> {
  late final _value = TextEditingController(text: widget.initial);
  String? _refused;
  bool _saving = false;

  @override
  void dispose() {
    _value.dispose();
    super.dispose();
  }

  Future<void> _save() async {
    setState(() {
      _saving = true;
      _refused = null;
    });
    try {
      final chat = await widget.save(_value.text.trim());
      if (mounted) Navigator.of(context).pop(chat);
    } on ApiException catch (e) {
      if (mounted) setState(() => _refused = e.message);
    } finally {
      if (mounted) setState(() => _saving = false);
    }
  }

  @override
  Widget build(BuildContext context) => AlertDialog(
    title: Text(widget.title),
    content: TextField(
      controller: _value,
      autofocus: true,
      decoration: InputDecoration(prefixText: widget.prefix, errorText: _refused, errorMaxLines: 3),
      onSubmitted: (_) => unawaited(_save()),
    ),
    actions: [
      OutlinedButton(onPressed: () => Navigator.of(context).pop(), child: const Text(S.cancel)),
      FilledButton(
        onPressed: _saving ? null : () => unawaited(_save()),
        child: _saving ? const SizedBox.square(dimension: 18, child: CircularProgressIndicator(strokeWidth: 2)) : const Text(S.save),
      ),
    ],
  );
}
