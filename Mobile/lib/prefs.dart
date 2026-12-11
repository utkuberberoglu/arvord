import 'dart:convert';
import 'dart:io';

import 'package:path_provider/path_provider.dart';

/// This phone's small choices (not secrets, not the person's data): the notification ask was shown, the biometric
/// lock is on, which chat sections are folded. One JSON file in the app's own folder; a lost file only means the
/// defaults again.
class Prefs {
  Prefs._(this._file, this._values);

  final File _file;
  final Map<String, Object?> _values;

  static Future<Prefs> load() async {
    final folder = await getApplicationSupportDirectory();
    final file = File('${folder.path}/prefs.json');
    Map<String, Object?> values = {};
    try {
      if (await file.exists()) values = (jsonDecode(await file.readAsString()) as Map).cast<String, Object?>();
    } catch (_) {
      values = {};
    }
    return Prefs._(file, values);
  }

  /// No file yet: this is the first start since the app was installed.
  bool get isFirstStart => !_values.containsKey('started');

  bool flag(String key) => _values[key] == true;
  String? text(String key) => _values[key] as String?;
  int number(String key) => (_values[key] as num?)?.toInt() ?? 0;
  List<String> list(String key) => ((_values[key] as List?) ?? const []).whereType<String>().toList();

  Future<void> set(String key, Object? value) async {
    if (value == null) {
      _values.remove(key);
    } else {
      _values[key] = value;
    }
    _values['started'] = true;
    try {
      await _file.writeAsString(jsonEncode(_values));
    } catch (_) {
      // kept in memory for this run
    }
  }

  static const notificationsAsked = 'notificationsAsked';
  static const biometricLock = 'biometricLock';
  static const chatFolded = 'chatFolded';
  static const chatDrafts = 'chatDrafts';
  static const chatSeen = 'chatSeen';
}
