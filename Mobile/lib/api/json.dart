// What the generated models (models.g.dart) share.

/// A time with no value in an answer that always has one (never shown: the server always sends it).
final DateTime epoch = DateTime.fromMillisecondsSinceEpoch(0, isUtc: true);

/// A time as the server writes it (UTC, with its "Z"), kept as UTC; the screens show it in the phone's time zone.
DateTime? readTime(Object? value) => value is String ? DateTime.tryParse(value)?.toUtc() : null;
