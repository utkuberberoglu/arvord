import 'package:intl/intl.dart';

/// Dates and times as people read them, in the phone's own locale and time zone (the server sends UTC with its "Z").
class Format {
  Format._();

  static String _locale() => Intl.getCurrentLocale();

  /// "10:42", "Yesterday", "Mon", "27 Oct", "27 Oct 2025" - for lists (one line, never wraps).
  static String when(DateTime? time, {DateTime? now}) {
    if (time == null) return '';
    final local = time.toLocal();
    final today = (now ?? DateTime.now());
    final days = DateTime(today.year, today.month, today.day).difference(DateTime(local.year, local.month, local.day)).inDays;
    if (days == 0) return DateFormat.Hm(_locale()).format(local);
    if (days == 1) return 'Yesterday';
    if (days < 7 && days > 0) return DateFormat.E(_locale()).format(local);
    if (local.year == today.year) return DateFormat.MMMd(_locale()).format(local);
    return DateFormat.yMMMd(_locale()).format(local);
  }

  /// "27 Oct, 10:42" (or with the year when it is not this year).
  static String dateTime(DateTime? time) {
    if (time == null) return '—';
    final local = time.toLocal();
    final pattern = local.year == DateTime.now().year ? DateFormat.MMMd(_locale()) : DateFormat.yMMMd(_locale());
    return '${pattern.format(local)}, ${DateFormat.Hm(_locale()).format(local)}';
  }

  /// "Tuesday, 28 October" (Home's date).
  static String longDay(DateTime time) => DateFormat.MMMMEEEEd(_locale()).format(time.toLocal());

  /// "27 Oct" or "27 Oct 2025".
  static String day(DateTime? time) {
    if (time == null) return '—';
    final local = time.toLocal();
    return (local.year == DateTime.now().year ? DateFormat.MMMd(_locale()) : DateFormat.yMMMd(_locale())).format(local);
  }

  /// A day line in a conversation: "Today", "Yesterday", "Monday, 27 Oct".
  static String dayLine(DateTime time) {
    final local = time.toLocal();
    final today = DateTime.now();
    final days = DateTime(today.year, today.month, today.day).difference(DateTime(local.year, local.month, local.day)).inDays;
    if (days == 0) return 'Today';
    if (days == 1) return 'Yesterday';
    return DateFormat.MMMEd(_locale()).format(local);
  }

  static String time(DateTime? time) => time == null ? '' : DateFormat.Hm(_locale()).format(time.toLocal());

  /// How long something has waited: "5m", "3h", "2d".
  static String waited(DateTime? since, {DateTime? now}) {
    if (since == null) return '';
    final span = (now ?? DateTime.now().toUtc()).difference(since.toUtc());
    if (span.inMinutes < 1) return 'now';
    if (span.inHours < 1) return '${span.inMinutes}m';
    if (span.inDays < 1) return '${span.inHours}h';
    return '${span.inDays}d';
  }

  /// A duration as the web writes it (dom.ts durationText): "24h", "1h 30m", "45m".
  static String duration(Duration span) {
    final hours = span.inHours;
    final minutes = span.inMinutes % 60;
    if (hours == 0) return '${minutes}m';
    return minutes == 0 ? '${hours}h' : '${hours}h ${minutes}m';
  }
}
