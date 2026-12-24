import 'dart:async';
import 'dart:io';

import 'package:flutter/foundation.dart';
import 'package:flutter/services.dart';
import 'package:wakelock_plus/wakelock_plus.dart';

import 'meetings_strings.dart';

/// What the person did on the ongoing notification (Android).
enum MeetingCallAction { toggleMute, leave }

/// The phone around a meeting the person is in. On both platforms the screen stays awake. On Android (the app's channel
/// "bpm/meeting", android/.../MeetingCall.kt) a foreground service keeps the meeting going in the background - an ongoing
/// notification with Mute and Leave -, a shared screen is captured inside it, and the stage shrinks into
/// picture-in-picture when the person leaves the app. iOS keeps a meeting's sound going by itself (the "audio" background
/// mode) and has neither notification nor picture-in-picture here. Anything the phone cannot do is skipped quietly: the
/// meeting goes on without it.
class MeetingCall {
  MeetingCall(this.inCall);

  /// The app's "in a meeting now" (AppServices.inCall): the app keeps its live connection in the background, and the
  /// app-switcher cover lets picture-in-picture be seen.
  final ValueNotifier<bool> inCall;

  static const _channel = MethodChannel('bpm/meeting');

  final _actions = StreamController<MeetingCallAction>.broadcast();

  /// The stage is in a picture-in-picture window now.
  final pictureInPicture = ValueNotifier<bool>(false);

  bool _canPictureInPicture = false;
  bool _started = false;

  Stream<MeetingCallAction> get actions => _actions.stream;

  /// This phone can show the stage in a picture-in-picture window (Android 8+, when the device has it).
  bool get canPictureInPicture => _canPictureInPicture;

  Future<void> open() async {
    if (!Platform.isAndroid) return;
    _channel.setMethodCallHandler(_heard);
    _canPictureInPicture = await _invoke<bool>('canPictureInPicture') ?? false;
  }

  /// In the meeting: the screen stays on, and on Android the service starts with the notification.
  Future<void> start({required String title, required bool muted}) async {
    _started = true;
    inCall.value = true;
    await _quietly(WakelockPlus.enable);
    if (!Platform.isAndroid) return;
    await _invoke<void>('start', {
      'title': title,
      'text': Mt.notificationText,
      'channel': Mt.notificationChannel,
      'mute': Mt.mute,
      'unmute': Mt.unmute,
      'leave': Mt.leave,
      'muted': muted,
    });
    await _invoke<void>('pictureInPicture', {'allowed': _canPictureInPicture});
  }

  /// The notification's Mute / Unmute follows the microphone.
  Future<void> muted(bool muted) async {
    if (_started && Platform.isAndroid) await _invoke<void>('update', {'muted': muted});
  }

  /// Before a screen is captured the service must run for it (Android 10+); false: it cannot, so nothing is shared.
  Future<bool> share(bool on) async => Platform.isAndroid && (await _invoke<bool>('share', {'on': on}) ?? false);

  Future<bool> enterPictureInPicture() async => _canPictureInPicture && (await _invoke<bool>('enterPictureInPicture') ?? false);

  /// Out of the meeting: the screen may sleep, the service and its notification go.
  Future<void> stop() async {
    if (!_started) return;
    _started = false;
    inCall.value = false;
    await _quietly(WakelockPlus.disable);
    if (Platform.isAndroid) await _invoke<void>('stop');
  }

  Future<void> close() async {
    await stop();
    if (Platform.isAndroid) _channel.setMethodCallHandler(null);
    await _actions.close();
    pictureInPicture.dispose();
  }

  Future<Object?> _heard(MethodCall call) async {
    switch (call.method) {
      case 'action':
        final action = MeetingCallAction.values.where((a) => a.name == call.arguments).firstOrNull;
        if (action != null) _actions.add(action);
      case 'pictureInPicture':
        pictureInPicture.value = call.arguments == true;
    }
    return null;
  }

  static Future<T?> _invoke<T>(String method, [Object? arguments]) async {
    try {
      return await _channel.invokeMethod<T>(method, arguments);
    } on PlatformException {
      return null;
    } on MissingPluginException {
      return null;
    }
  }

  static Future<void> _quietly(Future<void> Function() call) async {
    try {
      await call();
    } on PlatformException {
      // the screen may sleep then
    } on MissingPluginException {
      // the same
    }
  }
}
