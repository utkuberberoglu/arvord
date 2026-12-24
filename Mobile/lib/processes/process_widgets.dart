import 'package:flutter/material.dart';
import 'package:flutter/services.dart';

import '../l10n/strings.dart';
import '../ui/ui.dart';
import 'processes_strings.dart';

/// A waiting step: Stuck when nobody can act on it or its timer tried and could not (the Process monitor's IsStuck
/// rule, on the fields the backend sends), otherwise Pending.
class WaitingStep {
  WaitingStep._();

  static bool stuck({required String problem, required String timerProblem}) => problem.isNotEmpty || timerProblem.isNotEmpty;

  static StatusPill pill({required String problem, required String timerProblem}) =>
      StatusPill.status(stuck(problem: problem, timerProblem: timerProblem) ? 'Stuck' : 'Pending');
}

/// "Copy process number": the number on the clipboard, and a word that it is there.
Future<void> copyProcessNumber(BuildContext context, int number) async {
  await Clipboard.setData(ClipboardData(text: '$number'));
  if (context.mounted) showSnack(context, S.copied, tone: Tone.success);
}

/// A waiting step's timer: when it takes its action by itself, or - in danger - why it could not (null: no timer).
class TimerView {
  TimerView._();

  /// On a card (DESIGN.md "Task card"): "Approve 09:00" / "Timer could not act".
  static Widget? chip({DateTime? at, required String action, required String problem}) {
    if (problem.isNotEmpty) return const ToneChip(label: P.timerFailed, icon: EntityIcons.timer, tone: Tone.danger);
    if (at == null) return null;
    return ToneChip(label: P.timerChip(action, Format.when(at)), icon: EntityIcons.timer, tone: Tone.attention);
  }

  /// In a line: "Escalate at 29 Oct, 09:00" / "Could not act: {the server's reason}".
  static Widget? line({DateTime? at, required String action, required String problem}) {
    if (problem.isNotEmpty) return InfoLine(P.timerProblem(problem), icon: EntityIcons.timer, tone: Tone.danger);
    if (at == null) return null;
    return InfoLine(P.timerAt(action, Format.dateTime(at)), icon: EntityIcons.timer, tone: Tone.attention);
  }

  /// The chip's words for a screen reader ('' without a timer).
  static String words({DateTime? at, required String action, required String problem}) => problem.isNotEmpty
      ? P.timerFailed
      : at == null
      ? ''
      : P.timerChip(action, Format.when(at));
}
