import 'dart:async';

import 'package:flutter/material.dart';

import '../api/api_client.dart';
import '../api/models.g.dart';
import '../app_services.dart';
import '../home/task_card.dart';
import '../l10n/strings.dart';
import '../ui/ui.dart';
import 'notifications_strings.dart';

// DESIGN.md: the actor's avatar on a row, and the 3 px brand edge of a notification that is new.
const _avatar = 40.0;
const _newEdge = 3.0;

/// Notifications (EXPERIENCE.md §10; user decision 2026-10-29: under the avatar at the top right, opened from Me - not a
/// tab): what waits for the person - their tasks, as Home lists them, each opening its form - and their ticket
/// notifications, the latest first - who, what, on which ticket, the start of the text, when (GET
/// api/Notifications/Inbox, one answer). Seeing the list reads the ticket notifications (PUT Read: the avatar's number
/// goes, and the server takes the delivered ones off the person's phones); the ones that were new stay tinted while the
/// screen is open, so the person still sees what was new. Chat keeps its own tab. What a notification is, whether it is
/// unread, what waits: all the server's.
class NotificationsScreen extends StatefulWidget {
  const NotificationsScreen({super.key});

  @override
  State<NotificationsScreen> createState() => _NotificationsScreenState();
}

class _NotificationsScreenState extends State<NotificationsScreen> {
  late AppServices _services;
  final _listening = <StreamSubscription<Object?>>[];
  ModalRoute<Object?>? _route;
  bool _wired = false;

  List<PendingStepDto> _tasks = const [];
  List<NotificationDto> _items = const [];
  bool _hasOlder = false;
  bool _loaded = false;
  String? _error;
  bool _loading = false;
  bool _loadingOlder = false;

  /// Something may have changed since the list was fetched: it is fetched again when it is seen.
  bool _stale = true;

  /// The ticket notifications that were new while this screen is open: tinted until it closes.
  final _new = <String>{};

  /// The list is in front of the person: nothing opened from it lies over it.
  bool get _seen => _route?.isCurrent ?? true;

  @override
  void didChangeDependencies() {
    super.didChangeDependencies();
    // Depending on the route brings a ticket or a task pushed over the list, or popped off it, here.
    _route = ModalRoute.of(context);
    if (!_wired) {
      _wired = true;
      _services = AppServices.of(context);
      _listening
        ..add(_services.realtime.on('notice').listen((_) => _changed()))
        ..add(_services.realtime.on('notice.read').listen((_) => _changed()))
        ..add(_services.realtime.on('task.opened').listen((_) => _changed()))
        ..add(_services.realtime.on('task.closed').listen((_) => _changed()))
        ..add(_services.realtime.reopened.listen((_) => _changed()));
    }
    _whenSeen();
  }

  @override
  void dispose() {
    for (final listening in _listening) {
      unawaited(listening.cancel());
    }
    super.dispose();
  }

  void _changed() {
    _stale = true;
    _whenSeen();
  }

  // Once the change in hand has settled (a ticket opened from a push is pushed right after).
  void _whenSeen() => scheduleMicrotask(() {
    if (mounted && _stale && _seen) unawaited(_load());
  });

  Future<void> _load({bool asked = false}) async {
    if (_loading) {
      _stale = true;
      return;
    }
    _loading = true;
    _stale = false;
    try {
      final inbox = InboxDto.fromJson(await _services.api.getObject('Notifications/Inbox'));
      if (!mounted) return;
      final first = inbox.notices ?? NotificationsDto();
      // The older pages already shown stay below the first one (live news do not take them away).
      final edge = first.items.lastOrNull?.at;
      final again = first.items.map((n) => n.id).toSet();
      final older = edge == null || !first.hasOlder
          ? const <NotificationDto>[]
          : _items.where((n) => n.at.isBefore(edge) && !again.contains(n.id)).toList();
      setState(() {
        _tasks = inbox.tasks;
        _items = [...first.items, ...older];
        _hasOlder = older.isEmpty ? first.hasOlder : _hasOlder;
        _new.addAll(first.items.where((n) => n.isUnread).map((n) => n.id));
        _loaded = true;
        _error = null;
      });
      if (first.items.any((n) => n.isUnread) && _seen) await _read();
    } on ApiException catch (e) {
      if (!mounted) return;
      if (!_loaded) {
        setState(() => _error = e.message);
      } else if (asked) {
        showSnack(context, e.message, tone: Tone.danger);
      }
    } finally {
      _loading = false;
      // News that came while it was on its way.
      if (_stale) _whenSeen();
    }
  }

  Future<void> _read() async {
    try {
      await _services.api.put('Notifications/Read', const <String, Object?>{});
      _services.badges.refreshSoon();
    } on ApiException {
      // Still unread on the server: the next visit reads them.
    }
  }

  Future<void> _showOlder() async {
    final last = _items.lastOrNull;
    if (last == null || _loadingOlder) return;
    setState(() => _loadingOlder = true);
    try {
      final page = NotificationsDto.fromJson(await _services.api.getObject('Notifications', {'before': last.at.toUtc().toIso8601String()}));
      if (!mounted) return;
      final shown = _items.map((n) => n.id).toSet();
      setState(() {
        _items = [..._items, ...page.items.where((n) => !shown.contains(n.id))];
        _hasOlder = page.hasOlder;
      });
    } on ApiException catch (e) {
      if (mounted) showSnack(context, e.message, tone: Tone.danger);
    } finally {
      if (mounted) setState(() => _loadingOlder = false);
    }
  }

  void _retry() {
    setState(() => _error = null);
    unawaited(_load());
  }

  @override
  Widget build(BuildContext context) {
    return Scaffold(
      appBar: const PushedBar(title: S.notifications),
      body: Center(
        child: ConstrainedBox(
          constraints: const BoxConstraints(maxWidth: BpmTokens.maxContentWidth),
          child: _body(),
        ),
      ),
    );
  }

  Widget _body() {
    if (!_loaded) return _error == null ? const SkeletonList() : ErrorState(_error!, onRetry: _retry);
    final fresh = _items.where((n) => _new.contains(n.id)).toList();
    final earlier = _items.where((n) => !_new.contains(n.id)).toList();
    final navigation = _services.navigation;
    return RefreshIndicator(
      onRefresh: () => _load(asked: true),
      child: ListView(
        physics: const AlwaysScrollableScrollPhysics(),
        padding: const EdgeInsets.only(bottom: BpmTokens.xl),
        children: [
          if (_tasks.isEmpty && _items.isEmpty) const EmptyState(N.empty),
          if (_tasks.isNotEmpty) ...[
            ListHeader(N.waiting(_tasks.length)),
            for (final task in _tasks)
              Padding(
                padding: const EdgeInsets.fromLTRB(BpmTokens.edge, 0, BpmTokens.edge, BpmTokens.sm),
                child: TaskCard(
                  task: task,
                  onTap: () => navigation.openTask(task.stepId),
                  onLongPress: () => navigation.openFlow(instanceId: task.instanceId),
                ),
              ),
          ],
          if (fresh.isNotEmpty) ...[
            const ListHeader(N.newOnes),
            _Group([for (final n in fresh) _NoticeRow(notice: n, isNew: true)]),
          ],
          if (earlier.isNotEmpty) ...[
            const ListHeader(N.earlier),
            _Group([for (final n in earlier) _NoticeRow(notice: n, isNew: false)]),
          ],
          if (_hasOlder)
            Padding(
              padding: const EdgeInsets.all(BpmTokens.edge),
              child: OutlinedButton(
                onPressed: _loadingOlder ? null : _showOlder,
                child: _loadingOlder ? const BpmSpinner() : const Text(N.showOlder),
              ),
            ),
        ],
      ),
    );
  }
}

/// A white band of rows across the screen, a hairline between them (indented to the text) and around it.
class _Group extends StatelessWidget {
  const _Group(this.rows);
  final List<Widget> rows;

  @override
  Widget build(BuildContext context) {
    return DecoratedBox(
      decoration: const BoxDecoration(
        color: BpmTokens.surface,
        border: Border.symmetric(horizontal: BorderSide(color: BpmTokens.hairline)),
      ),
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.stretch,
        children: [
          for (var i = 0; i < rows.length; i++) ...[if (i > 0) const Divider(indent: BpmTokens.edge + _avatar + BpmTokens.md), rows[i]],
        ],
      ),
    );
  }
}

/// One notification: "Ayse Kaya assigned you ERP-142 · the title", the start of the text, when. A tap opens the ticket
/// at the comment it is about.
class _NoticeRow extends StatelessWidget {
  const _NoticeRow({required this.notice, required this.isNew});
  final NotificationDto notice;
  final bool isNew;

  @override
  Widget build(BuildContext context) {
    final text = Theme.of(context).textTheme;
    final n = notice;
    final actor = n.actorName.isEmpty ? N.someone : n.actorName;
    final when = Format.when(n.at);
    void open() => AppServices.of(context).navigation.openTicket(n.ticketKey, commentId: n.commentId);
    return Semantics(
      button: true,
      label: N.row(isNew: isNew, actor: actor, kind: n.kind, key: n.ticketKey, title: n.ticketTitle, text: n.text, when: when),
      excludeSemantics: true,
      onTap: open,
      child: Material(
        color: isNew ? BpmTokens.linkTint6 : BpmTokens.surface,
        child: InkWell(
          onTap: open,
          child: DecoratedBox(
            decoration: BoxDecoration(
              border: isNew
                  ? Border(
                      left: BorderSide(color: BpmTokens.link, width: _newEdge),
                    )
                  : null,
            ),
            child: Padding(
              padding: const EdgeInsets.symmetric(horizontal: BpmTokens.edge, vertical: BpmTokens.md),
              child: Row(
                crossAxisAlignment: CrossAxisAlignment.start,
                children: [
                  PersonAvatar(name: actor, userId: n.actorId, size: _avatar),
                  const SizedBox(width: BpmTokens.md),
                  Expanded(
                    child: Column(
                      crossAxisAlignment: CrossAxisAlignment.start,
                      children: [
                        Text.rich(
                          TextSpan(
                            style: text.bodyMedium,
                            children: [
                              TextSpan(text: actor, style: text.titleSmall),
                              TextSpan(text: ' ${N.verb(n.kind)} '),
                              TextSpan(text: n.ticketKey, style: text.titleSmall),
                              if (n.ticketTitle.isNotEmpty) TextSpan(text: ' · ${n.ticketTitle}'),
                            ],
                          ),
                          maxLines: 3,
                          overflow: TextOverflow.ellipsis,
                        ),
                        if (n.text.isNotEmpty)
                          Padding(
                            padding: const EdgeInsets.only(top: BpmTokens.xs),
                            child: Text(N.quoted(n.text), maxLines: 2, overflow: TextOverflow.ellipsis, style: text.bodySmall),
                          ),
                      ],
                    ),
                  ),
                  const SizedBox(width: BpmTokens.sm),
                  Text(when, softWrap: false, style: text.labelMedium),
                ],
              ),
            ),
          ),
        ),
      ),
    );
  }
}
