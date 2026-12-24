import 'package:flutter/material.dart';

import '../api/models.g.dart';
import '../ui/ui.dart';
import 'me_strings.dart';

/// Who a delegation goes to (the web's assignee picker, forDelegates): people, positions and departments, any number;
/// each chosen one can be denied (Assignees.denied) or taken off. The choices are the server's (DelegationsDto.Targets).
class DelegatesEditor extends StatelessWidget {
  const DelegatesEditor({super.key, required this.options, required this.chosen, required this.onChanged, this.enabled = true});

  final List<FlowAssigneeDto> options;
  final List<FlowAssigneeDto> chosen;
  final ValueChanged<List<FlowAssigneeDto>> onChanged;
  final bool enabled;

  Future<void> _add(BuildContext context) async {
    final pick = await pickAssignees(context, title: M.delegates, multiple: true, chosen: chosen, load: () async => options);
    if (pick != null) onChanged(pick.chosen);
  }

  @override
  Widget build(BuildContext context) {
    final included = chosen.where((t) => !t.isExcluded).length;
    return Column(
      crossAxisAlignment: CrossAxisAlignment.stretch,
      children: [
        Text(
          included == 0 ? M.noDelegate : M.delegatesSummary(included, chosen.length - included),
          style: Theme.of(context).textTheme.bodySmall,
        ),
        if (chosen.isNotEmpty) ...[
          const SizedBox(height: BpmTokens.sm),
          BpmGroup(
            children: [
              for (var i = 0; i < chosen.length; i++)
                AssigneeRow(
                  target: chosen[i],
                  onDeny: enabled ? () => onChanged([...chosen]..[i] = Assignees.denied(chosen[i])) : null,
                  onRemove: enabled ? () => onChanged([...chosen]..removeAt(i)) : null,
                ),
            ],
          ),
        ],
        const SizedBox(height: BpmTokens.sm),
        OutlinedButton.icon(
          onPressed: enabled ? () => _add(context) : null,
          icon: const Icon(Icons.add_rounded),
          label: const Text(M.addDelegates),
        ),
      ],
    );
  }
}
