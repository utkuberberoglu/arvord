import 'package:flutter/material.dart';

import '../api/models.g.dart';
import '../processes/process_widgets.dart';
import '../ui/ui.dart';
import 'flow_strings.dart';

/// How a step looks wherever the flow shows it - a timeline item, a box in the drawn flow, the step sheet (DESIGN.md
/// "Timeline", "Flow map"): done, taken by the Timer, waiting, stuck (nobody can act, or the timer failed), closed (the
/// process ended while it waited), not reached. The words and the marks are here once.
enum StepLook {
  done(F.stateDone),
  timer(F.stateDone),
  waiting(F.stateWaiting),
  stuck(F.stateStuck),
  closed(F.stateClosed),
  notReached(F.stateNotReached);

  const StepLook(this.word);

  /// What a screen reader says first.
  final String word;

  /// A step of the drawing (FlowNodeDto, the backend's state) with the history row it is about, when there is one (a step
  /// not reached has none): a done row says who took the action, a stopped one that the process ended while it waited.
  static StepLook ofNode(FlowNodeDto node, FlowHistoryDto? row) => switch (node.state) {
    'Completed' => row != null && byMachine(row.actorType) ? StepLook.timer : StepLook.done,
    'Pending' => WaitingStep.stuck(problem: node.approverProblem, timerProblem: node.timerProblem) ? StepLook.stuck : StepLook.waiting,
    _ => row?.state == 'Stopped' ? StepLook.closed : StepLook.notReached,
  };

  /// The Timer or a scheduled start took the action, not a person (FlowHistoryDto.ActorType).
  static bool byMachine(String actorType) => actorType.isNotEmpty && actorType != 'User';

  /// The pill the step sheet shows beside the name.
  StatusPill get pill => switch (this) {
    StepLook.done || StepLook.timer => StatusPill.status('Completed'),
    StepLook.waiting => StatusPill.status('Pending'),
    StepLook.stuck => StatusPill.status('Stuck'),
    StepLook.closed || StepLook.notReached => StatusPill(label: word, tone: Tone.neutral),
  };
}

/// The step's round mark (DESIGN.md "Timeline"): done - brand with a check; taken by the Timer - neutral with a clock;
/// waiting - an attention ring and dot; stuck - an error ring and "!"; closed - a neutral ring and a dash; not reached - an
/// empty contour ring. A screen reader hears the state.
class StepMark extends StatelessWidget {
  const StepMark({super.key, required this.look});
  final StepLook look;

  static const size = BpmTokens.xl;
  static const _ring = 2.0;
  static const _icon = BpmTokens.lg;

  @override
  Widget build(BuildContext context) {
    final neutral = BpmTokens.tones[Tone.neutral]!;
    final (Color fill, Border? border, Widget? mark) = switch (look) {
      StepLook.done => (BpmTokens.done, null, const Icon(Icons.check_rounded, size: _icon, color: Colors.white)),
      StepLook.timer => (neutral.fill, Border.all(color: BpmTokens.contour), Icon(EntityIcons.timer, size: _icon, color: neutral.ink)),
      StepLook.waiting => (
        BpmTokens.surface,
        Border.all(color: BpmTokens.attention, width: _ring),
        Container(
          width: BpmTokens.sm,
          height: BpmTokens.sm,
          decoration: const BoxDecoration(color: BpmTokens.attention, shape: BoxShape.circle),
        ),
      ),
      StepLook.stuck => (
        BpmTokens.surface,
        Border.all(color: BpmTokens.error, width: _ring),
        const Icon(Icons.priority_high_rounded, size: _icon, color: BpmTokens.errorInk),
      ),
      StepLook.closed => (BpmTokens.surface, Border.all(color: neutral.ink, width: _ring), Icon(Icons.remove_rounded, size: _icon, color: neutral.ink)),
      StepLook.notReached => (BpmTokens.surface, Border.all(color: BpmTokens.contour, width: _ring), null),
    };
    return Semantics(
      label: look.word,
      child: Container(
        width: size,
        height: size,
        alignment: Alignment.center,
        decoration: BoxDecoration(color: fill, shape: BoxShape.circle, border: border),
        child: mark,
      ),
    );
  }
}

/// "Gul Mudur took **Approve**" with their initials - or the Timer's square when the Timer (or a schedule) took it.
class StepActor extends StatelessWidget {
  const StepActor({super.key, required this.name, required this.action, required this.machine, this.userId});
  final String name;

  /// Who: their picture (a person's id; the Timer's square needs none).
  final String? userId;
  final String action;
  final bool machine;

  @override
  Widget build(BuildContext context) {
    final strong = Theme.of(context).textTheme.bodySmall?.copyWith(color: BpmTokens.textStrong, fontWeight: FontWeight.w600);
    return InfoLine.rich(
      TextSpan(
        children: [
          TextSpan(text: name),
          if (action.isNotEmpty) ...[const TextSpan(text: F.took), TextSpan(text: action, style: strong)],
        ],
      ),
      leading: machine
          ? const EntityAvatar(icon: EntityIcons.timer, size: BpmTokens.lineAvatar, neutral: true)
          : PersonAvatar(name: name, userId: userId, size: BpmTokens.lineAvatar),
    );
  }
}

/// Who a waiting step waits for: the first person ("delegated" when the step was given to them, "covering for …" for
/// a dated delegate) and how many more - all of them are in Who can act.
class StepWaitingFor extends StatelessWidget {
  const StepWaitingFor({super.key, required this.approvers});
  final List<FlowApproverDto> approvers;

  @override
  Widget build(BuildContext context) {
    final first = approvers.first;
    final muted = Theme.of(context).textTheme.bodySmall;
    return InfoLine.rich(
      TextSpan(
        children: [
          TextSpan(text: F.waitingFor(first.name)),
          if (first.delegated) TextSpan(text: ' · ${F.delegated}', style: muted),
          if (first.onBehalfOf.isNotEmpty) TextSpan(text: ' · ${F.covering(first.onBehalfOf)}', style: muted),
          if (approvers.length > 1) TextSpan(text: ' ${F.others(approvers.length - 1)}', style: muted),
        ],
      ),
      leading: PersonAvatar(name: first.name, userId: first.userId, size: BpmTokens.lineAvatar),
    );
  }
}
