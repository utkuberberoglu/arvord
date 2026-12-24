// Home's texts (EXPERIENCE.md §5); the process rows' are in processes/processes_strings.dart, the shared ones in
// l10n/strings.dart.

class H {
  H._();

  static String greeting(int hour, String firstName) {
    final part = hour < 12
        ? 'Good morning'
        : hour < 18
        ? 'Good afternoon'
        : 'Good evening';
    return firstName.isEmpty ? part : '$part, $firstName';
  }

  static const waitingForMe = 'Waiting for me';
  static const running = 'Running';
  static const completedThisMonth = 'Completed this month';
  static const youCanWatch = 'You can watch';
  static const myProcesses = 'My processes';
  static const myTickets = 'My tickets';
  static String section(String title, int count) => '$title ($count)';
  static String stat(String label, int count) => '$label, $count';

  static const nothingWaiting = 'Nothing is waiting for you.';
  static const nothingToWatch = 'Nothing to watch right now.';
  static const noneStarted = 'You have not started a process yet.';

  static String coversYou(String name, String day) => '$name covers your tasks until $day.';
  static String youCover(String name, String day) => "You cover $name's tasks until $day.";

  static const startNew = 'Start new process';

  /// A task card as a screen reader says it, in one breath (EXPERIENCE.md §16).
  static String taskLabel({
    required String process,
    required int number,
    required String step,
    required String initiator,
    required String waited,
    required String timer,
  }) => [
    '$process, number $number, $step',
    if (initiator.isNotEmpty) 'started by $initiator',
    'waiting $waited',
    if (timer.isNotEmpty) 'timer: $timer',
  ].join(', ');
}
