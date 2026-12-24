// The process pages' texts (EXPERIENCE.md §8); the shared ones are in l10n/strings.dart.

class W {
  W._();

  static const newProcess = 'New process';
  static const refresh = 'Refresh';
  static const viewFlow = 'View flow';
  static const backHome = 'Back to Home';
  static const running = 'The process is running.';
  static const completed = 'The process is completed.';
  static const someoneElse = 'Someone else acted on this step first.';
  static const preparing = 'Preparing the file…';
  static const fileFailed = 'The file could not be made. Try again.';
  static const needsNewerApp = 'This page needs a newer version of the app.';
  static String sent(String action) => action.isEmpty ? 'Sent.' : '$action sent.';
  static String started(String process) => process.isEmpty ? 'The process started.' : '$process started.';
}
