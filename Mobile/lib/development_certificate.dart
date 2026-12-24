import 'dart:async';
import 'dart:io';

import 'package:flutter/foundation.dart';
import 'package:webview_flutter/webview_flutter.dart';
import 'package:webview_flutter_android/webview_flutter_android.dart';
import 'package:webview_flutter_wkwebview/webview_flutter_wkwebview.dart';

/// A debug build on a developer's machine talks to the API's own development certificate (localhost, the Android
/// emulator's host); release builds trust only real certificates. One rule for the app's own calls and its web pages.
abstract final class DevelopmentCertificate {
  static const _hosts = {'localhost', '10.0.2.2', '127.0.0.1'};

  static bool accepts(String host) => kDebugMode && _hosts.contains(host);

  /// The app's own calls (`dart:io`: the API, the live connection, the meeting's signalling).
  static void trustForCalls() {
    if (kDebugMode) HttpOverrides.global = _Calls();
  }

  /// A web page's certificate error: go on for the development server, stop for anything else.
  static void answer(SslAuthError error) {
    final platform = error.platform;
    final host = switch (platform) {
      AndroidSslAuthError() => Uri.tryParse(platform.url)?.host,
      WebKitSslAuthError() => platform.host,
      _ => null,
    };
    unawaited(host != null && accepts(host) ? error.proceed() : error.cancel());
  }
}

class _Calls extends HttpOverrides {
  @override
  HttpClient createHttpClient(SecurityContext? context) =>
      super.createHttpClient(context)..badCertificateCallback = (_, host, _) => DevelopmentCertificate.accepts(host);
}
