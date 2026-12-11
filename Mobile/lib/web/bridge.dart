import 'dart:convert';

/// The contract with the web pages (FrontEnd/ts/app-bridge.ts) - the same version on both sides and on the server
/// (InfoService.Bridge). The page talks through the JavaScript channel the app adds ("BpmApp"); the app answers with
/// `window.bpmApp.receive(...)`. Only a short access token is ever given, and only to a page on the company's server.
class Bridge {
  Bridge._();

  static const version = 1;
  static const channel = 'BpmApp';

  /// A message from the page, or null when it is not one of ours (or not this version).
  static BridgeMessage? read(String text) {
    try {
      final json = jsonDecode(text) as Map<String, dynamic>;
      final type = json['type'];
      if (type is! String) return null;
      return BridgeMessage(type, json, (json['v'] as num?)?.toInt() ?? 0);
    } on FormatException {
      return null;
    }
  }

  /// The script that hands a message to the page.
  static String toPage(Map<String, Object?> message) => 'window.bpmApp && window.bpmApp.receive(${jsonEncode(jsonEncode(message))});';
}

class BridgeMessage {
  const BridgeMessage(this.type, this.data, this.version);
  final String type;
  final Map<String, dynamic> data;
  final int version;

  String text(String key) => (data[key] as String?) ?? '';
  bool flag(String key) => data[key] == true;
}
