import 'package:flutter/services.dart';

/// The phone's own settings the app needs (the app's channel "bpm/phone": android/.../Phone.kt, ios/Runner/AppDelegate.swift
/// → BpmPhone): our own few lines instead of a permissions package.
class Phone {
  Phone._();

  static const _channel = MethodChannel('bpm/phone');

  /// This app's page in the phone's Settings: where a refused permission (camera, photos, microphone) is given back.
  static Future<void> openSettings() async {
    try {
      await _channel.invokeMethod<void>('openSettings');
    } on PlatformException {
      // nothing to open on this phone
    } on MissingPluginException {
      // nothing to open on this phone
    }
  }

  /// Android 12+: "Nearby devices", which a Bluetooth headset needs in a meeting (the phone asks; nothing on iPhone).
  static Future<void> askBluetooth() async {
    try {
      await _channel.invokeMethod<void>('askBluetooth');
    } on PlatformException {
      // the phone's speaker and wired headsets still work
    } on MissingPluginException {
      // the phone's speaker and wired headsets still work
    }
  }
}
