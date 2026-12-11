// The meetings' texts (EXPERIENCE.md §12); the shared ones are in l10n/strings.dart. Texts the server sends (why a
// meeting cannot be joined, a host action refused) are shown as they come.

class Mt {
  Mt._();

  // ---- Where and who ---------------------------------------------------------------------------------------------
  static const meeting = 'Meeting';

  /// The conversation as the web's channelLabel writes it: "#hr-team", "🔒 board", a person's name; empty: not shown.
  static String where(String kind, String name) => switch (kind) {
    '' => '',
    'Direct' => name,
    'Private' => '🔒 $name',
    _ => '#$name',
  };
  static String meetingIn(String where) => where.isEmpty ? meeting : 'Meeting in $where';
  static String stageTitle(String where) => where.isEmpty ? meeting : 'Meeting · $where';
  static String startedBy(String name, int inside) => switch (inside) {
    0 => 'Started by $name · nobody inside yet',
    1 => 'Started by $name · 1 person inside',
    _ => 'Started by $name · $inside people inside',
  };
  static const you = 'You';
  static const someone = 'Someone';
  static String yours(String name) => '$name (you)';
  static String screenOf(String name) => '$name · screen';
  static String more(int count) => '+$count';

  // ---- Before going in -------------------------------------------------------------------------------------------
  static const join = 'Join';
  static const askToJoin = 'Ask to join';
  static const mute = 'Mute';
  static const unmute = 'Unmute';
  static const startCamera = 'Start camera';
  static const stopCamera = 'Stop camera';
  static const flip = 'Flip';
  static const flipCamera = 'Flip camera';
  static const audio = 'Audio';
  static const cameraStarting = 'Starting your camera…';
  static const cameraOff = 'Your camera is off.';
  static const cameraFailed = 'Your camera could not start. You can join without it.';
  static const cameraNone = 'No camera was found.';
  static const cameraBlocked = 'Camera access is off. Allow it in Settings to join with video.';
  static const micOn = 'Your microphone is on.';
  static const micOff = 'Your microphone is off.';
  static const micFailed = 'Your microphone could not start.';
  static const micBlocked = 'Microphone access is off. Allow it in Settings to speak in meetings.';
  static String couldNotJoin(String why) => why.isEmpty ? 'The meeting could not be joined.' : 'The meeting could not be joined: $why';

  // ---- The door --------------------------------------------------------------------------------------------------
  static const waiting = 'Waiting for a host to let you in.';
  static const turnedAway = 'A host did not let you in.';
  static const askAgain = 'Ask again';
  static const doorEnded = 'This meeting has ended.';

  // ---- The stage -------------------------------------------------------------------------------------------------
  static const minimise = 'Minimise';
  static const startVideo = 'Start video';
  static const stopVideo = 'Stop video';
  static const raise = 'Raise';
  static const lower = 'Lower';
  static const raiseHand = 'Raise hand';
  static const lowerYourHand = 'Lower your hand';
  static const react = 'React';
  static const sendReaction = 'Send a reaction';
  static String sendEmoji(String emoji) => 'Send $emoji';
  static const leave = 'Leave';
  static const chat = 'Chat';
  static const chatUnread = 'Chat, new messages';
  static String peopleCount(int count) => 'People $count';
  static const shareScreen = 'Share screen';
  static const stopSharing = 'Stop sharing';
  static const sharingYourScreen = 'You are sharing your screen.';
  static const lockMeeting = 'Lock meeting';
  static const lockLine = 'New people knock and wait';
  static const attendance = 'Attendance';

  // How a person is shown on the stage, for screen readers.
  static String tileLabel(String name, {required bool speaking, required bool muted, required bool hand, required String quality}) =>
      [name, if (speaking) 'speaking', if (muted) 'microphone off', if (hand) 'hand raised', if (quality.isNotEmpty) quality].join(', ');

  // ---- Connection ------------------------------------------------------------------------------------------------
  static const goodConnection = 'Good connection';
  static const weakConnection = 'Weak connection';
  static const lostConnection = 'Connection lost';
  static const unmeasured = 'Connection not measured yet';
  static const weak = 'Your connection is weak.';
  static const couldNotReconnect = 'Could not reconnect.';
  static const rejoin = 'Rejoin';

  // ---- Out of it -------------------------------------------------------------------------------------------------
  static const left = 'You left the meeting.';
  static const removed = 'A host removed you from the meeting.';
  static const ended = 'The meeting has ended.';
  static const elsewhere = 'You joined this meeting on another device.';
  static const lost = 'The connection to the meeting was lost.';

  // ---- Something did not work ------------------------------------------------------------------------------------
  static const micChangeFailed = 'The microphone could not be changed.';
  static const cameraChangeFailed = 'The camera could not be changed.';
  static const micOpenFailed = 'The microphone could not be opened.';
  static const cameraOpenFailed = 'The camera could not be opened.';
  static const handFailed = 'The hand could not be raised.';
  static const reactionFailed = 'The reaction could not be sent.';
  static const shareFailed = 'The screen could not be shared.';

  // ---- Audio -----------------------------------------------------------------------------------------------------
  static const speaker = 'Speaker';
  static const speakerLine = 'Even when a headset is connected.';
  static const phone = 'Phone';
  static const phoneLine = 'The earpiece, unless a headset is connected.';
  static const headset = 'Bluetooth or headphones';
  static const headsetLine = 'When one is connected; otherwise the speaker.';

  // ---- People ----------------------------------------------------------------------------------------------------
  static const host = 'Host';
  static String atTheDoor(int count) => 'At the door ($count)';
  static const letIn = 'Let in';
  static const turnAway = 'Turn away';
  static const letEveryoneIn = 'Let everyone in';
  static const muteEveryone = 'Mute everyone';
  static const lowerHand = 'Lower hand';
  static const remove = 'Remove';
  static String removeAsk(String name) => 'Remove $name from the meeting?';
  static const removeLine = 'They can come back unless the meeting is locked.';
  static String handOrder(int place) => 'Hand raised, $place';
  static String actionsFor(String name) => 'What to do with $name';
  static const micOnLabel = 'Microphone on';
  static const mutedLabel = 'Muted';
  static String asking(String name) => '$name is asking to join.';
  static const see = 'See';

  // ---- Attendance ------------------------------------------------------------------------------------------------
  static const noAttendance = 'Nobody has joined yet.';
  static const inItNow = 'In it now';
  static String attendee({required String joined, required String left, required String minutes, required int joins}) =>
      'Joined $joined · ${left.isEmpty ? inItNow : 'left $left'} · $minutes · ${joins == 1 ? 'once' : '$joins times'}';
  static String minutes(int minutes) {
    if (minutes < 1) return 'less than a minute';
    final hours = minutes ~/ 60;
    final rest = minutes % 60;
    if (hours == 0) return '$rest min';
    return rest == 0 ? '$hours h' : '$hours h $rest min';
  }

  static String download(String format) => 'Download $format';

  // ---- The meeting's chat (its card's thread) --------------------------------------------------------------------
  static const chatSoon = 'The chat opens in a moment…';
  static const edited = '(edited)';
  static const deleted = 'This message was deleted.';
  static const larger = 'Make larger';
  static const smaller = 'Make smaller';

  // ---- Android's ongoing notification (the channel "Ongoing meeting", EXPERIENCE.md §14) ----------------------------
  static const notificationChannel = 'Ongoing meeting';
  static const notificationText = 'Tap to return to the meeting.';
}
