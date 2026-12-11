import 'dart:async';
import 'dart:convert';
import 'dart:io';

import 'package:firebase_core/firebase_core.dart';
import 'package:firebase_messaging/firebase_messaging.dart';
import 'package:flutter/services.dart';
import 'package:flutter/widgets.dart';
import 'package:flutter_local_notifications/flutter_local_notifications.dart';
import 'package:package_info_plus/package_info_plus.dart';

import '../api/api_client.dart';
import '../auth/secure_store.dart';
import '../company.dart';

/// A push's data, as the server's PushNotes writes it: kind, thread, the ids, maybe a plain fallback, silent.
typedef PushData = Map<String, String>;

/// Push notifications on this phone (user decision 2026-10-28). Apple and Google carry only a content-free nudge; the
/// text is fetched from the company's server as the person (GET api/Me/PushText):
/// - iPhone: straight to Apple. The app's notification service extension (ios/NotificationService) fetches the text
///   before it shows; this side asks for permission, hands the token to the server, hears taps and removes what was
///   read elsewhere - through the app's own channel "bpm/push" (ios/Runner/AppDelegate.swift).
/// - Android: through Google's FCM, data only; this side (also in the background, `androidBackground`) fetches the text
///   and shows the notification itself, grouped per conversation / ticket, in three channels: Messages, Tasks, Tickets.
/// Silent pushes take away the notifications of a conversation read elsewhere, the notifications once read, a task done.
class Push {
  Push(this.company, this.api);

  final Company company;
  final ApiClient api;
  final _taps = StreamController<PushData>.broadcast();
  final _inFront = StreamController<PushData>.broadcast();
  final _silent = StreamController<PushData>.broadcast();
  static const _ios = MethodChannel('bpm/push');
  String? _token;
  bool _available = false;
  PushData? _pendingTap;

  /// A notification was tapped: where to go (Navigation.openPush).
  Stream<PushData> get taps => _taps.stream;

  /// The tap that opened the app, when nobody listened yet (the shell takes it once it is up).
  PushData? takePendingTap() {
    final tap = _pendingTap;
    _pendingTap = null;
    return tap;
  }

  void _tapped(PushData data) {
    if (_taps.hasListener) {
      _taps.add(data);
    } else {
      _pendingTap = data;
    }
  }

  /// A push came while the app is in front: the app shows its own banner (and updates the badge).
  Stream<PushData> get inFront => _inFront.stream;

  /// A silent push (read elsewhere, a task done): the badge is asked for again.
  Stream<PushData> get silent => _silent.stream;

  bool get isAvailable => _available;

  Future<void> init() async {
    if (Platform.isIOS) {
      _ios.setMethodCallHandler((call) async {
        final data = _dataOf(call.arguments);
        switch (call.method) {
          case 'onToken':
            _token = call.arguments as String?;
            await register();
          case 'onTap':
            _tapped(data);
          case 'onForeground':
            _inFront.add(data);
          case 'onSilent':
            _silent.add(data);
        }
      });
      _available = true;
      final launched = _dataOf(await _ios.invokeMethod<Object?>('launchData'));
      if (launched.isNotEmpty) _tapped(launched);
      return;
    }
    try {
      await Firebase.initializeApp();
    } catch (_) {
      return; // no google-services.json in this build: no pushes on Android
    }
    _available = true;
    await AndroidNotices.init(onTap: _tapped);
    FirebaseMessaging.onBackgroundMessage(androidBackground);
    FirebaseMessaging.onMessage.listen((message) async {
      final data = message.data.map((k, v) => MapEntry(k, v.toString()));
      if (data['silent'] == '1') {
        await AndroidNotices.clear(data);
        _silent.add(data);
      } else {
        _inFront.add(data);
      }
    });
    // The registration token (FCM HTTP v1 "token"): the server sends to it. The newer installation-id API is not used yet.
    // ignore: deprecated_member_use
    FirebaseMessaging.instance.onTokenRefresh.listen((token) async {
      _token = token;
      await register();
    });
    final opened = await AndroidNotices.launchData();
    if (opened != null) _tapped(opened);
  }

  /// The OS's own question (after the app's screen asked first, EXPERIENCE.md §4); true: allowed.
  Future<bool> askPermission() async {
    if (!_available) return false;
    if (Platform.isIOS) return (await _ios.invokeMethod<bool>('requestPermission')) ?? false;
    final android = AndroidNotices.plugin.resolvePlatformSpecificImplementation<AndroidFlutterLocalNotificationsPlugin>();
    return (await android?.requestNotificationsPermission()) ?? true;
  }

  Future<bool> isAllowed() async {
    if (!_available) return false;
    if (Platform.isIOS) return (await _ios.invokeMethod<bool>('isAllowed')) ?? false;
    final android = AndroidNotices.plugin.resolvePlatformSpecificImplementation<AndroidFlutterLocalNotificationsPlugin>();
    return (await android?.areNotificationsEnabled()) ?? false;
  }

  /// After every sign-in and start: this phone's token to the server (PUT api/Me/Devices).
  Future<void> register() async {
    if (!_available) return;
    try {
      // ignore: deprecated_member_use
      _token ??= Platform.isIOS ? await _ios.invokeMethod<String>('token') : await FirebaseMessaging.instance.getToken();
      if (_token == null) return;
      final info = await PackageInfo.fromPlatform();
      await api.put('Me/Devices', {
        'platform': Platform.isIOS ? 'iOS' : 'Android',
        'token': _token,
        'appVersion': '${info.version}+${info.buildNumber}',
      });
    } catch (_) {
      // tried again at the next start
    }
  }

  /// Before signing out: the server forgets this phone, and what it shows goes.
  Future<void> unregister() async {
    if (!_available) return;
    final token = _token;
    if (token != null) {
      try {
        await api.delete('Me/Devices/${Uri.encodeComponent(token)}');
      } catch (_) {
        // the server drops it itself once the session is over
      }
    }
    await clearAll();
    if (Platform.isAndroid) {
      try {
        // ignore: deprecated_member_use
        await FirebaseMessaging.instance.deleteToken();
      } catch (_) {}
    }
    _token = null;
  }

  /// iPhone: the session for the notification extension (null: signed out) - it fetches push texts with it.
  Future<void> shareSession({String? access, DateTime? accessUntil, String? refresh}) async {
    if (!Platform.isIOS) return;
    await _ios.invokeMethod<void>(
      'shareSession',
      refresh == null
          ? null
          : {
              'server': company.serverUrl.toString(),
              'access': access,
              'accessUntil': accessUntil?.toUtc().toIso8601String(),
              'refresh': refresh,
            },
    );
  }

  /// The number on the app's icon (iPhone; Android launchers count the notifications themselves).
  Future<void> setBadge(int count) async {
    if (Platform.isIOS && _available) await _ios.invokeMethod<void>('setBadge', count);
  }

  /// The notifications of a thread that was read here (the server tells the other phones itself).
  Future<void> clearThread(String thread) async {
    if (!_available) return;
    if (Platform.isIOS) {
      await _ios.invokeMethod<void>('removeDelivered', thread);
    } else {
      await AndroidNotices.clear({'thread': thread, 'kind': 'channel.read'});
    }
  }

  Future<void> clearAll() async {
    if (!_available) return;
    if (Platform.isIOS) {
      await _ios.invokeMethod<void>('removeAll');
    } else {
      await AndroidNotices.plugin.cancelAll();
    }
  }

  static PushData _dataOf(Object? value) => value is Map ? value.map((k, v) => MapEntry(k.toString(), v.toString())) : <String, String>{};
}

/// Android: a data push while the app is in the background or closed - its own isolate, so it reads the company, the
/// session and the server by itself.
@pragma('vm:entry-point')
Future<void> androidBackground(RemoteMessage message) async {
  WidgetsFlutterBinding.ensureInitialized();
  final data = message.data.map((k, v) => MapEntry(k, v.toString()));
  await AndroidNotices.init();
  if (data['silent'] == '1') {
    await AndroidNotices.clear(data);
    return;
  }
  final company = await Company.load();
  await AndroidNotices.show(data, await fetchText(company, data));
}

/// The text of an alert push, as the person - with the session in the secure store; null when there is nothing new.
Future<({String title, String body})?> fetchText(Company company, PushData data) async {
  final fallback = (title: company.name, body: data['fallback'] ?? '');
  final store = SecureStore();
  final kept = await store.read();
  if (kept.refresh == null) return null; // signed out on this phone
  final api = ApiClient(company);
  final tokens = _StoredTokens(api, store, kept.access, kept.refresh!);
  api.tokens = tokens;
  try {
    final text = await api.getObject('Me/PushText', {'kind': data['kind'], 'id': data['id']});
    if (text['isOpen'] == false) return null;
    return (title: (text['title'] as String?) ?? company.name, body: (text['body'] as String?) ?? '');
  } on ApiException catch (e) {
    return e.status == HttpStatus.forbidden || e.status == HttpStatus.notFound ? null : fallback;
  }
}

/// A refresh in the background isolate: with the stored refresh token, the new access token written back.
class _StoredTokens implements TokenSource {
  _StoredTokens(this.api, this.store, this.accessToken, this.refreshToken);
  final ApiClient api;
  final SecureStore store;
  @override
  String? accessToken;
  final String refreshToken;

  @override
  Future<bool> refresh() async {
    try {
      final answer = (await api.post('Auth/Refresh', {'refreshToken': refreshToken})) as Map<String, dynamic>;
      accessToken = answer['accessToken'] as String?;
      final until = DateTime.now().toUtc().add(Duration(seconds: (answer['expiresIn'] as num?)?.toInt() ?? 0));
      if (accessToken != null) await store.writeAccess(accessToken!, until);
      return accessToken != null;
    } catch (_) {
      return false;
    }
  }
}

/// Android's notifications, shown by the app itself: one channel per kind, grouped per thread, removed when read.
class AndroidNotices {
  static final plugin = FlutterLocalNotificationsPlugin();
  static bool _ready = false;

  static const _channels = {
    'message': AndroidNotificationChannel(
      'messages',
      'Messages',
      description: 'Direct messages, mentions and replies',
      importance: Importance.high,
    ),
    'task': AndroidNotificationChannel('tasks', 'Tasks', description: 'Tasks waiting for you', importance: Importance.high),
    'ticket': AndroidNotificationChannel(
      'tickets',
      'Tickets',
      description: 'Work tracking notifications',
      importance: Importance.defaultImportance,
    ),
    'test': AndroidNotificationChannel('tasks', 'Tasks', description: 'Tasks waiting for you', importance: Importance.high),
  };

  static Future<void> init({void Function(PushData data)? onTap}) async {
    if (_ready && onTap == null) return;
    await plugin.initialize(
      settings: const InitializationSettings(android: AndroidInitializationSettings('@drawable/ic_notification')),
      onDidReceiveNotificationResponse: (response) {
        final payload = response.payload;
        if (payload != null && onTap != null) onTap(_decode(payload));
      },
    );
    final android = plugin.resolvePlatformSpecificImplementation<AndroidFlutterLocalNotificationsPlugin>();
    for (final channel in _channels.values.toSet()) {
      await android?.createNotificationChannel(channel);
    }
    _ready = true;
  }

  static Future<PushData?> launchData() async {
    final details = await plugin.getNotificationAppLaunchDetails();
    final payload = details?.notificationResponse?.payload;
    return details?.didNotificationLaunchApp == true && payload != null ? _decode(payload) : null;
  }

  static Future<void> show(PushData data, ({String title, String body})? text) async {
    if (text == null) return;
    final channel = _channels[data['kind']] ?? _channels['task']!;
    final thread = data['thread'] ?? data['kind'] ?? 'bpm';
    await plugin.show(
      id: (data['id'] ?? thread).hashCode & 0x7fffffff,
      title: text.title,
      body: text.body,
      notificationDetails: NotificationDetails(
        android: AndroidNotificationDetails(
          channel.id,
          channel.name,
          channelDescription: channel.description,
          importance: channel.importance,
          priority: channel.importance == Importance.high ? Priority.high : Priority.defaultPriority,
          groupKey: thread,
          tag: thread,
          styleInformation: BigTextStyleInformation(text.body),
        ),
      ),
      payload: jsonEncode(data),
    );
  }

  /// A silent push: the notifications it is about go (a conversation read, the notifications read, a task done).
  static Future<void> clear(PushData data) async {
    final active =
        await plugin.resolvePlatformSpecificImplementation<AndroidFlutterLocalNotificationsPlugin>()?.getActiveNotifications() ?? [];
    for (final notice in active) {
      final payload = notice.payload == null ? const <String, String>{} : _decode(notice.payload!);
      final goes = switch (data['kind']) {
        'task.closed' => payload['stepId'] == data['stepId'],
        'notice.read' => payload['kind'] == 'ticket',
        _ => notice.tag == data['thread'] || payload['thread'] == data['thread'],
      };
      if (goes && notice.id != null) await plugin.cancel(id: notice.id!, tag: notice.tag);
    }
  }

  static PushData _decode(String payload) {
    try {
      return (jsonDecode(payload) as Map).map((k, v) => MapEntry(k.toString(), v.toString()));
    } catch (_) {
      return const {};
    }
  }
}
