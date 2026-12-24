// The Processes tab's texts (EXPERIENCE.md §6) and the process rows Home and the flow share with it (timers, who a step
// waits for); the shared ones are in l10n/strings.dart.

class P {
  P._();

  // ---- Processes (tab root) ---------------------------------------------------------------------------------------
  static const process = 'Process';
  /// A process's row: what its records hold.
  static String records(int running, int completed) => switch ((running, completed)) {
    (0, 0) => 'No records yet',
    (_, 0) => '$running running',
    (0, _) => '$completed completed',
    _ => '$running running · $completed completed',
  };
  static const report = 'Report';
  static const dataList = 'Data list';
  static const other = 'Other';
  static const nothingHere = 'There is nothing you can open here.';

  // ---- A process's page ------------------------------------------------------------------------------------------
  static const start = 'Start';
  static const views = 'Processes by status';
  static String view(String view) => switch (view) {
    'All' => 'All',
    'Running' => 'Running',
    'Stuck' => 'Stuck',
    'Completed' => 'Completed',
    'Cancelled' => 'Cancelled',
    _ => view,
  };
  static const person = 'Person';
  static String clearPerson(String name) => 'Clear the person filter $name';
  static const newestFirst = 'Newest first';
  static const noneYet = 'No processes here yet.';
  static const noneMatch = 'No processes match this filter.';
  static String showing(int shown, int total) => 'Showing $shown of $total. The web app shows the rest.';
  static String ended(String status, String day) => '$status $day';
  static String startedBy(int number, String name) => name.isEmpty ? 'No. $number' : 'No. $number · $name';

  // ---- The person filter -----------------------------------------------------------------------------------------
  static const personTitle = 'Started by or waiting for';

  // ---- Search (processes, and a ticket by its key) ---------------------------------------------------------------
  static const searchTitle = 'Search';
  /// The Start new process sheet's own search: among the processes to start.
  static const findProcess = 'Search processes';
  static const searchHint = 'Process number, ticket key or a field value';
  static const searchLead = 'Type a process number, a ticket key like ERP-12, or a word from a form.';
  static String noMatch(String text) => 'No process matches “$text”.';
  static String noTicket(String key) => 'No ticket you can see has the key $key.';
  static const showMore = 'Show more';
  static String found(String label, String value) => '$label: $value';

  // ---- Rows the areas share --------------------------------------------------------------------------------------
  static const copyNumber = 'Copy process number';
  static String waiting(String span) => 'waiting $span';
  static String waitingFor(List<String> people) => 'Waiting for ${people.join(', ')}';

  /// A timer on a card: "Approve 09:00" (the action it takes and when), or that it tried and could not.
  static String timerChip(String action, String when) => '${action.isEmpty ? 'Timer' : action} $when';
  static const timerFailed = 'Timer could not act';

  /// A timer in a line: "Escalate at 29 Oct, 09:00" / "Could not act: {the server's reason}".
  static String timerAt(String action, String at) => '${action.isEmpty ? 'Timer' : action} at $at';
  static String timerProblem(String reason) => 'Could not act: $reason';
}
