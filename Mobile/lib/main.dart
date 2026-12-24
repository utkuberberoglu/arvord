import 'dart:io';

import 'package:flutter/foundation.dart';
import 'package:flutter/material.dart';
import 'package:flutter/services.dart';
import 'package:intl/date_symbol_data_local.dart';
import 'package:intl/intl.dart';
import 'package:package_info_plus/package_info_plus.dart';

import 'app.dart';
import 'app_services.dart';
import 'development_certificate.dart';

Future<void> main() async {
  WidgetsFlutterBinding.ensureInitialized();
  // Dates in the phone's own language and format.
  Intl.defaultLocale = PlatformDispatcher.instance.locale.toLanguageTag();
  await initializeDateFormatting();
  // Phones stay upright; the screens that need it turn (the meeting, a wide report) - EXPERIENCE.md §1.
  await SystemChrome.setPreferredOrientations([DeviceOrientation.portraitUp]);
  final info = await PackageInfo.fromPlatform();
  DevelopmentCertificate.trustForCalls();
  final services = await AppServices.create(
    // The sign-in events name the device: "Arvord-App/1.0.0 (Android 14)".
    userAgent: 'Arvord-App/${info.version} (${Platform.operatingSystem} ${Platform.operatingSystemVersion})',
  );
  runApp(BpmApp(services: services));
}
