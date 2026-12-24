// The process flow's texts (EXPERIENCE.md §7): the header, the family, the drawn flow, a step's sheet and Who can act; the
// timers' and the process rows' are in processes/processes_strings.dart, the shared ones in l10n/strings.dart.

class F {
  F._();

  // ---- Header and family -----------------------------------------------------------------------------------------
  static const more = 'More';
  static const startedBy = 'Started by';
  static const startedAt = 'Started';
  static const version = 'Version';
  static const family = 'Process family';
  static const parent = 'Parent';
  static const thisProcess = 'This process';
  static const subProcess = 'Sub-process';
  static String member(String name, int number) => '$name · No. $number';
  static String fromStep(String step) => 'from $step';
  static String startedBelow(String step, int number) => '$step started No. $number';
  static String fromTicket(String key, String title) => 'Started from $key · $title';
  static const forbidden = 'You cannot see this process.';
  static const notFound = 'This process no longer exists.';

  // ---- A step: on its box and in its sheet ---------------------------------------------------------------------------
  static const took = ' took ';
  static String via(String action, String step) => action.isEmpty ? 'via $step' : 'via $action on $step';
  static String waitingFor(String name) => 'Waiting for $name';
  static const delegated = 'delegated';
  static String covering(String name) => 'covering for $name';
  static String others(int count) => count == 1 ? 'and 1 other' : 'and $count others';
  static String opened(String at, String waited) => 'Opened $at · waiting $waited';
  static const closed = 'Closed: the process ended before anyone acted.';
  static const openTask = 'Open task';
  static const whoCanAct = 'Who can act';

  /// What a step is, said first by a screen reader (EXPERIENCE.md §16); the drawing's legend uses the same words.
  static const stateDone = 'Done';
  static const stateWaiting = 'Waiting';
  static const stateStuck = 'Stuck';
  static const stateClosed = 'Closed';
  static const stateNotReached = 'Not reached';

  // ---- The drawn flow ---------------------------------------------------------------------------------------------
  static const flow = 'Flow';
  static const fullScreen = 'Full screen';
  static const fit = 'Fit';
  static const nobodyCanAct = 'Nobody can act';
  static String doneBy(String who, String at) => who.isEmpty ? at : '$who · $at';
  static String waitingLine(String name, int others) => others == 0 ? waitingFor(name) : '${waitingFor(name)} ${F.others(others)}';
  static String times(int count) => '×$count';
  static String reached(int count) => 'reached $count times';
  static String tookAction(String action) => 'took $action';
  static String actionsOf(List<String> actions) => 'actions: ${actions.join(', ')}';
  static const notReachedYet = 'Not reached yet.';
  static const passed = 'The process passed this step.';
  static String assignedTo(String who) => 'Assigned to: $who';
  static String watchedBy(String who) => 'Watched by: $who';
  static const viewStep = 'View step';

  // ---- Who can act -----------------------------------------------------------------------------------------------
  static const fromDesign = 'From the design';
  static const delegatedHere = 'Delegated on this step';
  static const coveringHeader = 'Covering';
  static String forPerson(String name) => 'for $name';
  static const notWaiting = 'This step is no longer waiting.';
  static const nobodyDelegated = 'Nobody yet.';
  static const delegateLine = 'The people you add can act on this step too; the others still can.';
  static const addPeople = 'Add people';
}
