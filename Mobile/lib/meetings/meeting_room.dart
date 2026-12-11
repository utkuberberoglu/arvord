import 'dart:async';
import 'dart:convert';

import 'package:flutter/foundation.dart';
import 'package:livekit_client/livekit_client.dart';

import 'meeting_call.dart';
import 'meeting_look.dart';
import 'meetings_strings.dart';

/// Why the person is out of the meeting once they were in it.
enum MeetingOut { left, removed, ended, elsewhere, lost }

/// A person - or their shared screen - on the stage.
@immutable
class StageTile {
  const StageTile(this.who, {this.screen = false});
  final Participant who;
  final bool screen;

  String get key => screen ? '${who.identity}:screen' : who.identity;
  bool get isMe => who is LocalParticipant;

  TrackPublication? get _publication => who.getTrackPublicationBySource(screen ? TrackSource.screenShareVideo : TrackSource.camera);

  /// Its picture while there is one to show (published, not muted, received).
  VideoTrack? get video {
    final publication = _publication;
    final track = publication == null || publication.muted ? null : publication.track;
    return track is VideoTrack ? track : null;
  }

  /// The picture's size as its sender publishes it (a shared screen's 100%).
  VideoDimensions? get dimensions => _publication?.dimensions;
}

/// A reaction someone sent - shown for a moment, kept nowhere.
@immutable
class Reaction {
  const Reaction(this.identity, this.name, this.emoji);
  final String identity;
  final String name;
  final String emoji;
}

/// The meeting once the person is in it: the media server's room (LiveKit) - who is in it, who speaks, their pictures,
/// hands and connections - and what the person does there. Who runs the meeting, its lock and its door are the
/// backend's (MeetingSession); who is in it and how is the media server's.
///
/// The stage follows the web's rules (meeting-room.ts): a shared screen large (its sharer among the small ones); else
/// the one speaking - the last one large stays until someone else speaks -, else the first other person, else the
/// person themselves. A raised hand is the person's attribute "hand" (the backend's MediaAttributes.Hand: when it went
/// up, in milliseconds); reactions go on the data topic "reaction" and only the meeting's palette is shown.
class MeetingRoom extends ChangeNotifier {
  MeetingRoom._(this.room, this.palette, this.call, this._position) {
    _events = room.createListener()
      ..on<RoomDisconnectedEvent>((event) => _ended(event.reason))
      ..on<RoomReconnectingEvent>((_) => _reconnecting(true))
      ..on<RoomReconnectedEvent>((_) => _reconnecting(false))
      ..on<DataReceivedEvent>(_received)
      ..on<LocalTrackUnpublishedEvent>((event) {
        // The phone's own "Stop sharing" ends the capture: the service lets go of it too.
        if (event.publication.source == TrackSource.screenShareVideo) unawaited(call.share(false));
      });
    room.addListener(_changed);
    _changed();
  }

  static const _hand = 'hand';
  static const _reactionTopic = 'reaction';

  final Room room;
  final List<String> palette;
  final MeetingCall call;
  CameraPosition _position;
  late final EventsListener<RoomEvent> _events;
  final _reactions = StreamController<Reaction>.broadcast();
  final _problems = StreamController<String>.broadcast();

  /// Out of the meeting, and why.
  void Function(MeetingOut out)? onOut;

  StageTile? _main;
  List<StageTile> _small = const [];
  String? _large;
  bool _leaving = false;
  bool _cameraPaused = false;
  bool? _micWasOn;
  bool _disposed = false;

  /// The person's own connection has been weak for a while (MeetingLook.weakAfter).
  bool weak = false;
  Timer? _weakSoon;

  /// The connection dropped and LiveKit is getting it back; gaveUp: for too long (MeetingLook.reconnectGiveUp).
  bool reconnecting = false;
  bool gaveUp = false;
  Timer? _giveUpSoon;

  /// In with the pass (the media connection opens at url, on the company's server). Pictures are received only for
  /// the tiles on screen (adaptive stream) and sent only in the sizes someone watches (dynacast).
  static Future<MeetingRoom> connect({
    required Uri url,
    required String pass,
    required List<String> palette,
    required MeetingCall call,
    required CameraPosition position,
  }) async {
    final room = Room(
      roomOptions: RoomOptions(
        adaptiveStream: true,
        dynacast: true,
        defaultCameraCaptureOptions: CameraCaptureOptions(cameraPosition: position),
      ),
    );
    try {
      await room.connect(url.toString(), pass);
    } catch (_) {
      unawaited(room.dispose());
      rethrow;
    }
    return MeetingRoom._(room, palette, call, position);
  }

  /// The tracks taken from before going in; a problem with one of them is told, and the meeting goes on without it.
  Future<void> publish({LocalVideoTrack? camera, LocalAudioTrack? mic}) async {
    if (mic != null) {
      try {
        await me.publishAudioTrack(mic);
      } catch (_) {
        await mic.stop();
        _problems.add(Mt.micOpenFailed);
      }
    }
    if (camera != null) {
      try {
        await me.publishVideoTrack(camera);
      } catch (_) {
        await camera.stop();
        _problems.add(Mt.cameraOpenFailed);
      }
    }
    _changed();
  }

  LocalParticipant get me => room.localParticipant!;

  /// The large tile: a shared screen or a person.
  StageTile get main => _main ?? StageTile(me);

  /// Everyone else, the person first.
  List<StageTile> get small => _small;

  List<Participant> get everyone => [me, ...room.remoteParticipants.values];
  int get count => room.remoteParticipants.length + 1;

  bool get micOn => me.isMicrophoneEnabled();
  bool get cameraOn => me.isCameraEnabled() || _cameraPaused;
  bool get sharing => me.isScreenShareEnabled();
  bool get handRaised => handOf(me) != null;

  Stream<Reaction> get reactions => _reactions.stream;

  /// What could not be done ("The microphone could not be changed."), to be told.
  Stream<String> get problems => _problems.stream;

  /// When the person's hand went up (null: it is down).
  static int? handOf(Participant participant) {
    final at = int.tryParse(participant.attributes[_hand] ?? '');
    return at != null && at > 0 ? at : null;
  }

  static String nameOf(Participant participant) =>
      participant.name.isNotEmpty ? participant.name : (participant is LocalParticipant ? Mt.you : Mt.someone);

  /// The raised hands first, in the order they went up, then everyone by name.
  List<Participant> get byHand {
    final raised = everyone.where((p) => handOf(p) != null).toList()..sort((a, b) => handOf(a)!.compareTo(handOf(b)!));
    final rest = everyone.where((p) => handOf(p) == null).toList()..sort((a, b) => nameOf(a).compareTo(nameOf(b)));
    return [...raised, ...rest];
  }

  Future<void> toggleMic() => _try(() => me.setMicrophoneEnabled(!micOn), Mt.micChangeFailed);

  Future<void> toggleCamera() async {
    if (_cameraPaused) return;
    await _try(
      () => me.setCameraEnabled(!cameraOn, cameraCaptureOptions: CameraCaptureOptions(cameraPosition: _position)),
      Mt.cameraChangeFailed,
    );
  }

  Future<void> flip() async {
    _position = _position == CameraPosition.front ? CameraPosition.back : CameraPosition.front;
    final track = me.getTrackPublicationBySource(TrackSource.camera)?.track;
    if (track is LocalVideoTrack) await _try(() => track.setCameraPosition(_position), Mt.cameraChangeFailed);
  }

  Future<void> toggleHand() =>
      _try(() => me.setAttributes({_hand: handRaised ? '' : '${DateTime.now().millisecondsSinceEpoch}'}), Mt.handFailed);

  Future<void> react(String emoji) async {
    try {
      await me.publishData(utf8.encode(jsonEncode({'emoji': emoji})), reliable: false, topic: _reactionTopic);
    } catch (_) {
      _problems.add(Mt.reactionFailed);
      return;
    }
    _reactions.add(Reaction(me.identity, nameOf(me), emoji));
  }

  /// Android: the phone asks to capture the screen, the service runs for it, then it is shared.
  Future<void> toggleShare() async {
    if (sharing) {
      await _try(() => me.setScreenShareEnabled(false), Mt.shareFailed);
      await call.share(false);
      return;
    }
    bool allowed;
    try {
      // LiveKit's own way to the phone's capture prompt (flutter_webrtc's, which it pins); marked experimental there.
      // ignore: experimental_member_use
      allowed = await Hardware.instance.requestCapturePermission();
    } catch (_) {
      allowed = false;
    }
    if (!allowed) return;
    if (!await call.share(true)) {
      _problems.add(Mt.shareFailed);
      return;
    }
    try {
      await me.setScreenShareEnabled(true);
    } catch (_) {
      _problems.add(Mt.shareFailed);
      await call.share(false);
    }
  }

  /// The app went to the background (not into picture-in-picture): the camera pauses - the phone would freeze it - and
  /// comes back with the app. The microphone and the sound go on.
  Future<void> background(bool away) async {
    if (away && me.isCameraEnabled()) {
      _cameraPaused = true;
      await _try(() => me.setCameraEnabled(false), '');
    } else if (!away && _cameraPaused) {
      _cameraPaused = false;
      await _try(
        () => me.setCameraEnabled(true, cameraCaptureOptions: CameraCaptureOptions(cameraPosition: _position)),
        Mt.cameraOpenFailed,
      );
    }
  }

  Future<void> leave() async {
    _leaving = true;
    await room.disconnect();
  }

  Future<void> _try(Future<Object?> Function() change, String failure) async {
    try {
      await change();
    } catch (_) {
      if (failure.isNotEmpty) _problems.add(failure);
    }
    _changed();
  }

  void _changed() {
    if (_disposed || room.localParticipant == null) return;
    _arrange();
    _watchQuality();
    final micOn = this.micOn;
    if (micOn != _micWasOn) {
      _micWasOn = micOn;
      unawaited(call.muted(!micOn));
    }
    notifyListeners();
  }

  void _arrange() {
    final others = room.remoteParticipants.values.toList();
    final sharing = everyone.where((p) => p.isScreenShareEnabled()).firstOrNull;
    final speaker = room.activeSpeakers.where((p) => p is! LocalParticipant).firstOrNull;
    final kept = others.where((p) => p.identity == _large).firstOrNull;
    final Participant? large = sharing != null ? null : speaker ?? kept ?? others.firstOrNull ?? me;
    if (large != null) _large = large.identity;
    _main = sharing != null ? StageTile(sharing, screen: true) : StageTile(large!);
    _small = [
      for (final p in everyone)
        if (p != large) StageTile(p),
    ];
  }

  void _watchQuality() {
    final quality = me.connectionQuality;
    if (quality != ConnectionQuality.poor && quality != ConnectionQuality.lost) {
      _weakSoon?.cancel();
      _weakSoon = null;
      weak = false;
    } else if (!weak && _weakSoon == null) {
      _weakSoon = Timer(MeetingLook.weakAfter, () {
        _weakSoon = null;
        weak = true;
        if (!_disposed) notifyListeners();
      });
    }
  }

  void _reconnecting(bool on) {
    reconnecting = on;
    gaveUp = false;
    _giveUpSoon?.cancel();
    if (on) {
      _giveUpSoon = Timer(MeetingLook.reconnectGiveUp, () {
        gaveUp = true;
        if (!_disposed) notifyListeners();
      });
    }
    _changed();
  }

  // Only the offered reactions are shown (a message from elsewhere could hold anything).
  void _received(DataReceivedEvent event) {
    final who = event.participant;
    if (event.topic != _reactionTopic || who == null) return;
    try {
      final sent = jsonDecode(utf8.decode(event.data));
      final emoji = sent is Map ? sent['emoji'] : null;
      if (emoji is String && palette.contains(emoji)) _reactions.add(Reaction(who.identity, nameOf(who), emoji));
    } on FormatException {
      // not a reaction of ours
    }
  }

  void _ended(DisconnectReason? reason) {
    final out = _leaving
        ? MeetingOut.left
        : switch (reason) {
            DisconnectReason.participantRemoved => MeetingOut.removed,
            DisconnectReason.roomDeleted => MeetingOut.ended,
            DisconnectReason.duplicateIdentity => MeetingOut.elsewhere,
            _ => MeetingOut.lost,
          };
    onOut?.call(out);
  }

  @override
  void dispose() {
    _disposed = true;
    onOut = null;
    _weakSoon?.cancel();
    _giveUpSoon?.cancel();
    room.removeListener(_changed);
    unawaited(_events.dispose());
    unawaited(_reactions.close());
    unawaited(_problems.close());
    unawaited(() async {
      await room.disconnect();
      await room.dispose();
    }());
    super.dispose();
  }
}
