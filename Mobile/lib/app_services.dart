import 'dart:async';
import 'dart:math' as math;

import 'package:flutter/widgets.dart';

import 'api/api_client.dart';
import 'api/models.g.dart';
import 'auth/secure_store.dart';
import 'auth/session.dart';
import 'company.dart';
import 'people_photos.dart';
import 'prefs.dart';
import 'push/push.dart';
import 'realtime/realtime.dart';
import 'shell/navigation.dart';

/// The signed-in person as the menu knows them (GET api/Me): name, position, status, what they may open. Reloaded
/// after sign-in, on start and when they change their status.
class MeStore extends ChangeNotifier {
  MeStore(this.api);
  final ApiClient api;
  MeDto? me;

  Future<void> load() async {
    try {
      me = MeDto.fromJson(await api.getObject('Me'));
      notifyListeners();
    } on ApiException {
      // the screens say what is wrong; the menu keeps what it had
    }
  }

  Future<void> setAvailability(String availability) async {
    me = MeDto.fromJson(
      (await api.put('Me/Availability', SetAvailabilityRequest(availability: availability).toJson())) as Map<String, dynamic>,
    );
    notifyListeners();
  }

  void clear() {
    me = null;
    notifyListeners();
  }
}

/// The numbers (GET api/Me/Badge), refreshed after news - a few at a time (user decision 2026-10-29): on the avatar at
/// the top right the tasks waiting and the ticket notifications not read (Notifications is under it, not a tab); on the
/// Chat tab the unread messages that came since the person last opened it - opening the tab takes the number away; on the
/// app's icon all of them, as the server counts.
class Badges extends ChangeNotifier {
  Badges(this.api, this.push, this.prefs) : _chatSeen = prefs.number(Prefs.chatSeen);
  final ApiClient api;
  final Push push;
  final Prefs prefs;
  AppBadgeDto badge = AppBadgeDto();
  Timer? _soon;
  int _chatSeen;
  bool _onChat = false;

  /// On the avatar: what waits for the person and what they have not read about their tickets.
  int get alerts => badge.tasks + badge.notifications;

  /// On the Chat tab: the unread messages since the tab was last opened.
  int get chatNew => math.max(0, badge.chat - _chatSeen);

  /// The Chat tab is open (the shell says it): what is unread now has been seen.
  void chatOpen(bool open) {
    _onChat = open;
    if (open) _seeChat(badge.chat);
  }

  // Seen: on the tab, or read since (a lower number) - so the next message counts from there.
  void _seeChat(int seen) {
    if (_chatSeen == seen) return;
    _chatSeen = seen;
    unawaited(prefs.set(Prefs.chatSeen, seen));
    notifyListeners();
  }

  void refreshSoon() {
    _soon?.cancel();
    _soon = Timer(const Duration(milliseconds: 800), () => unawaited(refresh()));
  }

  Future<void> refresh() async {
    try {
      badge = AppBadgeDto.fromJson(await api.getObject('Me/Badge'));
      if (_onChat || badge.chat < _chatSeen) _seeChat(badge.chat);
      notifyListeners();
      await push.setBadge(badge.count);
    } on ApiException {
      // kept as it was
    }
  }

  void clear() {
    badge = AppBadgeDto();
    _seeChat(0);
    notifyListeners();
    unawaited(push.setBadge(0));
  }
}

/// What every screen reaches: the company, the server, the session, the live connection, pushes, the person, the
/// badges and where to go. Made once at start; read with `AppServices.of(context)`.
class AppServices {
  AppServices._(this.company, this.prefs, this.api, this.session, this.realtime, this.push, this.me, this.badges, this.navigation, this.photos);

  final Company company;
  final Prefs prefs;
  final ApiClient api;
  final Session session;
  final Realtime realtime;
  final Push push;
  final MeStore me;
  final Badges badges;
  final Navigation navigation;

  /// Everyone's picture: what the avatars are drawn from.
  final PeoplePhotos photos;

  /// What the server said at start (api/Info): its version, the oldest app, push on or off, the largest upload.
  InfoDto info = InfoDto(maxFileBytes: 10 * 1024 * 1024);

  /// The person is in a meeting on this phone (meetings/MeetingCall): the live connection stays open in the background
  /// (a host hears knocks), and the app-switcher cover stays off (picture-in-picture shows the meeting).
  final inCall = ValueNotifier<bool>(false);

  static Future<AppServices> create({required String userAgent}) async {
    final company = await Company.load();
    final prefs = await Prefs.load();
    final api = ApiClient(company, userAgent: userAgent);
    final store = SecureStore();
    await store.forgetAfterReinstall(prefs.isFirstStart);
    final session = Session(api, store);
    final push = Push(company, api);
    final services = AppServices._(
      company,
      prefs,
      api,
      session,
      Realtime(api),
      push,
      MeStore(api),
      Badges(api, push, prefs),
      Navigation(company),
      PeoplePhotos(api, company),
    );
    services._wire();
    return services;
  }

  void _wire() {
    session.onSignedIn = () async {
      realtime.start();
      await Future.wait([me.load(), badges.refresh(), push.register(), photos.load()]);
    };
    session.onTokens = (access, until, refresh) => push.shareSession(access: access, accessUntil: until, refresh: refresh);
    session.onRenewed = push.register;
    session.beforeSignOut = () async {
      await push.unregister();
    };
    session.afterSignOut = () async {
      realtime.stop();
      me.clear();
      badges.clear();
      photos.clear();
      // What this phone kept of the person: unsent chat drafts.
      await prefs.set(Prefs.chatDrafts, null);
      await navigation.forgetPages();
    };
    // The numbers move with the news that change them.
    realtime.news.listen((news) {
      if (const {
        'task.opened',
        'task.closed',
        'notify',
        'channel.read',
        'message.added',
        'notice',
        'notice.read',
        'mentioned',
      }.contains(news.type)) {
        badges.refreshSoon();
      }
    });
    realtime.reopened.listen((_) {
      badges.refreshSoon();
      unawaited(photos.load());
    });
    // Someone's picture changed: every avatar takes it.
    realtime.on('person.photo').listen((_) => unawaited(photos.load()));
    push.silent.listen((_) => badges.refreshSoon());
  }

  static AppServices of(BuildContext context) => context.dependOnInheritedWidgetOfExactType<AppScope>()!.services;
}

class AppScope extends InheritedWidget {
  const AppScope({super.key, required this.services, required super.child});
  final AppServices services;

  @override
  bool updateShouldNotify(AppScope oldWidget) => services != oldWidget.services;
}
