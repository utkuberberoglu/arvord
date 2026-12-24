import 'dart:async';

import 'package:flutter/material.dart';

import '../api/api_client.dart';
import '../api/models.g.dart';
import '../ui/ui.dart';
import 'chat_hub.dart';
import 'chat_strings.dart';
import 'conversation_screen.dart';
import 'who_can_see_screen.dart';

/// New channel (EXPERIENCE.md §9): its name ("#" before it, lower case), a topic if wanted, Public or Private - a
/// private one shows Who can see it. Create opens the channel; a refusal (the name taken, too long) is the server's own
/// words under the name.
class NewChannelScreen extends StatefulWidget {
  const NewChannelScreen({super.key});

  @override
  State<NewChannelScreen> createState() => _NewChannelScreenState();
}

class _NewChannelScreenState extends State<NewChannelScreen> {
  final _name = TextEditingController();
  final _topic = TextEditingController();
  String _kind = 'Public';
  List<FlowAssigneeDto> _who = const [];
  String? _refused;
  bool _busy = false;

  @override
  void dispose() {
    _name.dispose();
    _topic.dispose();
    super.dispose();
  }

  Future<void> _pickWho() async {
    final chosen = await Navigator.of(
      context,
    ).push<List<FlowAssigneeDto>>(MaterialPageRoute(builder: (_) => WhoCanSeeScreen(initial: _who)));
    if (chosen != null && mounted) setState(() => _who = chosen);
  }

  Future<void> _create() async {
    setState(() {
      _busy = true;
      _refused = null;
    });
    try {
      final topic = _topic.text.trim();
      final chat = await ChatHub.of(context).api.createChannel(
        CreateChannelRequest(
          kind: _kind,
          name: _name.text.trim(),
          topic: topic.isEmpty ? null : topic,
          people: _kind == 'Private' ? Assignees.requestOf(_who) : null,
        ),
      );
      final id = chat.channel?.id;
      if (!mounted || id == null) return;
      unawaited(Navigator.of(context).pushReplacement(MaterialPageRoute<void>(builder: (_) => ConversationScreen(channelId: id))));
    } on ApiException catch (e) {
      if (mounted) setState(() => _refused = e.message);
    } finally {
      if (mounted) setState(() => _busy = false);
    }
  }

  @override
  Widget build(BuildContext context) {
    final text = Theme.of(context).textTheme;
    final label = text.labelMedium?.copyWith(color: BpmTokens.textStrong);
    final included = _who.where((t) => !t.isExcluded).length;
    return Scaffold(
      appBar: const PushedBar(title: C.newChannel),
      body: ListView(
        padding: const EdgeInsets.all(BpmTokens.edge),
        children: [
          Text(C.name, style: label),
          const SizedBox(height: BpmTokens.xs),
          TextField(
            controller: _name,
            autofocus: true,
            textInputAction: TextInputAction.next,
            decoration: InputDecoration(prefixText: '#', helperText: C.nameHint, errorText: _refused, errorMaxLines: 3),
          ),
          const SizedBox(height: BpmTokens.lg),
          Text(C.topicOptional, style: label),
          const SizedBox(height: BpmTokens.xs),
          TextField(
            controller: _topic,
            textInputAction: TextInputAction.done,
            onSubmitted: (_) {
              if (!_busy) unawaited(_create());
            },
          ),
          const SizedBox(height: BpmTokens.xl),
          SegmentedButton<String>(
            showSelectedIcon: false,
            segments: const [
              ButtonSegment(value: 'Public', label: Text(C.public), icon: Icon(EntityIcons.channel)),
              ButtonSegment(value: 'Private', label: Text(C.private), icon: Icon(EntityIcons.privateChannel)),
            ],
            selected: {_kind},
            onSelectionChanged: (chosen) => setState(() => _kind = chosen.first),
          ),
          if (_kind == 'Private') ...[
            const SizedBox(height: BpmTokens.lg),
            BpmCard(
              onTap: _pickWho,
              child: Row(
                children: [
                  const Icon(Icons.group_outlined, color: BpmTokens.textMuted),
                  const SizedBox(width: BpmTokens.md),
                  Expanded(
                    child: Column(
                      crossAxisAlignment: CrossAxisAlignment.start,
                      children: [
                        Text(C.whoCanSee, style: text.titleSmall),
                        Text(included == 0 ? C.nobodyChosen : C.chosen(included, _who.length - included), style: text.bodySmall),
                      ],
                    ),
                  ),
                  const Icon(Icons.chevron_right_rounded, color: BpmTokens.textMuted),
                ],
              ),
            ),
          ],
        ],
      ),
      bottomNavigationBar: ActionBar(actions: [BarAction(C.create, _busy ? null : () => unawaited(_create()), primary: true, busy: _busy)]),
    );
  }
}
