import 'dart:async';
import 'dart:convert';
import 'dart:io';

import 'package:http/http.dart' as http;

import '../company.dart';
import '../l10n/strings.dart';

/// A failed call: the HTTP status and the server's messages (shown as they come - they are written for people).
class ApiException implements Exception {
  ApiException(this.status, this.messages);

  final int status;
  final List<String> messages;

  bool get isConflict => status == HttpStatus.conflict;
  bool get isOffline => status == 0;

  /// The caller stopped it (an upload taken out of a message).
  static const cancelled = 499;
  bool get isCancelled => status == cancelled;

  String get message => messages.isEmpty ? S.serverError : messages.join(' ');

  @override
  String toString() => message;
}

/// Where the access token comes from (Session): the current one, and a new one once a 401 says it expired.
abstract interface class TokenSource {
  String? get accessToken;

  /// One refresh at a time for the whole app; false: the session has ended.
  Future<bool> refresh();
}

/// The single way to the server (like the web's http.ts): JSON, the ServiceResult envelope unwrapped, the access token
/// on every request. A 401 refreshes the session once and sends again - except a POST, which is never sent twice by
/// itself (a process must not start twice, a message must not go twice): it fails and the screen offers to try again.
class ApiClient {
  ApiClient(this.company, {String? userAgent}) : _userAgent = userAgent ?? 'Arvord-App';

  final Company company;
  final String _userAgent;
  final http.Client _http = http.Client();
  TokenSource? tokens;

  static const _timeout = Duration(seconds: 30);

  Uri url(String path, [Map<String, String?>? query]) {
    final clean = Map<String, String>.fromEntries(
      (query ?? const {}).entries.where((e) => e.value != null && e.value!.isNotEmpty).map((e) => MapEntry(e.key, e.value!)),
    );
    return company.serverUrl.replace(path: '/api/$path', queryParameters: clean.isEmpty ? null : clean);
  }

  Future<Object?> get(String path, [Map<String, String?>? query]) => _send('GET', url(path, query));
  Future<Object?> post(String path, [Object? body]) => _send('POST', url(path), body: body);
  Future<Object?> put(String path, [Object? body]) => _send('PUT', url(path), body: body);
  Future<Object?> delete(String path) => _send('DELETE', url(path));

  /// A GET answered with an object (the usual case).
  Future<Map<String, dynamic>> getObject(String path, [Map<String, String?>? query]) async =>
      (await get(path, query)) as Map<String, dynamic>;

  /// Sends one file (multipart, field "file"). [onProgress]: the share sent so far (0..1); [abort]: completing it stops
  /// the upload (an ApiException with [ApiException.cancelled]).
  Future<Object?> upload(
    String path,
    File file, {
    String? name,
    Map<String, String?>? query,
    void Function(double sent)? onProgress,
    Future<void>? abort,
  }) async {
    final length = await file.length();
    var sent = 0;
    final bytes = file.openRead().map((chunk) {
      sent += chunk.length;
      onProgress?.call(length == 0 ? 1 : sent / length);
      return chunk;
    });
    final request = http.AbortableMultipartRequest('POST', url(path, query), abortTrigger: abort)
      ..headers.addAll(_headers(json: false))
      ..files.add(http.MultipartFile('file', bytes, length, filename: name ?? file.uri.pathSegments.last));
    try {
      final streamed = await _http.send(request).timeout(const Duration(minutes: 5));
      return _unwrap(await http.Response.fromStream(streamed));
    } on http.RequestAbortedException {
      throw ApiException(ApiException.cancelled, const []);
    } on SocketException {
      throw ApiException(0, const [S.offlineShort]);
    } on TimeoutException {
      throw ApiException(408, const [S.timedOut]);
    }
  }

  /// The raw answer of a download (a report's file, an attachment): bytes and the file name the server gave.
  Future<({List<int> bytes, String fileName, String contentType})> download(String method, Uri address, {Object? body}) async {
    final response = await _raw(method, address, body: body, retry: method == 'GET');
    if (response.statusCode >= 400) _unwrap(response);
    final disposition = response.headers['content-disposition'] ?? '';
    final encoded = RegExp(r"filename\*=UTF-8''([^;]+)", caseSensitive: false).firstMatch(disposition)?.group(1);
    final plain = RegExp(r'filename="?([^";]+)"?', caseSensitive: false).firstMatch(disposition)?.group(1);
    return (
      bytes: response.bodyBytes,
      fileName: encoded != null ? Uri.decodeComponent(encoded) : plain ?? 'download',
      contentType: response.headers['content-type'] ?? 'application/octet-stream',
    );
  }

  Future<Object?> _send(String method, Uri address, {Object? body}) async =>
      _unwrap(await _raw(method, address, body: body, retry: method != 'POST'));

  Future<http.Response> _raw(String method, Uri address, {Object? body, required bool retry}) async {
    Future<http.Response> once() {
      final request = http.Request(method, address)..headers.addAll(_headers(json: body != null));
      if (body != null) request.body = jsonEncode(body);
      return _http.send(request).then(http.Response.fromStream).timeout(_timeout);
    }

    try {
      var response = await once();
      final signIn = address.path.startsWith('/api/Auth/');
      if (response.statusCode == HttpStatus.unauthorized && !signIn && tokens != null) {
        if (await tokens!.refresh() && retry) response = await once();
      }
      return response;
    } on SocketException {
      throw ApiException(0, const [S.offlineShort]);
    } on http.ClientException {
      throw ApiException(0, const [S.offlineShort]);
    } on TimeoutException {
      throw ApiException(408, const [S.timedOut]);
    }
  }

  Map<String, String> _headers({required bool json}) => {
    'Accept': 'application/json',
    'User-Agent': _userAgent,
    if (json) 'Content-Type': 'application/json; charset=utf-8',
    if (tokens?.accessToken != null) 'Authorization': 'Bearer ${tokens!.accessToken}',
  };

  Object? _unwrap(http.Response response) {
    if (response.statusCode == HttpStatus.noContent) return null;
    final text = utf8.decode(response.bodyBytes);
    Object? decoded;
    try {
      decoded = text.isEmpty ? null : jsonDecode(text);
    } on FormatException {
      decoded = null;
    }
    final envelope = decoded is Map<String, dynamic> ? decoded : null;
    if (response.statusCode >= 400) {
      throw ApiException(response.statusCode, _messagesOf(envelope) ?? [_plain(response.statusCode)]);
    }
    return envelope == null ? decoded : envelope['data'];
  }

  // The server's words: its ServiceResult envelope, or ASP.NET's own validation answer (ProblemDetails: errors, title).
  static List<String>? _messagesOf(Map<String, dynamic>? answer) {
    final messages = (answer?['errorMessage'] as List?)?.whereType<String>().toList();
    if (messages != null && messages.isNotEmpty) return messages;
    final errors = answer?['errors'];
    if (errors is Map) {
      final found = errors.values.expand((v) => v is List ? v : [v]).whereType<String>().toList();
      if (found.isNotEmpty) return found;
    }
    final title = answer?['title'];
    return title is String && title.isNotEmpty ? [title] : null;
  }

  static String _plain(int status) => switch (status) {
    HttpStatus.notFound => S.notFound,
    HttpStatus.forbidden => S.forbidden,
    _ => S.serverError,
  };
}
