import 'dart:convert';

import 'package:flutter/services.dart';

/// What is wrong with the server's address in assets/settings.json (null: nothing).
enum ServerUrlProblem { missing, notAddress, notHttps, hasPath }

/// The company the app is built for (user decision 2026-10-28: every company publishes its own app, privately). Read
/// from assets/company.json, which the build script writes from Mobile/company/company.json (the customer's file).
/// The server's address is the app's own setting (user decision 2026-11-05): assets/settings.json → serverUrl, the
/// customer's file too (an update never changes it), read by every build alike - flutter run, Xcode and
/// release/build-mobile.*. The app talks to no other server.
class Company {
  const Company({
    required this.name,
    required this.serverUrl,
    required this.brandColor,
    this.serverProblem,
    this.brandPressedColor,
    this.privacyPolicyUrl,
    this.storeUrl,
  });

  final String name;
  final Uri serverUrl;
  /// Set when assets/settings.json has no good address: the app then only says what to fill in.
  final ServerUrlProblem? serverProblem;
  final Color brandColor;
  final Color? brandPressedColor;
  final String? privacyPolicyUrl;
  final String? storeUrl;

  static Future<Company> load() async {
    final json = jsonDecode(await rootBundle.loadString('assets/company.json')) as Map<String, dynamic>;
    final settings = jsonDecode(await rootBundle.loadString('assets/settings.json')) as Map<String, dynamic>;
    String? text(String key) => (json[key] as String?)?.trim().isNotEmpty == true ? (json[key] as String).trim() : null;
    final (server, problem) = serverOf(settings['serverUrl'] as String?);
    return Company(
      name: text('name') ?? 'Arvord',
      serverUrl: server,
      serverProblem: problem,
      brandColor: colorOf(text('brandColor')) ?? const Color(0xFFFF4013),
      brandPressedColor: colorOf(text('brandPressedColor')),
      privacyPolicyUrl: text('privacyPolicyUrl'),
      storeUrl: text('storeUrl'),
    );
  }

  /// The address as the app uses it ("https://arvord.acme.com"), by the server's own rule (ServerAddress in the API):
  /// https, a name and an optional port, nothing after it. With a problem the address is a placeholder never called.
  static (Uri, ServerUrlProblem?) serverOf(String? text) {
    final value = text?.trim() ?? '';
    final none = Uri.parse('https://localhost');
    if (value.isEmpty) return (none, ServerUrlProblem.missing);
    final address = Uri.tryParse(value);
    if (address == null || !address.hasScheme || address.host.isEmpty) return (none, ServerUrlProblem.notAddress);
    if (address.scheme != 'https') return (none, ServerUrlProblem.notHttps);
    if ((address.path.isNotEmpty && address.path != '/') || address.hasQuery || address.hasFragment) {
      return (none, ServerUrlProblem.hasPath);
    }
    return (Uri(scheme: 'https', host: address.host, port: address.hasPort ? address.port : null), null);
  }

  /// "#1E3A8A" as a colour (null when it is not one).
  static Color? colorOf(String? hex) {
    final digits = hex?.replaceFirst('#', '');
    if (digits == null || digits.length != 6) return null;
    final value = int.tryParse(digits, radix: 16);
    return value == null ? null : Color(0xFF000000 | value);
  }

  /// Is this address the company's own server (the only one the app gives a token to)?
  bool owns(Uri address) => address.scheme == serverUrl.scheme && address.host == serverUrl.host && address.port == serverUrl.port;

  Uri page(String path) => serverUrl.resolve(path);
}
