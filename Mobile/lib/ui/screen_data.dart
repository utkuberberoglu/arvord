import 'dart:async';

import 'package:flutter/material.dart';

import '../api/api_client.dart';
import '../app_services.dart';
import '../realtime/realtime.dart';
import 'bpm_tokens.dart';
import 'widgets/bars.dart';
import 'widgets/basics.dart';

/// A screen's one answer from its own endpoint (Mobile/CLAUDE.md "Rules"): fetched on open, again on pull to refresh,
/// on Try again and on the live news that change it (a few at a time, `reopened` too, since news may have been missed).
/// What is shown stays while the next answer comes; a failed refresh keeps it.
mixin ScreenData<W extends StatefulWidget, T> on State<W> {
  T? data;
  ApiException? error;
  late AppServices services;
  final _listening = <StreamSubscription<Object?>>[];
  Timer? _soon;
  bool _started = false;

  /// The screen's call.
  Future<T> fetch();

  /// The news types that change what the screen shows.
  List<String> get news => const [];

  /// Whether a piece of that news is about what the screen shows (a project's change: this project's); all by default.
  bool hears(News news) => true;

  @override
  void didChangeDependencies() {
    super.didChangeDependencies();
    if (_started) return;
    _started = true;
    services = AppServices.of(context);
    for (final type in news) {
      _listening.add(services.realtime.on(type).where(hears).listen((_) => reloadSoon()));
    }
    _listening.add(services.realtime.reopened.listen((_) => reloadSoon()));
    unawaited(reload());
  }

  @override
  void dispose() {
    _soon?.cancel();
    for (final subscription in _listening) {
      unawaited(subscription.cancel());
    }
    super.dispose();
  }

  /// Fetches again. [loud]: a failure over what is shown says why in a snackbar (pull to refresh); live updates keep
  /// quiet and try again with the next news.
  Future<void> reload({bool loud = false}) async {
    try {
      final next = await fetch();
      if (mounted) {
        setState(() {
          data = next;
          error = null;
        });
      }
    } on ApiException catch (e) {
      if (!mounted) return;
      if (data == null) {
        setState(() => error = e);
      } else if (loud) {
        showSnack(context, e.message, tone: Tone.danger);
      }
    }
  }

  void reloadSoon() {
    _soon?.cancel();
    _soon = Timer(const Duration(milliseconds: 400), () => unawaited(reload()));
  }

  void retry() {
    setState(() => error = null);
    unawaited(reload());
  }

  /// A failed first load; a screen with its own words for 403 / 404 says them here.
  Widget failed(ApiException error) => ErrorState(error.message, onRetry: retry);

  /// The skeleton while the first answer comes, the failure, or the screen.
  Widget loaded(Widget Function(T data) build, {int cards = 4}) {
    final shown = data;
    if (shown != null) return build(shown);
    if (error != null) return failed(error!);
    return SkeletonList(cards: cards);
  }
}
