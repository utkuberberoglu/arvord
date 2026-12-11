import 'dart:async';
import 'dart:io';

import 'package:flutter/foundation.dart';
import 'package:livekit_client/livekit_client.dart' show LiveKitException;

import '../api/api_client.dart';
import '../api/models.g.dart';
import '../app_services.dart';
import '../prefs.dart';
import '../realtime/realtime.dart';
import '../phone.dart';
import 'meeting_api.dart';
import 'meeting_call.dart';
import 'meeting_chat.dart';
import 'meeting_devices.dart';
import 'meeting_room.dart';
import 'meetings_strings.dart';

/// Where the person is with a meeting: its page loading, not joinable, before going in, going in, knocking at a locked
/// one, turned away, in it (the stage), out of it again.
enum MeetingPhase { loading, unavailable, prejoin, joining, knocking, turnedAway, stage, out }

/// One meeting for one person on this phone, from its page to leaving it (the web's meeting.ts). Whether they may go in
/// is the backend's (MeetingDto.CanJoin, Problem); a locked meeting is knocked on and waited at until a host answers - the
/// news "meeting.room" (and "meeting.changed") say something changed, and the meeting is asked for again. Who runs it,
/// its lock and its door come from the backend (meeting); who is in it and how, from the media server (room). The
/// screens draw it; this decides nothing the backend decides.
class MeetingSession extends ChangeNotifier {
  MeetingSession(AppServices services, String meetingId)
    : api = MeetingApi(services.api, meetingId),
      realtime = services.realtime,
      prefs = services.prefs,
      devices = MeetingDevices(services.prefs),
      call = MeetingCall(services.inCall) {
    devices.addListener(_devicesChanged);
  }

  static const _bluetoothAskedKey = 'meetingBluetoothAsked';

  final MeetingApi api;
  final Realtime realtime;
  final Prefs prefs;
  final MeetingDevices devices;
  final MeetingCall call;
  final _listening = <StreamSubscription<Object?>>[];
  final _notes = StreamController<String>.broadcast();
  final _asking = StreamController<PersonOptionDto>.broadcast();

  MeetingPhase phase = MeetingPhase.loading;
  MeetingDto meeting = MeetingDto();

  /// Before going in: why the last try did not work. Not joinable: why not (the server's words).
  String note = '';

  /// The meeting's page could not be loaded (so it can be tried again), rather than refused.
  bool loadFailed = false;

  MeetingOut? out;
  MeetingRoom? room;
  MeetingChat? chat;

  /// The app is in the background and the stage is not in picture-in-picture: no pictures are received or sent.
  bool away = false;
  bool _disposed = false;

  /// The person is to go in as soon as the camera has started (Join waits for it: what the preview says is what going
  /// in does).
  bool _joinWhenReady = false;

  /// Something the person should hear about ("The microphone could not be changed.", a host action refused).
  Stream<String> get notes => _notes.stream;

  /// For a host: someone new knocked.
  Stream<PersonOptionDto> get asking => _asking.stream;

  String get where => Mt.where(meeting.channelKind, meeting.channelName);
  bool get joinable => phase == MeetingPhase.prejoin && devices.camera != CameraState.starting;

  bool isHost(String identity) => meeting.hosts.any((id) => id.toLowerCase() == identity.toLowerCase());

  /// The page, then the camera and the microphone. rejoin: the person asked to go in again - straight in once the
  /// camera is ready.
  Future<void> start({bool rejoin = false}) async {
    bool ours(News news) => news.id('meetingId')?.toLowerCase() == api.meetingId.toLowerCase();
    _listening
      ..add(realtime.on('meeting.room').where(ours).listen((_) => unawaited(_refresh())))
      ..add(realtime.on('meeting.changed').where(ours).listen((_) => unawaited(_refresh())))
      ..add(realtime.reopened.listen((_) => unawaited(_refresh())))
      ..add(call.actions.listen(_fromNotification));
    await call.open();
    await _load();
    if (phase != MeetingPhase.prejoin) return;
    await devices.prepare();
    if (rejoin) await join();
  }

  Future<void> retry() async {
    _set(MeetingPhase.loading);
    await _load();
    if (phase == MeetingPhase.prejoin) await devices.prepare();
  }

  /// Going in with a pass from the backend - or, locked, knocking (and again after being turned away).
  Future<void> join() async {
    if (phase == MeetingPhase.turnedAway) phase = MeetingPhase.prejoin;
    if (phase == MeetingPhase.prejoin && devices.camera == CameraState.starting) {
      _joinWhenReady = true;
      return;
    }
    if (!joinable) return;
    _joinWhenReady = false;
    note = '';
    _set(MeetingPhase.joining);
    await _askBluetooth();
    try {
      final pass = await api.join();
      if (_disposed) return;
      if (pass.waiting) {
        _set(MeetingPhase.knocking);
        return;
      }
      await _enter(pass);
    } on ApiException catch (e) {
      _back(e.message);
      unawaited(_refresh());
    }
  }

  /// Stops waiting at the door: back to the preview, and the hosts no longer see the knock.
  void stopWaiting() {
    if (phase != MeetingPhase.knocking) return;
    _set(MeetingPhase.prejoin);
    unawaited(api.leaveDoor().then((_) {}, onError: (Object _) {})); // the knock goes when the meeting ends anyway
  }

  void _devicesChanged() {
    if (_joinWhenReady && joinable) unawaited(join());
  }

  Future<void> leave() async {
    final room = this.room;
    if (room == null) return;
    await room.leave();
    if (phase == MeetingPhase.stage) _out(MeetingOut.left);
  }

  /// Could not reconnect: the stuck connection goes quietly and the person goes in again.
  Future<void> startOver() async {
    final room = this.room;
    if (room == null) return;
    this.room = null;
    room.onOut = null;
    chat?.dispose();
    chat = null;
    await room.leave();
    room.dispose();
    await call.stop();
    await rejoin();
  }

  /// In again after the connection was lost: the camera and microphone as they were, then straight in.
  Future<void> rejoin() async {
    out = null;
    _set(MeetingPhase.prejoin);
    await devices.prepare();
    await join();
  }

  // ---- In the meeting: the person's own choices are kept for the next time -----------------------------------------

  Future<void> toggleMic() async {
    final room = this.room;
    if (room == null) return;
    await room.toggleMic();
    await devices.remember(micOn: room.micOn);
  }

  Future<void> toggleCamera() async {
    final room = this.room;
    if (room == null) return;
    await room.toggleCamera();
    await devices.remember(cameraOn: room.cameraOn);
  }

  /// The app went to the background or came back (picture-in-picture counts as on screen).
  Future<void> background(bool away) async {
    if (this.away == away) return;
    this.away = away;
    notifyListeners();
    if (phase == MeetingPhase.stage) {
      await room?.background(away);
    } else if (away) {
      await devices.pause();
    } else {
      await devices.resume();
    }
  }

  // ---- A host's choices: the backend answers with the meeting as it is now ---------------------------------------

  Future<void> host(Future<MeetingDto> Function(MeetingApi api) action) async {
    try {
      final answer = await action(api);
      if (_disposed) return;
      meeting = answer;
      notifyListeners();
    } on ApiException catch (e) {
      _notes.add(e.message);
    }
  }

  /// Everyone at the door, one after the other (the backend lets in one at a time).
  Future<void> letEveryoneIn() async {
    for (final person in [...meeting.knocking]) {
      await host((api) => api.letIn(person.id));
    }
  }

  // ---- Inside ----------------------------------------------------------------------------------------------------

  Future<void> _load() async {
    try {
      final answer = await api.get();
      if (_disposed) return;
      meeting = answer;
      loadFailed = false;
      if (answer.canJoin) {
        _set(MeetingPhase.prejoin);
      } else {
        note = answer.problem;
        _set(MeetingPhase.unavailable);
      }
    } on ApiException catch (e) {
      note = e.message;
      loadFailed = true;
      _set(MeetingPhase.unavailable);
    }
  }

  // Something changed in the room or at its door: the meeting again; a knocker hears the host's answer.
  Future<void> _refresh() async {
    final MeetingDto fresh;
    try {
      fresh = await api.get();
    } on ApiException {
      return; // the next news asks again
    }
    if (_disposed) return;
    final known = meeting.knocking.map((p) => p.id).toSet();
    meeting = fresh;
    if (phase == MeetingPhase.stage) {
      _openChat();
      if (fresh.isHost) {
        for (final person in fresh.knocking.where((p) => !known.contains(p.id))) {
          _asking.add(person);
        }
      }
    }
    if ((phase == MeetingPhase.knocking || phase == MeetingPhase.prejoin) && !fresh.canJoin) {
      note = fresh.problem.isEmpty ? Mt.doorEnded : fresh.problem;
      _set(MeetingPhase.unavailable);
      return;
    }
    if (phase == MeetingPhase.knocking) {
      if (fresh.door == 'TurnedAway') {
        _set(MeetingPhase.turnedAway);
      } else if (fresh.door != 'Waiting') {
        // let in, or the meeting was opened
        _set(MeetingPhase.prejoin);
        await join();
      }
      return;
    }
    notifyListeners();
  }

  Future<void> _enter(MeetingJoinDto pass) async {
    final MeetingRoom room;
    try {
      room = await MeetingRoom.connect(
        url: api.mediaUrl(pass),
        pass: pass.pass,
        palette: meeting.reactions,
        call: call,
        position: devices.position,
      );
    } catch (error) {
      _back(Mt.couldNotJoin(error is LiveKitException ? error.message : ''));
      return;
    }
    if (_disposed) {
      room.dispose();
      return;
    }
    this.room = room;
    room.onOut = _out;
    _listening.add(room.problems.listen(_notes.add));
    final tracks = devices.take();
    _set(MeetingPhase.stage);
    await call.start(title: Mt.meetingIn(where), muted: tracks.mic == null);
    await room.publish(camera: tracks.camera, mic: tracks.mic);
    if (away) await room.background(true);
    _openChat();
    unawaited(_refresh()); // the chat is the person's now
  }

  // The chat is the card's thread, once the backend says the person may read it (they are in now).
  void _openChat() {
    final thread = meeting.chat;
    if (chat != null || thread == null || thread.threadId.isEmpty) return;
    chat = MeetingChat(realtime, thread);
    notifyListeners();
  }

  void _out(MeetingOut why) {
    final room = this.room;
    this.room = null;
    // Let the media server's own handling finish before the room goes.
    scheduleMicrotask(() => room?.dispose());
    chat?.dispose();
    chat = null;
    unawaited(call.stop());
    out = why;
    _set(MeetingPhase.out);
    if (why != MeetingOut.left) unawaited(_refresh());
  }

  void _back(String why) {
    note = why;
    _set(MeetingPhase.prejoin);
  }

  void _fromNotification(MeetingCallAction action) {
    switch (action) {
      case MeetingCallAction.toggleMute:
        unawaited(toggleMic());
      case MeetingCallAction.leave:
        unawaited(leave());
    }
  }

  // Android 12+: Bluetooth headsets need "Nearby devices"; asked once, the first time the person goes in.
  Future<void> _askBluetooth() async {
    if (!Platform.isAndroid || prefs.flag(_bluetoothAskedKey)) return;
    await prefs.set(_bluetoothAskedKey, true);
    await Phone.askBluetooth();
  }

  void _set(MeetingPhase next) {
    phase = next;
    if (!_disposed) notifyListeners();
  }

  @override
  void dispose() {
    _disposed = true;
    devices.removeListener(_devicesChanged);
    for (final listening in _listening) {
      unawaited(listening.cancel());
    }
    room?.dispose();
    chat?.dispose();
    devices.dispose();
    unawaited(call.close());
    unawaited(_notes.close());
    unawaited(_asking.close());
    super.dispose();
  }
}
