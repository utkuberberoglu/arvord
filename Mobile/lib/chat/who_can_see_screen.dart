import 'package:flutter/material.dart';

import '../api/models.g.dart';
import '../l10n/strings.dart';
import '../ui/ui.dart';
import 'chat_hub.dart';
import 'chat_strings.dart';

/// Who can see a private channel (EXPERIENCE.md §9; the web's assignee picker in its members mode): people, positions
/// and departments; each can be denied - its people are taken out of the others' (a department allowed, one person in
/// it denied; denied always wins) - or taken off. The choices are the server's (ChatPickerDto.targets); Done hands the
/// list back, the caller sends it.
class WhoCanSeeScreen extends StatefulWidget {
  const WhoCanSeeScreen({super.key, required this.initial});
  final List<FlowAssigneeDto> initial;

  @override
  State<WhoCanSeeScreen> createState() => _WhoCanSeeScreenState();
}

class _WhoCanSeeScreenState extends State<WhoCanSeeScreen> {
  late final _chosen = [...widget.initial];

  static const _kinds = {'User', 'Position', 'Department'};

  Future<void> _add() async {
    final hub = ChatHub.of(context);
    final pick = await pickAssignees(
      context,
      title: C.whoCanSee,
      multiple: true,
      chosen: _chosen,
      load: () async => (await hub.picker()).targets.where((t) => _kinds.contains(t.type)).toList(),
    );
    if (pick != null && mounted) {
      setState(
        () => _chosen
          ..clear()
          ..addAll(pick.chosen),
      );
    }
  }

  @override
  Widget build(BuildContext context) {
    final text = Theme.of(context).textTheme;
    final included = _chosen.where((t) => !t.isExcluded).length;
    return Scaffold(
      appBar: const PushedBar(title: C.whoCanSee),
      body: ListView(
        children: [
          Padding(
            padding: const EdgeInsets.fromLTRB(BpmTokens.edge, BpmTokens.md, BpmTokens.edge, BpmTokens.sm),
            child: Text(
              included == 0 ? C.nobodyChosen : C.chosen(included, _chosen.length - included),
              style: text.bodySmall?.copyWith(color: included == 0 ? BpmTokens.attentionInk : null),
            ),
          ),
          for (var i = 0; i < _chosen.length; i++)
            AssigneeRow(
              target: _chosen[i],
              onDeny: () => setState(() => _chosen[i] = Assignees.denied(_chosen[i])),
              onRemove: () => setState(() => _chosen.removeAt(i)),
            ),
          Padding(
            padding: const EdgeInsets.all(BpmTokens.edge),
            child: OutlinedButton.icon(onPressed: _add, icon: const Icon(Icons.add_rounded), label: const Text(C.findTargets)),
          ),
        ],
      ),
      bottomNavigationBar: ActionBar(actions: [BarAction(S.done, () => Navigator.of(context).pop(_chosen), primary: true)]),
    );
  }
}
