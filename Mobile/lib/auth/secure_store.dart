import 'package:flutter_secure_storage/flutter_secure_storage.dart';

/// The session's secrets on the phone (Keychain / Keystore): "after first unlock, this device only", so a push handled
/// in the background can still read them; never in a backup, never on another phone. Nothing else is kept here. (The
/// iPhone's notification extension gets its own copy: Push.shareSession.)
class SecureStore {
  SecureStore()
    : _storage = const FlutterSecureStorage(
        iOptions: IOSOptions(accessibility: KeychainAccessibility.first_unlock_this_device),
        aOptions: AndroidOptions(),
      );

  final FlutterSecureStorage _storage;

  static const _refresh = 'bpm.refresh';
  static const _access = 'bpm.access';
  static const _accessUntil = 'bpm.accessUntil';
  static const _user = 'bpm.user';
  static const _installed = 'bpm.installed';

  Future<({String? refresh, String? access, DateTime? accessUntil, String? userId})> read() async {
    final values = await _storage.readAll();
    return (
      refresh: values[_refresh],
      access: values[_access],
      accessUntil: DateTime.tryParse(values[_accessUntil] ?? ''),
      userId: values[_user],
    );
  }

  Future<void> write({required String refresh, required String access, required DateTime accessUntil, required String userId}) async {
    await _storage.write(key: _refresh, value: refresh);
    await _storage.write(key: _access, value: access);
    await _storage.write(key: _accessUntil, value: accessUntil.toUtc().toIso8601String());
    await _storage.write(key: _user, value: userId);
  }

  Future<void> writeAccess(String access, DateTime accessUntil) async {
    await _storage.write(key: _access, value: access);
    await _storage.write(key: _accessUntil, value: accessUntil.toUtc().toIso8601String());
  }

  Future<void> clear() async {
    for (final key in [_refresh, _access, _accessUntil, _user]) {
      await _storage.delete(key: key);
    }
  }

  /// iOS keeps the keychain after the app is removed: on the first start after an install, what is left is wiped.
  Future<void> forgetAfterReinstall(bool firstStart) async {
    if (firstStart) await clear();
    await _storage.write(key: _installed, value: '1');
  }
}
