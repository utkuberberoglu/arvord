// Notifications' texts (EXPERIENCE.md §10: under the avatar, opened from Me); the shared ones are in l10n/strings.dart. How
// a ticket notification is worded follows the web's notice-panel.ts (noticeTitle): what it is (Kind) is the server's, the
// words are here.

class N {
  N._();

  static String waiting(int count) => 'Waiting for you ($count)';
  static const newOnes = 'New updates';
  static const earlier = 'Earlier updates';
  static const empty = 'You are all caught up.';

  /// Me's row (Notifications under the avatar): what is in it.
  static String summary(int tasks, int updates) {
    final parts = [
      if (tasks > 0) tasks == 1 ? '1 task waiting' : '$tasks tasks waiting',
      if (updates > 0) updates == 1 ? '1 new update' : '$updates new updates',
    ];
    return parts.isEmpty ? empty : parts.join(' · ');
  }

  /// The avatar's words for a screen reader, after the person and their status.
  static String alerts(int count) => count == 1 ? '1 notification' : '$count notifications';
  static const showOlder = 'Show older';
  static const someone = 'Someone';

  /// What happened, between the actor's name and the ticket's key: "Ayse Kaya assigned you ERP-142".
  static String verb(String kind) => switch (kind) {
    'Assigned' => 'assigned you',
    'Mentioned' => 'mentioned you in',
    'Moved' => 'moved',
    'Changed' => 'changed',
    _ => 'commented on',
  };

  /// The start of the comment or description, as a quote.
  static String quoted(String text) => '“$text”';

  /// One row for a screen reader, in the order it is drawn.
  static String row({
    required bool isNew,
    required String actor,
    required String kind,
    required String key,
    required String title,
    required String text,
    required String when,
  }) => [if (isNew) 'New', '$actor ${verb(kind)} $key', if (title.isNotEmpty) title, if (text.isNotEmpty) text, when].join('. ');
}
