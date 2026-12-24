// Me's texts (EXPERIENCE.md §13); the shared ones are in l10n/strings.dart.

class M {
  M._();

  static const administrator = 'Administrator';
  static const status = 'Status';
  static const yours = 'Yours';
  static const thisPhone = 'This phone';
  static const signOutHeader = 'Sign out';
  static const signOut = 'Sign out';
  static const signOutAsk = 'This phone gets no more notifications until you sign in again.';
  static const signOutEverywhere = 'Sign out everywhere';
  static const signOutEverywhereLine = 'Every browser and phone you are signed in on';
  static const signOutEverywhereAsk = 'You will be signed out on every browser and phone, this one too.';
  static const notifications = 'Push notifications';
  static const notificationsOn = 'On for this phone';
  static const notificationsOffLine = 'Off - you will not hear about new tasks and messages';
  static const notificationsUnavailable = 'This build of the app cannot get notifications.';
  static const turnOn = 'Turn on';
  static const sendTest = 'Send me a test notification';
  static const testSent = 'A test notification is on its way.';
  static const lock = 'Lock with Face ID or fingerprint';
  static const lockLine = 'When the app opens and after a minute away';
  static const lockConfirm = 'Confirm to turn on the lock';
  static const about = 'About';
  static const aboutApp = 'About this app';
  static const server = 'Server';
  static const version = 'Version';
  static const licenses = 'Open source licences';
  static const privacy = 'Privacy policy';

  // ---- Profile (profile_page.dart) -----------------------------------------------------------------------------
  static const profile = 'Profile';
  static const profileSettings = 'Profile settings';
  static const picture = 'Picture';
  static const pictureLine = 'Your picture is shown wherever you are: chat, tasks, processes, meetings. It is cut to a square from its middle and made small.';
  static const choosePicture = 'Choose a picture';
  static const takePicture = 'Take a picture';
  static const removePicture = 'Remove';
  static const pictureFailed = 'This picture could not be used; try another one.';
  static const aboutYou = 'About you';
  static const name = 'Name';
  static const email = 'E-mail';
  static const position = 'Position';
  static const keptByAdministrator = 'Your administrator keeps these up to date.';
  static const signIn = 'Sign-in';

  // ---- Yours (me_pages.dart) -----------------------------------------------------------------------------------
  static const myDelegations = 'My delegations';
  static const changePassword = 'Change password';
  static const twoStep = 'Two-step sign-in';
  static const on = 'On';
  static const off = 'Off';

  // ---- My delegations ------------------------------------------------------------------------------------------
  static const newDelegation = 'New delegation';
  static const noDelegations = 'You have no delegations.';
  static const delegationsLead = 'While a delegation runs, your delegates see your tasks and can do them; you still can too.';
  static const coversYou = 'Covers your tasks';
  static const youCover = 'You cover their tasks';
  static String delegationState(String state) => switch (state) {
    'Upcoming' => 'Upcoming',
    'Running' => 'Running',
    'Ended' => 'Ended',
    _ => state,
  };
  static String period(String from, String to) => 'From $from $to';
  static String untilEndOf(String day) => 'until the end of $day';
  static String until(String moment) => 'until $moment';
  static const endNow = 'End now';
  static const endAsk = 'End this delegation now?';
  static const endLine = 'Your delegates stop seeing your tasks. Its days so far stay on record.';
  static const removeAsk = 'Remove this delegation?';
  static const removeLine = 'It has not started yet; it goes as if it never was.';
  static const delegationEnded = 'The delegation has ended.';
  static const delegationRemoved = 'The delegation is removed.';
  static const delegationSaved = 'The delegation is saved.';
  static const fromDay = 'From';
  static const toDay = 'To';
  static const chooseDay = 'Choose a day';

  // ---- The delegates picker ------------------------------------------------------------------------------------
  static const delegates = 'Delegates';
  static const addDelegates = 'Add a person, position or department';
  static const noDelegate = 'No delegate yet.';
  static String delegatesSummary(int included, int denied) =>
      '${included == 1 ? '1 delegate' : '$included delegates'}${denied > 0 ? ' · $denied denied' : ''} · they can do your tasks too';

  // ---- Change password -----------------------------------------------------------------------------------------
  static const currentPassword = 'Current password';
  static const newPassword = 'New password';
  static const repeatPassword = 'Repeat the new password';
  static const passwordsDiffer = 'The two new passwords are not the same.';
  static const passwordLead = 'You stay signed in here; every other phone and browser is signed out.';
  static const passwordChanged = 'Password changed. Your other devices and browsers are signed out.';

  // ---- Two-step sign-in ----------------------------------------------------------------------------------------
  static const twoStepOffLead =
      'After your password, you also type a code from an authenticator app (Microsoft '
      'Authenticator, Google Authenticator or a similar app). Someone who learns your password still cannot sign in.';
  static const setUp = 'Set it up';
  static const setUpTitle = 'Set up two-step sign-in';
  static const stepApp = '1. Use an authenticator app';
  static const stepAppLine = 'Open in authenticator adds your account to the authenticator app on this phone.';
  static const openInAuthenticator = 'Open in authenticator';
  static const noAuthenticator = 'No authenticator app opened the link. Type the key in your app instead.';
  static const orTypeKey = 'Or type this key in the app:';
  static const copyKey = 'Copy key';
  static const stepCode = '2. Type the 6-digit code it shows';
  static const codeFromApp = 'Code from the app';
  static const yourPassword = 'Your password';
  static String twoStepOn(int left) => 'Two-step sign-in is on. ${left == 1 ? '1 recovery code is' : '$left recovery codes are'} left.';
  static const changeNeedsPassword = 'To change it, type your password.';
  static const newRecoveryCodes = 'New recovery codes';
  static const turnOff = 'Turn off';
  static const turnOffAsk = 'Turn off two-step sign-in?';
  static const turnOffLine = 'Your password alone signs you in again. You are signed out everywhere else.';
  static const turnedOff = 'Two-step sign-in is off. You were signed out everywhere else.';
  static const codesTitle = 'Recovery codes';
  static const codesTurnedOn =
      'Two-step sign-in is on, and you were signed out everywhere else. If you lose your phone, '
      "sign in with one of these codes instead of the app's code; each works once.";
  static const codesNew = 'The old codes no longer work. Each of these works once.';
  static const codesOnce = 'They are shown only now: keep them somewhere safe.';
  static const copyAll = 'Copy all';
  static const share = 'Share';
  static const savedCodes = 'I saved these codes';
  static const leaveCodesAsk = 'Leave without saving the codes?';
  static const leaveCodesLine = 'You will not see them again.';
  static const leave = 'Leave';
  static const stay = 'Stay';
}
