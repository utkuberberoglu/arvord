import 'dart:async';
import 'dart:convert';

import 'package:flutter/widgets.dart';

import '../api/models.g.dart';
import '../app_services.dart';
import '../auth/session.dart';
import '../prefs.dart';
import '../realtime/realtime.dart';
import 'chat_api.dart';

/// The chat's shared state for the signed-in person - one per app, made the first time a chat screen asks
/// (`ChatHub.of`): the calls, who the person is, the reactions the server offers, who is online and how (the last
/// ChatDto's presence, then the "presence" news), the people to write to or mention (fetched once), the drafts, and the
/// conversation on screen. All of it goes when the person signs out.
class ChatHub extends ChangeNotifier {
  ChatHub._(this._services) : api = ChatApi(_services.api), drafts = ChatDrafts(_services.prefs) {
    _services.realtime.on('presence').listen(_presenceChanged);
    _services.session.addListener(_sessionChanged);
  }

  static final _hubs = Expando<ChatHub>('chat');

  static ChatHub of(BuildContext context) {
    final services = AppServices.of(context);
    return _hubs[services] ??= ChatHub._(services);
  }

  final AppServices _services;
  final ChatApi api;

  /// The largest file an attachment may be (the server's, api/Info).
  int get maxFileBytes => _services.info.maxFileBytes;
  final ChatDrafts drafts;

  /// The conversation the person is looking at (null: none): its pushes need no banner while it is on screen.
  final onScreen = ValueNotifier<String?>(null);

  String _userId = '';
  List<String> _reactions = const [];
  Map<String, String> _presence = {};
  Future<ChatPickerDto>? _picker;
  List<FlowAssigneeDto> _people = const [];
  Map<String, String> _details = const {};

  String get userId => _userId.isNotEmpty ? _userId : (_services.session.userId ?? '');

  /// The reactions offered (the server's one palette, MessageText.Palette).
  List<String> get reactions => _reactions;

  /// Everyone the person can write to or mention (empty until the picker came).
  List<FlowAssigneeDto> get people => _people;

  /// Takes what every chat answer carries: who the person is, the palette, who is online.
  void take(ChatDto chat) {
    _userId = chat.userId;
    _presence = Map.of(chat.presence);
    offer(chat.reactions);
  }

  /// The reactions to offer - the server's one palette, which a meeting's answer carries too (MeetingDto.reactions).
  void offer(List<String> reactions) {
    _reactions = reactions;
    notifyListeners();
  }

  /// Available, Busy, Away or Offline - the person's own from Me.
  String presenceOf(String? personId) {
    if (personId == null) return 'Offline';
    if (personId == userId) {
      final own = _services.me.me?.availability ?? '';
      return own.isEmpty ? 'Available' : own;
    }
    return _presence[personId] ?? 'Offline';
  }

  /// A person's position as the pickers show it ('' until the picker came, or when they have none).
  String detailOf(String? personId) => _details[personId] ?? '';

  /// The people to write to or mention and a private channel's possible list - fetched once; asked again after a
  /// failure.
  Future<ChatPickerDto> picker() => _picker ??= _loadPicker();

  Future<ChatPickerDto> _loadPicker() async {
    try {
      final picker = await api.picker();
      _people = picker.people.where((p) => p.userId != null).toList();
      _details = {for (final p in _people) p.userId!: p.detail};
      notifyListeners();
      return picker;
    } catch (_) {
      _picker = null;
      rethrow;
    }
  }

  void _presenceChanged(News news) {
    final statuses = news.data['statuses'];
    if (statuses is! Map) return;
    statuses.forEach((id, status) {
      if (status is String && status != 'Offline') {
        _presence['$id'] = status;
      } else {
        _presence.remove('$id');
      }
    });
    notifyListeners();
  }

  void _sessionChanged() {
    if (_services.session.state == SessionState.signedIn) return;
    _userId = '';
    _reactions = const [];
    _presence = {};
    _picker = null;
    _people = const [];
    _details = const {};
    onScreen.value = null;
    unawaited(drafts.clear());
    notifyListeners();
  }
}

/// What was being written in a conversation: the text and the people chosen after "@" in it ("@Name" -> their Id).
class Draft {
  const Draft(this.text, this.mentions);
  final String text;
  final Map<String, String> mentions;
}

/// The drafts, kept on this phone until they are sent - one Prefs value with the person's Id in it, so someone else
/// signing in on the phone never sees them; signing out takes them all.
class ChatDrafts {
  ChatDrafts(this._prefs);
  final Prefs _prefs;

  static const _key = Prefs.chatDrafts;

  Draft? of(String userId, String conversation) {
    final kept = _read(userId)[conversation];
    if (kept is! Map) return null;
    final mentions = kept['mentions'];
    return Draft(
      kept['text'] is String ? kept['text'] as String : '',
      mentions is Map ? mentions.map((name, id) => MapEntry('$name', '$id')) : const {},
    );
  }

  /// Keeps the draft (null or blank: forgets it).
  Future<void> keep(String userId, String conversation, Draft? draft) {
    final all = _read(userId);
    if (draft == null || draft.text.trim().isEmpty) {
      all.remove(conversation);
    } else {
      all[conversation] = {'text': draft.text, 'mentions': draft.mentions};
    }
    return _prefs.set(_key, all.isEmpty ? null : jsonEncode({'user': userId, 'drafts': all}));
  }

  Future<void> clear() => _prefs.set(_key, null);

  Map<String, Object?> _read(String userId) {
    try {
      final kept = jsonDecode(_prefs.text(_key) ?? '{}');
      if (kept is! Map || kept['user'] != userId || kept['drafts'] is! Map) return {};
      return Map<String, Object?>.from(kept['drafts'] as Map);
    } on FormatException {
      return {};
    }
  }
}
