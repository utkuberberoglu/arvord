import 'dart:async';
import 'dart:convert';
import 'dart:math';

import 'package:web_socket_channel/web_socket_channel.dart';

import '../api/api_client.dart';

/// One piece of live news: what changed and where (never content - the screen asks the API for that).
class News {
  const News(this.type, this.data);
  final String type;
  final Map<String, dynamic> data;

  String? id(String key) => data[key]?.toString();
}

/// The live connection (like the web's realtime.ts): open while the app is in front and someone is signed in, closed
/// in the background (pushes take over). It opens with a short ticket from the API, reopens with a growing wait when it
/// drops, and says so (`reopened`) so screens fetch what they missed. While the person uses the app it tells the server
/// "active" at most once a minute - that is what keeps them Available rather than Away.
class Realtime {
  Realtime(this.api);

  final ApiClient api;
  final _news = StreamController<News>.broadcast();
  final _reopened = StreamController<void>.broadcast();
  WebSocketChannel? _socket;
  StreamSubscription<dynamic>? _listening;
  Timer? _retry;
  int _attempt = 0;
  bool _wanted = false;
  bool _opened = false;
  DateTime _lastActive = DateTime.fromMillisecondsSinceEpoch(0);

  Stream<News> get news => _news.stream;

  /// Fires when the connection came back after a drop: fetch what may have been missed.
  Stream<void> get reopened => _reopened.stream;

  Stream<News> on(String type) => news.where((n) => n.type == type);

  bool get isOpen => _socket != null;

  void start() {
    if (_wanted) return;
    _wanted = true;
    _attempt = 0;
    unawaited(_open());
  }

  void stop() {
    _wanted = false;
    _retry?.cancel();
    _close();
  }

  /// The person did something (a tap, a scroll): told at most once a minute.
  void tellActive() {
    final now = DateTime.now();
    if (_socket == null || now.difference(_lastActive) < const Duration(minutes: 1)) return;
    _lastActive = now;
    _socket!.sink.add('active');
  }

  Future<void> _open() async {
    if (!_wanted || _socket != null) return;
    try {
      final ticket = await api.getObject('Realtime/Ticket');
      final path = Uri.parse(ticket['url'] as String);
      final base = api.company.serverUrl;
      final address = base.replace(scheme: base.scheme == 'https' ? 'wss' : 'ws', path: path.path, query: path.query);
      final socket = WebSocketChannel.connect(address);
      await socket.ready;
      if (!_wanted) {
        await socket.sink.close();
        return;
      }
      _socket = socket;
      _lastActive = DateTime.now();
      final again = _opened;
      _opened = true;
      _attempt = 0;
      _listening = socket.stream.listen(_receive, onDone: _dropped, onError: (_) => _dropped());
      if (again) _reopened.add(null);
    } catch (_) {
      _dropped();
    }
  }

  void _receive(dynamic frame) {
    if (frame is! String) return;
    try {
      final message = jsonDecode(frame) as Map<String, dynamic>;
      final type = message['type'] as String?;
      if (type != null) _news.add(News(type, (message['data'] as Map<String, dynamic>?) ?? const {}));
    } on FormatException {
      // not news
    }
  }

  void _dropped() {
    _close();
    if (!_wanted) return;
    // 1 s, 2 s, 4 s ... up to 30 s, with a little jitter so phones do not all come back at once.
    final wait = min(30, pow(2, _attempt++).toInt()) * 1000 + Random().nextInt(500);
    _retry?.cancel();
    _retry = Timer(Duration(milliseconds: wait), () => unawaited(_open()));
  }

  void _close() {
    unawaited(_listening?.cancel());
    _listening = null;
    unawaited(_socket?.sink.close());
    _socket = null;
  }
}
