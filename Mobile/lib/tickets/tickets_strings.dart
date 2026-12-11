// Work tracking's texts - the Projects tab, a project's tickets, its board, a new ticket and the ticket screen
// (EXPERIENCE.md §11); the shared ones are in l10n/strings.dart. The UI word is "ticket" (never "issue"). Statuses, priorities, types, transitions and the server's refusals are the customer's / the
// server's words and are shown as they come.

class Tk {
  Tk._();

  static const copyKey = 'Copy key';
  static const moreActions = 'More actions';
  static const copyTicket = 'Make a copy';
  static String copiedAs(String key) => 'Copied as $key.';
  static const watch = 'Watch';
  static const stopWatching = 'Stop watching';
  static const watchingNow = 'You are watching this ticket.';
  static const notWatching = 'You stopped watching.';

  // ---- Fields --------------------------------------------------------------------------------------------------
  static const assignee = 'Assignee';
  static const reporter = 'Reporter';
  static const priority = 'Priority';
  static const dueDate = 'Due date';
  static const points = 'Points';
  static const parent = 'Parent';
  static const nobody = 'Nobody';
  static const none = 'None';
  static const change = 'Change';
  static const open = 'Open';
  static const clear = 'Clear';
  static const noMatch = 'Nobody matches.';
  static const pointsHint = 'A number, like 3 or 0.5';
  static const title = 'Title';
  static const editTitle = 'Edit title';
  static const type = 'Type';
  static const labels = 'Labels';
  static const watchers = 'Watchers';
  static const newLabelHint = 'Type a name and add it';
  static const add = 'Add';
  static const yes = 'Yes';
  static const no = 'No';
  /// A required custom field's label: "Customer *".
  static String required(String name) => '$name *';

  // ---- Sections ------------------------------------------------------------------------------------------------
  /// A section's header with how many it holds: "Comments · 3".
  static String counted(String label, int count) => count == 0 ? label : '$label · $count';
  static const description = 'Description';
  static const noDescription = 'No description.';
  static const edit = 'Edit';
  static const subTickets = 'Sub-tickets';
  static String doneOf(int done, int all) => '$done of $all done';
  static const attachments = 'Attachments';
  static const scrum = 'Scrum';
  static const kanban = 'Kanban';
  static const archived = 'This project is archived: its tickets are read only.';
  static const addAttachment = 'Add a picture';
  static const camera = 'Camera';
  static const photos = 'Photos';
  static const removeAttachment = 'Remove';
  static const pictureNotRead = 'The picture could not be read.';
  static const cameraOff = 'Camera access is off. Allow it in Settings to take a photo or join with video.';
  static const photosOff = 'Photo access is off. Allow it in Settings to attach pictures.';
  static const comments = 'Comments';
  static const addComment = 'Add a comment…';
  static const newComment = 'New comment';
  static const editComment = 'Edit comment';
  static const delete = 'Delete';
  static const deleteComment = 'Delete this comment?';
  static const deleteCommentLine = 'It cannot be undone.';
  static const send = 'Send';
  static String history(int count) => 'History · $count';

  // ---- Linked tickets ------------------------------------------------------------------------------------------
  static const linkedTickets = 'Linked tickets';
  static const linkTicket = 'Link a ticket';
  static const linkHow = 'This ticket';
  static const otherKey = "The other ticket's key";
  static const otherKeyHint = 'For example ERP-12';
  static const link = 'Link';
  static const removeLink = 'Remove the link';

  // ---- Processes started from it -------------------------------------------------------------------------------
  static const processes = 'Processes';
  static const startProcess = 'Start a process';
  static const noProcesses = 'No process was started from this ticket yet.';

  // ---- Time tracking -------------------------------------------------------------------------------------------
  static const time = 'Time tracking';
  static const estimate = 'Estimate';
  static const estimateHint = 'For example 4h or 1h 30m';
  static const logged = 'Logged';
  static const remaining = 'Remaining';
  static const logWork = 'Log work';
  static const duration = 'Time spent';
  static const durationHint = 'For example 2h or 45m';
  static const day = 'Day';
  static const note = 'Note';
  static const workLog = 'Work log';
  static String loggedTime(String who, String duration) => '$who logged $duration';
  static const removeTime = 'Remove this time?';
  /// What the time bar says to a screen reader: "3h logged of 4h".
  static String timeLabel(String spent, String estimate) =>
      '${spent.isEmpty ? "No time" : spent} logged${estimate.isEmpty ? "" : " of $estimate"}';

  // History lines: "Gul Mudur changed Status: To do → In progress".
  static const openedIt = ' opened the ticket';
  static const changed = ' changed ';
  static const changedThe = ' changed the ';
  static String fromTo(String from, String to) => ': ${from.isEmpty ? '—' : from} → ${to.isEmpty ? '—' : to}';

  // ---- Moves ---------------------------------------------------------------------------------------------------
  static const moveTo = 'Move to…';
  static const moveToTitle = 'Move to';
  static String moved(String status) => 'Moved to $status.';

  // ---- Projects and a project's tickets ------------------------------------------------------------------------
  static const projects = 'Projects';
  static const noProjects = 'No project is open to you.';
  /// A project's row: "12 open · 3 yours".
  static String projectCounts(int open, int mine) => mine == 0 ? '$open open' : '$open open · $mine yours';
  static String ledBy(String name) => 'Led by $name';
  static const searchTickets = 'Key or words in the title';
  static const mine = 'Mine';
  static const hideDone = 'Hide done';
  static const status = 'Status';
  static const anyStatus = 'Any status';
  static const anyType = 'Any type';
  static const anyLabel = 'Any label';
  static const noTickets = 'No ticket matches.';
  static String showing(int shown, int total) => 'Showing $shown of $total';
  static const showMore = 'Show more';
  static const board = 'Board';
  static String sprintLine(String name, String endDay) => endDay.isEmpty ? name : '$name · ends $endDay';
  static const sprintOverdue = 'Past its end day';
  static const emptyColumn = 'Nothing here.';
  static String unmapped(int count) => '$count tickets are in statuses no column shows; the project settings on the web place them.';
  static const holdToMove = 'Hold a card to move it.';

  // ---- A new ticket --------------------------------------------------------------------------------------------
  static const newTicket = 'New ticket';
  static const create = 'Create';
  static const whatNeedsDoing = 'What needs to be done?';
  static const parentTicket = 'Its ticket';
  static const parentEpic = 'Epic';
  static const sprint = 'Sprint';
  static const backlog = 'None (the backlog)';
  static String running(String name) => '$name (running)';
  static String created(String key) => '$key created.';

  // ---- The editor ----------------------------------------------------------------------------------------------
  static const discardAsk = 'Discard your changes?';
  static const discardLine = 'What you wrote here is not saved.';
  static const discard = 'Discard';
  static const keepEditing = 'Keep editing';

  /// A description or comment with formatting (a rich document) opens read only: the phone writes plain text.
  static const formattedOnWeb = 'This text has formatting: edit it on the web.';
}
