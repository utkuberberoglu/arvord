import 'package:flutter/material.dart';

import '../api/models.g.dart';
import '../l10n/strings.dart';
import '../processes/process_widgets.dart';
import '../processes/processes_strings.dart';
import '../ui/ui.dart';
import 'home_strings.dart';

/// A task waiting for the person (DESIGN.md "Task card"): the process and its number with the timer on the right, the
/// step's name, who started it and how long it has waited. One tap target (the form) and one screen-reader node; a long
/// press offers more.
class TaskCard extends StatelessWidget {
  const TaskCard({super.key, required this.task, required this.onTap, required this.onLongPress});

  final PendingStepDto task;
  final VoidCallback onTap;
  final VoidCallback onLongPress;

  @override
  Widget build(BuildContext context) {
    final text = Theme.of(context).textTheme;
    final timer = TimerView.chip(at: task.timerAt, action: task.timerAction, problem: task.timerProblem);
    final waited = Format.waited(task.createdAt);
    return Semantics(
      button: true,
      label: H.taskLabel(
        process: task.workflowName,
        number: task.requestNumber,
        step: task.stepName,
        initiator: task.initiatorName,
        waited: waited,
        timer: TimerView.words(at: task.timerAt, action: task.timerAction, problem: task.timerProblem),
      ),
      excludeSemantics: true,
      onTap: onTap,
      onLongPress: onLongPress,
      child: BpmCard(
        onTap: onTap,
        onLongPress: onLongPress,
        child: Column(
          crossAxisAlignment: CrossAxisAlignment.stretch,
          children: [
            LayoutBuilder(
              // The timer keeps its words (a time never wraps); the process name gives way.
              builder: (context, box) => Row(
                children: [
                  Expanded(
                    child: Text(
                      '${task.workflowName} · ${S.processNo(task.requestNumber)}',
                      maxLines: 1,
                      overflow: TextOverflow.ellipsis,
                      style: text.labelMedium,
                    ),
                  ),
                  if (timer != null) ...[
                    const SizedBox(width: BpmTokens.sm),
                    ConstrainedBox(
                      constraints: BoxConstraints(maxWidth: box.maxWidth * 0.6),
                      child: timer,
                    ),
                  ],
                ],
              ),
            ),
            const SizedBox(height: BpmTokens.xs),
            Text(task.stepName, maxLines: 2, overflow: TextOverflow.ellipsis, style: text.titleMedium),
            const SizedBox(height: BpmTokens.sm),
            Row(
              children: [
                if (task.initiatorName.isNotEmpty) ...[
                  PersonAvatar(name: task.initiatorName, userId: task.initiatorId, size: BpmTokens.lineAvatar),
                  const SizedBox(width: BpmTokens.sm),
                  Flexible(
                    child: Text(
                      task.initiatorName,
                      maxLines: 1,
                      overflow: TextOverflow.ellipsis,
                      style: text.bodySmall?.copyWith(color: BpmTokens.textBody),
                    ),
                  ),
                  Text(' · ', style: text.bodySmall),
                ],
                Text(P.waiting(waited), softWrap: false, style: text.bodySmall),
              ],
            ),
          ],
        ),
      ),
    );
  }
}
