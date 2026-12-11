import 'dart:async';

import 'package:flutter/foundation.dart';
import 'package:livekit_client/livekit_client.dart';

import '../prefs.dart';

/// The camera before going in, as it really is (the web's CameraState): what the preview says is what going in does.
enum CameraState { starting, on, off, failed, none, blocked }

/// The microphone before going in: on, off (chosen), failed (it would not start), blocked (not allowed).
enum MicState { on, off, failed, blocked }

/// Where the meeting's sound goes. LiveKit routes by preference on phones - a connected headset is used first unless the
/// speaker is forced -, so Bluetooth and wired headphones are one choice.
enum AudioRoute {
  speaker,
  phone,
  headset;

  Future<void> apply() => switch (this) {
    AudioRoute.speaker => AudioManager.instance.setSpeakerOutputPreferred(true, force: true),
    AudioRoute.phone => AudioManager.instance.setSpeakerOutputPreferred(false),
    AudioRoute.headset => AudioManager.instance.setSpeakerOutputPreferred(true),
  };
}

/// The person's camera, microphone and sound for a meeting - before going in, and the choices they keep for the next
/// time (camera, microphone, sound; on this phone). Before going in it holds the camera's preview and the microphone's
/// track, so the phone asks for both here, and going in publishes exactly these (take). A camera that would not start or
/// was not allowed is off, and says so; going in does not turn it on.
class MeetingDevices extends ChangeNotifier {
  MeetingDevices(this.prefs);

  final Prefs prefs;

  static const _cameraOffKey = 'meetingCameraOff';
  static const _micOffKey = 'meetingMicOff';
  static const _audioKey = 'meetingAudio';

  CameraState camera = CameraState.starting;
  MicState mic = MicState.off;
  CameraPosition position = CameraPosition.front;
  bool canFlip = false;
  LocalVideoTrack? preview;
  LocalAudioTrack? _micTrack;
  bool _disposed = false;
  bool _paused = false;

  // A newer choice wins over a camera or microphone still starting for an older one.
  int _cameraTurn = 0;
  int _micTurn = 0;

  bool get cameraWanted => !prefs.flag(_cameraOffKey);
  bool get micWanted => !prefs.flag(_micOffKey);

  AudioRoute get route => AudioRoute.values.where((r) => r.name == prefs.text(_audioKey)).firstOrNull ?? AudioRoute.headset;

  /// Before going in: the cameras there are, then the camera and the microphone as the person last left them.
  Future<void> prepare() async {
    camera = CameraState.starting;
    _notify();
    unawaited(route.apply());
    try {
      final cameras = await Hardware.instance.videoInputs();
      canFlip = cameras.length > 1;
      if (cameras.isEmpty) camera = CameraState.none;
    } catch (_) {
      canFlip = false;
    }
    if (camera != CameraState.none) await setCamera(cameraWanted, remember: false);
    await setMic(micWanted, remember: false);
  }

  /// The camera on (its preview starts; Join waits) or off.
  Future<void> setCamera(bool on, {bool remember = true}) async {
    if (camera == CameraState.none) return;
    final turn = ++_cameraTurn;
    if (remember) await prefs.set(_cameraOffKey, on ? null : true);
    await _stopPreview();
    if (!on) {
      camera = CameraState.off;
      _notify();
      return;
    }
    camera = CameraState.starting;
    _notify();
    try {
      final track = await LocalVideoTrack.createCameraTrack(CameraCaptureOptions(cameraPosition: position));
      if (_disposed || turn != _cameraTurn) {
        await track.stop();
        return;
      }
      preview = track;
      camera = CameraState.on;
    } catch (error) {
      if (turn != _cameraTurn) return;
      camera = notAllowed(error) ? CameraState.blocked : CameraState.failed;
    }
    _notify();
  }

  Future<void> setMic(bool on, {bool remember = true}) async {
    final turn = ++_micTurn;
    if (remember) await prefs.set(_micOffKey, on ? null : true);
    final old = _micTrack;
    _micTrack = null;
    await old?.stop();
    if (!on) {
      mic = MicState.off;
      _notify();
      return;
    }
    try {
      final track = await LocalAudioTrack.create();
      if (_disposed || turn != _micTurn) {
        await track.stop();
        return;
      }
      _micTrack = track;
      mic = MicState.on;
    } catch (error) {
      if (turn != _micTurn) return;
      mic = notAllowed(error) ? MicState.blocked : MicState.failed;
    }
    _notify();
  }

  /// The front camera or the back one (the preview turns with it).
  Future<void> flip() async {
    position = position == CameraPosition.front ? CameraPosition.back : CameraPosition.front;
    _notify();
    try {
      await preview?.setCameraPosition(position);
    } catch (_) {
      camera = CameraState.failed;
      await _stopPreview();
    }
    _notify();
  }

  Future<void> setRoute(AudioRoute route) async {
    await prefs.set(_audioKey, route.name);
    await route.apply();
    _notify();
  }

  /// The choices made inside the meeting are kept for the next time too.
  Future<void> remember({bool? cameraOn, bool? micOn}) async {
    if (cameraOn != null) await prefs.set(_cameraOffKey, cameraOn ? null : true);
    if (micOn != null) await prefs.set(_micOffKey, micOn ? null : true);
  }

  /// Going in: the tracks the meeting publishes, now its own (the preview no longer stops them).
  ({LocalVideoTrack? camera, LocalAudioTrack? mic}) take() {
    final taken = (camera: camera == CameraState.on ? preview : null, mic: mic == MicState.on ? _micTrack : null);
    preview = null;
    _micTrack = null;
    return taken;
  }

  /// The app went to the background before going in: the camera lets go (the phone takes it away anyway) and starts
  /// again when the app is back.
  Future<void> pause() async {
    if (preview == null) return;
    _paused = true;
    _cameraTurn++;
    await _stopPreview();
    camera = CameraState.starting;
  }

  Future<void> resume() async {
    if (!_paused) return;
    _paused = false;
    await setCamera(true, remember: false);
  }

  Future<void> _stopPreview() async {
    final track = preview;
    preview = null;
    await track?.stop();
  }

  void _notify() {
    if (!_disposed) notifyListeners();
  }

  @override
  void dispose() {
    _disposed = true;
    unawaited(_stopPreview());
    unawaited(_micTrack?.stop());
    super.dispose();
  }

  /// A camera or microphone the person (or the phone's settings) did not allow: flutter_webrtc says "NotAllowedError"
  /// on both platforms, and LiveKit's own microphone check on iOS throws a TrackCreateException about the permission.
  static bool notAllowed(Object error) =>
      '$error'.contains('NotAllowedError') || (error is TrackCreateException && error.message.toLowerCase().contains('permission'));
}
