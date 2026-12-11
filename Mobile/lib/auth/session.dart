import 'dart:async';

import 'package:flutter/foundation.dart';

import '../api/api_client.dart';
import '../api/models.g.dart';
import 'secure_store.dart';

enum SessionState { unknown, signedOut, signedIn }

/// The answer of the password step: signed in, or the two-step code is asked (Ticket goes with it).
class SignInStep {
  const SignInStep({this.codeTicket});
  final String? codeTicket;
  bool get needsCode => codeTicket != null;
}

/// Who is signed in on this phone (user decision 2026-10-27: our own sign-in; the app signs in with `app: true` and
/// keeps the refresh token in the secure store). The access token lives in memory (and in the store for the
/// background push handlers); a 401 refreshes it once for everyone who is waiting. When the refresh is refused the
/// session has ended (signed out everywhere, password changed, too long away): the sign-in screen says so.
class Session extends ChangeNotifier implements TokenSource {
  Session(this.api, this.store) {
    api.tokens = this;
  }

  final ApiClient api;
  final SecureStore store;

  SessionState state = SessionState.unknown;
  String? userId;
  String? _access;
  DateTime? _accessUntil;
  String? _refresh;

  /// Why the sign-in screen is shown (null: a plain sign-in).
  String? endedReason;

  /// Hooks for what must happen around signing in and out (the device row, the caches) - set by the app.
  Future<void> Function()? onSignedIn;
  Future<void> Function()? beforeSignOut;
  Future<void> Function()? afterSignOut;

  /// The session was renewed under a new security stamp (password, two-step sign-in): the device's push row must be
  /// written again under it, or the server stops pushing to this phone.
  Future<void> Function()? onRenewed;

  /// The tokens changed (null refresh: signed out) - the iPhone's notification extension gets its copy.
  Future<void> Function(String? access, DateTime? accessUntil, String? refresh)? onTokens;

  Future<bool>? _refreshing;
  Timer? _timer;

  @override
  String? get accessToken => _access;

  /// The token for someone else who asks (the WebView's pages through the bridge): a fresh one, never the refresh token.
  Future<({String token, String userId, int expiresIn})?> tokenForPage() async {
    if (_access == null || _accessUntil == null || _accessUntil!.difference(DateTime.now().toUtc()) < const Duration(minutes: 2)) {
      if (!await refresh()) return null;
    }
    return (token: _access!, userId: userId ?? '', expiresIn: _accessUntil!.difference(DateTime.now().toUtc()).inSeconds);
  }

  /// At start: a session from the store, refreshed; false: sign in.
  Future<bool> restore() async {
    final kept = await store.read();
    _refresh = kept.refresh;
    userId = kept.userId;
    if (_refresh == null) {
      _set(SessionState.signedOut);
      return false;
    }
    final ok = await refresh();
    if (ok) await onSignedIn?.call();
    return ok;
  }

  Future<SignInStep> signIn(String email, String password) async {
    final answer = SignInDto.fromJson(
      (await api.post('Auth/SignIn', SignInRequest(email: email, password: password, app: true).toJson())) as Map<String, dynamic>,
    );
    if (answer.needsCode) return SignInStep(codeTicket: answer.ticket);
    await _keep(answer);
    return const SignInStep();
  }

  Future<void> code(String ticket, String code) async {
    final answer = SignInDto.fromJson(
      (await api.post('Auth/SignIn/Code', TwoFactorSignInRequest(ticket: ticket, code: code).toJson())) as Map<String, dynamic>,
    );
    await _keep(answer);
  }

  /// A change that renewed the session (password, two-step) gives its new tokens.
  Future<void> renewed(SignInDto answer) async {
    if (answer.accessToken.isEmpty) return;
    await _store(answer);
    await onRenewed?.call();
  }

  @override
  Future<bool> refresh() {
    return _refreshing ??= _doRefresh().whenComplete(() => _refreshing = null);
  }

  Future<bool> _doRefresh() async {
    final token = _refresh;
    if (token == null) return false;
    try {
      final answer = SignInDto.fromJson(
        (await api.post('Auth/Refresh', RefreshRequest(refreshToken: token).toJson())) as Map<String, dynamic>,
      );
      await _store(answer);
      _set(SessionState.signedIn);
      return true;
    } on ApiException catch (e) {
      // Offline: keep the session; anything the server refused ends it.
      if (e.isOffline || e.status == 408 || e.status >= 500) return _access != null;
      await _end(reason: 'ended');
      return false;
    }
  }

  Future<void> signOut({bool everywhere = false}) async {
    await beforeSignOut?.call();
    try {
      if (everywhere) {
        await api.post('Auth/SignOutEverywhere');
      } else if (_refresh != null) {
        await api.post('Auth/SignOut', RefreshRequest(refreshToken: _refresh).toJson());
      }
    } on ApiException {
      // Signed out here anyway.
    }
    await _end();
  }

  Future<void> _keep(SignInDto answer) async {
    await _store(answer);
    endedReason = null;
    _set(SessionState.signedIn);
    await onSignedIn?.call();
  }

  Future<void> _store(SignInDto answer) async {
    _access = answer.accessToken;
    _accessUntil = DateTime.now().toUtc().add(Duration(seconds: answer.expiresIn));
    if (answer.refreshToken.isNotEmpty) _refresh = answer.refreshToken;
    userId = answer.userId ?? userId;
    await store.write(refresh: _refresh!, access: _access!, accessUntil: _accessUntil!, userId: userId ?? '');
    await onTokens?.call(_access, _accessUntil, _refresh);
    // A minute before it ends, a new one (the WebView's pages ask for their own through the bridge).
    _timer?.cancel();
    final inTime = Duration(seconds: answer.expiresIn) - const Duration(minutes: 1);
    if (inTime > Duration.zero) _timer = Timer(inTime, () => unawaited(refresh()));
  }

  Future<void> _end({String? reason}) async {
    final wasIn = state == SessionState.signedIn;
    _timer?.cancel();
    _access = null;
    _accessUntil = null;
    _refresh = null;
    userId = null;
    await store.clear();
    await onTokens?.call(null, null, null);
    await afterSignOut?.call();
    endedReason = reason != null && wasIn ? reason : null;
    _set(SessionState.signedOut);
  }

  void _set(SessionState next) {
    if (state == next) return;
    state = next;
    notifyListeners();
  }
}
