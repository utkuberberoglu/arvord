import 'dart:async';

import 'package:flutter/foundation.dart';
import 'package:flutter/material.dart';
import 'package:local_auth/local_auth.dart';
import 'package:package_info_plus/package_info_plus.dart';
import 'package:url_launcher/url_launcher.dart';

import 'api/api_client.dart';
import 'api/models.g.dart';
import 'app_services.dart';
import 'auth/session.dart';
import 'auth/sign_in_screen.dart';
import 'company.dart';
import 'l10n/strings.dart';
import 'prefs.dart';
import 'shell/shell.dart';
import 'start/notify_ask_screen.dart';
import 'ui/theme.dart';
import 'ui/ui.dart';
import 'web/bridge.dart';

class BpmApp extends StatefulWidget {
  const BpmApp({super.key, required this.services});
  final AppServices services;

  @override
  State<BpmApp> createState() => _BpmAppState();
}

class _BpmAppState extends State<BpmApp> {
  final _guard = _Guard();

  @override
  void dispose() {
    _guard.dispose();
    super.dispose();
  }

  @override
  Widget build(BuildContext context) {
    final services = widget.services;
    return AppScope(
      services: services,
      child: MaterialApp(
        title: services.company.name,
        debugShowCheckedModeBanner: false,
        navigatorKey: services.navigation.rootKey,
        theme: buildTheme(services.company),
        themeMode: ThemeMode.light,
        home: _Gate(guard: _guard),
        // Over every screen, a meeting's too: the lock, and the cover in the app switcher.
        builder: (context, child) => ListenableBuilder(
          listenable: Listenable.merge([_guard, services.session, services.inCall]),
          builder: (context, _) {
            final signedIn = services.session.state == SessionState.signedIn;
            // Using the app anywhere is what keeps the person Available (Realtime.tellActive, at most once a minute).
            return Listener(
              onPointerDown: (_) => services.realtime.tellActive(),
              child: Stack(
                children: [
                  child!,
                  // Picture-in-picture shows the meeting while the app is "inactive": no cover then.
                  if (_guard.covered && signedIn && !services.inCall.value) const _Splash(),
                  if (_guard.locked && signedIn)
                    _Blocked(
                      title: S.locked(services.company.name),
                      text: '',
                      button: S.unlock,
                      onPressed: _guard.unlock,
                      secondary: S.signIn,
                      onSecondary: () {
                        _guard.locked = false;
                        unawaited(services.session.signOut());
                      },
                    ),
                ],
              ),
            );
          },
        ),
      ),
    );
  }
}

/// What covers every screen: the biometric lock (until the person unlocks) and the white cover while the app is in the
/// app switcher.
class _Guard extends ChangeNotifier {
  bool _locked = false;
  bool _covered = false;

  bool get locked => _locked;
  set locked(bool value) {
    if (_locked == value) return;
    _locked = value;
    notifyListeners();
  }

  bool get covered => _covered;
  set covered(bool value) {
    if (_covered == value) return;
    _covered = value;
    notifyListeners();
  }

  /// The phone's own prompt (Face ID, a fingerprint, the passcode); shown by itself once when the lock comes.
  Future<void> unlock() async {
    try {
      if (await LocalAuthentication().authenticate(localizedReason: S.unlockReason)) locked = false;
    } catch (_) {
      // stays locked; the person taps Unlock again or signs out
    }
  }
}

enum _Start { checking, noServer, unreachable, appTooOld, serverTooOld, address, ready }

/// The app's start and what it shows around everything (EXPERIENCE.md §2): the app's own server address first
/// (assets/settings.json; without a good one it only says what to fill in), the server's version (an app too old
/// or a server too old blocks), the server's address (missing on the server, or not the one this app was made with:
/// a notice, then on), then the session - Home when signed in, the sign-in screen otherwise; the biometric
/// lock on a cold start and after more than a minute away; a white cover in the app switcher; the live connection only
/// while the app is in front.
class _Gate extends StatefulWidget {
  const _Gate({required this.guard});
  final _Guard guard;

  @override
  State<_Gate> createState() => _GateState();
}

class _GateState extends State<_Gate> with WidgetsBindingObserver {
  late AppServices _services;
  _Start _start = _Start.checking;
  String _addressNotice = '';
  bool _addressSeen = false;
  bool _askNotify = false;
  DateTime? _awaySince;
  bool _begun = false;

  @override
  void initState() {
    super.initState();
    WidgetsBinding.instance.addObserver(this);
  }

  @override
  void didChangeDependencies() {
    super.didChangeDependencies();
    if (_begun) return;
    _begun = true;
    _services = AppServices.of(context);
    _services.session.addListener(_sessionChanged);
    unawaited(_check());
  }

  @override
  void dispose() {
    WidgetsBinding.instance.removeObserver(this);
    _services.session.removeListener(_sessionChanged);
    super.dispose();
  }

  Future<void> _check() async {
    if (_services.company.serverProblem != null) {
      setState(() => _start = _Start.noServer); // no server to ask: what to fill in, nothing else
      return;
    }
    setState(() => _start = _Start.checking);
    try {
      final info = InfoDto.fromJson(await _services.api.getObject('Info'));
      _services.info = info;
      final app = await PackageInfo.fromPlatform();
      if (_older(app.version, info.oldestApp)) {
        setState(() => _start = _Start.appTooOld);
        return;
      }
      if (info.bridge < Bridge.version) {
        setState(() => _start = _Start.serverTooOld);
        return;
      }
      final notice = _addressNoticeOf(info);
      if (notice != null && !_addressSeen) {
        setState(() {
          _addressNotice = notice;
          _start = _Start.address;
        });
        return;
      }
      await _services.push.init();
      final signedIn = await _services.session.restore();
      setState(() => _start = _Start.ready);
      if (signedIn && _services.prefs.flag(Prefs.biometricLock)) _lock();
    } on ApiException catch (e) {
      // A server without api/Info is older than this app.
      setState(() => _start = e.status == 404 ? _Start.serverTooOld : _Start.unreachable);
    }
  }

  // The server's one address (its Server:Address, user decision 2026-11-05) against the one this app was made with (the
  // build scripts write that same setting into company.json): missing on the server, or another one, the administrator
  // is to put it right. A debug build skips "another one": it reaches the developer's machine by another name.
  String? _addressNoticeOf(InfoDto info) {
    final address = info.address; // '' when the server has none
    if (address.isEmpty) return S.addressMissing;
    final server = Uri.tryParse(address);
    final built = _services.company.serverUrl;
    if (!kDebugMode && (server == null || !_services.company.owns(server))) {
      return S.addressDifferent(built.origin, address);
    }
    return null;
  }

  // "1.2.0" < "1.10.0": numbers part by part.
  static bool _older(String version, String oldest) {
    List<int> parts(String v) => v.split('+').first.split('.').map((p) => int.tryParse(p) ?? 0).toList();
    final a = parts(version), b = parts(oldest);
    for (var i = 0; i < 3; i++) {
      final x = i < a.length ? a[i] : 0, y = i < b.length ? b[i] : 0;
      if (x != y) return x < y;
    }
    return false;
  }

  void _sessionChanged() {
    final session = _services.session;
    if (session.state == SessionState.signedIn && !_services.prefs.flag(Prefs.notificationsAsked)) {
      unawaited(_maybeAskNotify());
    }
    if (mounted) setState(() {});
  }

  // Asked once, after the first sign-in, and only when the server sends pushes (EXPERIENCE.md §4).
  Future<void> _maybeAskNotify() async {
    try {
      final info = InfoDto.fromJson(await _services.api.getObject('Info'));
      if (info.push && _services.push.isAvailable && !await _services.push.isAllowed()) {
        setState(() => _askNotify = true);
      } else {
        await _services.prefs.set(Prefs.notificationsAsked, true);
      }
    } on ApiException {
      // asked another time
    }
  }

  @override
  void didChangeAppLifecycleState(AppLifecycleState state) {
    final signedIn = _services.session.state == SessionState.signedIn;
    switch (state) {
      case AppLifecycleState.resumed:
        widget.guard.covered = false;
        if (!signedIn) return;
        final away = _awaySince == null ? Duration.zero : DateTime.now().difference(_awaySince!);
        _awaySince = null;
        _services.realtime.start();
        _services.badges.refreshSoon();
        if (_services.prefs.flag(Prefs.biometricLock) && away > const Duration(minutes: 1)) _lock();
      case AppLifecycleState.inactive:
        widget.guard.covered = true;
      case AppLifecycleState.paused:
      case AppLifecycleState.hidden:
        _awaySince ??= DateTime.now();
        // In a meeting the live connection stays: a host still hears who knocks.
        if (!_services.inCall.value) _services.realtime.stop();
      case AppLifecycleState.detached:
        break;
    }
  }

  void _lock() {
    widget.guard.locked = true;
    unawaited(widget.guard.unlock());
  }

  @override
  Widget build(BuildContext context) {
    final company = _services.company;
    final Widget screen = switch (_start) {
      _Start.checking => const _Splash(),
      _Start.noServer => _Blocked(
        title: S.addressTitle,
        text: switch (company.serverProblem) {
          ServerUrlProblem.notAddress => S.appAddressNotAddress,
          ServerUrlProblem.notHttps => S.appAddressNotHttps,
          ServerUrlProblem.hasPath => S.appAddressHasPath,
          _ => S.appAddressMissing,
        },
      ),
      _Start.unreachable => _Blocked(text: S.cannotReach(company.name), button: S.tryAgain, onPressed: _check),
      _Start.appTooOld => _Blocked(
        title: S.updateRequiredTitle,
        text: S.updateRequired(company.name),
        button: company.storeUrl == null ? null : S.openStore,
        onPressed: () => launchUrl(Uri.parse(company.storeUrl!), mode: LaunchMode.externalApplication),
      ),
      _Start.serverTooOld => _Blocked(title: S.serverUpdateTitle, text: S.serverUpdate, button: S.tryAgain, onPressed: _check),
      _Start.address => _Blocked(
        title: S.addressTitle,
        text: _addressNotice,
        button: S.continueAnyway,
        onPressed: () {
          _addressSeen = true; // once per start: the app still works with the address it was made with
          unawaited(_check());
        },
      ),
      _Start.ready => switch (_services.session.state) {
        SessionState.signedIn when _askNotify => NotifyAskScreen(
          onDone: () async {
            await _services.prefs.set(Prefs.notificationsAsked, true);
            setState(() => _askNotify = false);
          },
        ),
        SessionState.signedIn => const Shell(),
        _ => SignInScreen(ended: _services.session.endedReason != null),
      },
    };
    return screen;
  }
}

/// The company's logo on white: the start, and the cover in the app switcher.
class _Splash extends StatelessWidget {
  const _Splash();

  @override
  Widget build(BuildContext context) => const ColoredBox(
    color: BpmTokens.surface,
    child: Center(child: _Logo(size: 96)),
  );
}

class _Logo extends StatelessWidget {
  const _Logo({required this.size});
  final double size;

  @override
  Widget build(BuildContext context) => ClipRRect(
    borderRadius: BorderRadius.circular(BpmTokens.radiusCard),
    child: Image.asset(
      'assets/company/logo.png',
      width: size,
      height: size,
      errorBuilder: (_, _, _) => EntityAvatar(icon: Icons.account_tree_rounded, size: size),
    ),
  );
}

/// A screen that stops the way: why, and what to do.
class _Blocked extends StatelessWidget {
  const _Blocked({this.title, required this.text, this.button, this.onPressed, this.secondary, this.onSecondary});
  final String? title;
  final String text;
  final String? button;
  final VoidCallback? onPressed;
  final String? secondary;
  final VoidCallback? onSecondary;

  @override
  Widget build(BuildContext context) {
    final theme = Theme.of(context).textTheme;
    return Scaffold(
      backgroundColor: BpmTokens.surface,
      body: SafeArea(
        child: Center(
          child: Padding(
            padding: const EdgeInsets.all(BpmTokens.xl),
            child: Column(
              mainAxisSize: MainAxisSize.min,
              children: [
                const _Logo(size: 72),
                const SizedBox(height: BpmTokens.xl),
                if (title != null) Text(title!, textAlign: TextAlign.center, style: theme.headlineMedium),
                if (text.isNotEmpty) ...[
                  const SizedBox(height: BpmTokens.sm),
                  Text(text, textAlign: TextAlign.center, style: theme.bodyMedium),
                ],
                if (button != null) ...[const SizedBox(height: BpmTokens.xl), FilledButton(onPressed: onPressed, child: Text(button!))],
                if (secondary != null) TextButton(onPressed: onSecondary, child: Text(secondary!)),
              ],
            ),
          ),
        ),
      ),
    );
  }
}
