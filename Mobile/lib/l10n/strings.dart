// Every text the app shows, in English (the UI language; user decision 2026-09-28) - one place per area so a
// translation can come later without hunting through screens. This file holds the shared ones (start, sign-in, the
// shell, errors); each area keeps its own next to it (home_strings.dart, chat_strings.dart, ...). Texts the server
// sends (validation, lockout, "waits for", "nobody can act") are shown as they come.

class S {
  S._();

  // ---- Start -----------------------------------------------------------------------------------------------------
  static String cannotReach(String company) => "Cannot reach $company's server. Check your connection.";
  static const tryAgain = 'Try again';
  static const updateRequiredTitle = 'Update required';
  static String updateRequired(String company) =>
      "This version of the app no longer works with $company's server. Install the latest version.";
  static const openStore = 'Open store';
  static const serverUpdateTitle = 'The server needs an update';
  static const serverUpdate = 'This app needs a newer server. Ask your administrator to update it.';
  static const addressTitle = "The server's address";
  static const addressMissing =
      "The server's address is not set. Ask your administrator to fill in Server:Address in the server's appsettings.json.";
  static String addressDifferent(String built, String server) =>
      'This app was made for $built, but the server says its address is $server. Ask your administrator for the app made '
      'with the right address.';
  static const continueAnyway = 'Continue';
  // the app's own address, Mobile/assets/settings.json → serverUrl (a developer's or the company's mistake)
  static const appAddressMissing =
      'This app has no server address. Fill in serverUrl in Mobile/assets/settings.json (e.g. https://arvord.acme.com) '
      'and build the app again.';
  static const appAddressNotAddress =
      'The server address in Mobile/assets/settings.json is not an address like https://arvord.acme.com.';
  static const appAddressNotHttps = 'The server address in Mobile/assets/settings.json must start with https://.';
  static const appAddressHasPath =
      'The server address in Mobile/assets/settings.json is a name only, like https://arvord.acme.com: no path after it.';
  static String locked(String company) => '$company is locked';
  static const unlock = 'Unlock';
  static const unlockReason = 'Unlock to see your work';

  // ---- Sign in ---------------------------------------------------------------------------------------------------
  static const signInLead = 'Sign in with your work e-mail.';
  static const workEmail = 'Work e-mail';
  static const password = 'Password';
  static const showPassword = 'Show password';
  static const hidePassword = 'Hide password';
  static const signIn = 'Sign in';
  static const forgotPassword = 'Forgot your password? Ask your administrator for a sign-in link.';
  static const twoStepTitle = 'Two-step sign-in';
  static const twoStepLead = 'Type the 6-digit code from your authenticator app.';
  static const code = 'Code';
  static const recoveryCode = 'Recovery code';
  static const useRecoveryCode = 'Use a recovery code instead';
  static const useAuthenticator = 'Use the authenticator code instead';
  static const verify = 'Verify';
  static const sessionEnded = 'Your session ended. Sign in again.';

  // ---- Notification ask ------------------------------------------------------------------------------------------
  static const notifyTitle = 'Get notified when work needs you';
  static const notifyTasks = 'Tasks waiting for you';
  static const notifyMessages = 'Direct messages and mentions';
  static const notifyTickets = 'Ticket updates';
  static const notifyTurnOn = 'Turn on notifications';
  static const notNow = 'Not now';

  // ---- Shell -----------------------------------------------------------------------------------------------------
  static const home = 'Home';
  static const processes = 'Processes';
  static const chat = 'Chat';
  static const notifications = 'Notifications';
  static const search = 'Search';
  static String meButton(String name, String status) => 'Me, $name, $status';
  static const back = 'Back';
  static const close = 'Close';
  static const cancel = 'Cancel';
  static const done = 'Done';
  static const more = 'More';
  static const save = 'Save';
  static const remove = 'Remove';
  static const copied = 'Copied.';
  static const clear = 'Clear';
  static const share = 'Share';

  // ---- Picking a person, position or department (ui/widgets/assignee_picker.dart) ---------------------------------
  static const searchTargets = 'Search people, positions, departments';
  static String anyName(String text) => 'Any name with “$text”';
  static String nobodyMatches(String text) => 'Nobody matches “$text”.';
  static const noChoices = 'There is nobody to choose.';
  static String moreMatches(int count) => '$count more — keep typing';
  static const deny = 'Deny';
  static const denied = 'Denied';
  static String denyLabel(String name) => 'Deny $name: their people cannot act, even when a position or department above names them';
  static String removeLabel(String name) => 'Remove $name';

  /// A target's kind (the web's assignee-picker.ts KINDS) and the group it is listed in.
  static String kind(String type) => switch (type) {
    'User' => 'Person',
    'Position' => 'Position',
    'Department' => 'Department',
    _ => type,
  };
  static String kindGroup(String type) => switch (type) {
    'User' => 'People',
    'Position' => 'Positions',
    'Department' => 'Departments (anyone in it)',
    _ => type,
  };

  // ---- Mentions and pictures (ui/widgets/mentions.dart, picture_viewer.dart) ---------------------------------------
  static const peopleToMention = 'People to mention';
  static const someone = 'Someone';
  static String mentionOf(String name) => 'Mention, $name';
  static const edited = '(edited)';
  static const pictureFailed = 'The picture could not be shown.';
  static String picture(String name) => 'Picture $name';

  // ---- Rich text (ui/widgets/rich_text_view.dart) -------------------------------------------------------------------
  /// A picture the text shows whose file is no longer on the ticket.
  static const imageRemoved = 'Image removed';

  // ---- System states ---------------------------------------------------------------------------------------------
  static const offline = "You're offline. What you see may be out of date.";
  static const reconnecting = 'Reconnecting…';
  static const serverError = 'Something went wrong on the server. Try again.';
  static const notFound = 'This no longer exists.';
  static const forbidden = 'You cannot see this.';
  static const offlineShort = "You're offline.";
  static const timedOut = 'The server took too long to answer. Try again.';
  static const couldNotOpen = 'This page could not be opened.';
  static const notificationsOff = 'Notifications are off for this app. Turn them on in Settings.';
  static const openSettings = 'Open Settings';

  // ---- Statuses (the server's words, shown as pills) -------------------------------------------------------------
  static String status(String status) => switch (status) {
    'Running' => 'Running',
    'Pending' => 'Pending',
    'Stuck' => 'Stuck',
    'Completed' => 'Completed',
    'Cancelled' => 'Cancelled',
    'Stopped' => 'Stopped',
    _ => status,
  };

  static String presence(String status) => switch (status) {
    'Available' => 'Available',
    'Busy' => 'Busy',
    'Away' => 'Away',
    _ => 'Offline',
  };

  static String processNo(int number) => 'No. $number';
}
