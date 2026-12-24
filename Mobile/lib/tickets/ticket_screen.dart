import 'dart:async';
import 'dart:io';

import 'package:flutter/material.dart';
import 'package:flutter/services.dart';
import 'package:flutter_image_compress/flutter_image_compress.dart';
import 'package:intl/intl.dart';
import 'package:path_provider/path_provider.dart';

import '../api/api_client.dart';
import '../api/models.g.dart';
import '../chat/attachments.dart';
import '../chat/message_files.dart';
import '../app_services.dart';
import '../l10n/strings.dart';
import '../ui/ui.dart';
import 'ticket_editor.dart';
import 'ticket_parts.dart';
import 'ticket_permissions.dart';
import 'ticket_sheets.dart';
import 'tickets_strings.dart';

/// The fields PUT Tickets/{key} changes, one per request (the server's TicketFields).
abstract final class _Field {
  static const title = 'title';
  static const description = 'description';
  static const priority = 'priority';
  static const owner = 'owner';
  static const dueDate = 'duedate';
  static const points = 'points';
  static const type = 'type';
  static const estimate = 'estimate';
  static String custom(String fieldId) => 'field:$fieldId';
}

/// A ticket of the work tracker (EXPERIENCE.md §11), native: its fields (type, labels, watchers and the type's custom
/// fields too), description, sub-tickets, linked tickets, the processes started from it, time tracking, pictures,
/// comments and history; its moves in the action bar, Watch in the top bar. Everything shown - and what the person may
/// change, and the moves they may make - is the server's answer (GET api/Tickets/{key}); each change is one request
/// whose answer is the ticket as it is afterwards, drawn again. A refused change says the server's words and fetches the
/// ticket again. Opened at a comment (a notification's), it scrolls there and lights it up. The backlog stays on the web.
/// What may be changed follows the person's detailed permissions in the project (`ProjectHeaderDto.allowed`, [may]):
/// what they may not do is not offered. The description and the comments are rich text ([RichTextView]); one with
/// formatting opens read only in the editor (it is changed on the web), a plain one is edited as it is.
class TicketScreen extends StatefulWidget {
  const TicketScreen({super.key, required this.ticketKey, this.commentId});
  final String ticketKey;
  final String? commentId;

  @override
  State<TicketScreen> createState() => _TicketScreenState();
}

class _TicketScreenState extends State<TicketScreen> {
  late AppServices _services;
  final _listening = <StreamSubscription<Object?>>[];
  bool _wired = false;

  TicketDto? _ticket;
  String? _error;
  bool _saving = false;
  bool _uploading = false;
  String? _moving;
  bool _historyOpen = false;
  final _commentKeys = <String, GlobalKey>{};
  String? _highlight;
  bool _jumped = false;

  String get _path => 'Tickets/${Uri.encodeComponent(widget.ticketKey)}';
  /// Whether the person has the detailed permission in the ticket's project.
  bool _may(String permission) => (_ticket?.project).may(permission);
  bool get _busy => _saving || _uploading || _moving != null;

  @override
  void didChangeDependencies() {
    super.didChangeDependencies();
    if (_wired) return;
    _wired = true;
    _services = AppServices.of(context);
    // A change of the ticket's project (someone else's: "ticket.changed"), a notification about this ticket (a
    // comment, a mention, it was given to the person) and a connection back after a drop fetch it again.
    _listening
      ..add(
        _services.realtime.on('ticket.changed').listen((news) {
          if (news.id('projectId')?.toLowerCase() == _ticket?.project?.id.toLowerCase() && !_busy) unawaited(_load());
        }),
      )
      ..add(
        _services.realtime.on('notice').listen((news) {
          if (news.id('ticketId') == _ticket?.id && !_busy) unawaited(_load());
        }),
      )
      ..add(
        _services.realtime.reopened.listen((_) {
          if (!_busy) unawaited(_load());
        }),
      );
    unawaited(_load());
  }

  @override
  void dispose() {
    for (final listening in _listening) {
      unawaited(listening.cancel());
    }
    super.dispose();
  }

  // ---- Reading and writing ---------------------------------------------------------------------------------------

  Future<void> _load({bool asked = false}) async {
    try {
      final ticket = TicketDto.fromJson(await _services.api.getObject(_path));
      if (!mounted) return;
      setState(() {
        _ticket = ticket;
        _error = null;
      });
      _jumpToComment();
    } on ApiException catch (e) {
      if (!mounted) return;
      // What is shown stays, unless there is nothing yet or the ticket is gone (removed, the project closed to them).
      final gone = e.status == HttpStatus.forbidden || e.status == HttpStatus.notFound;
      if (_ticket == null || gone) {
        setState(() => _error = e.message);
      } else if (asked) {
        showSnack(context, e.message, tone: Tone.danger);
      }
    }
  }

  void _retry() {
    setState(() {
      _error = null;
      _ticket = null;
    });
    unawaited(_load());
  }

  /// One change; true when it was made. A refusal says the server's words, and the ticket is fetched again so the
  /// screen shows what is saved.
  Future<bool> _write(Future<Object?> Function() send) async {
    if (_saving) return false;
    setState(() => _saving = true);
    try {
      final answer = _ticketOf(await send());
      if (mounted) setState(() => _ticket = answer);
      return true;
    } on ApiException catch (e) {
      unawaited(HapticFeedback.heavyImpact());
      if (mounted) {
        showSnack(context, e.message, tone: Tone.danger);
        unawaited(_load());
      }
      return false;
    } finally {
      if (mounted) setState(() => _saving = false);
    }
  }

  static TicketDto _ticketOf(Object? answer) => TicketDto.fromJson(answer! as Map<String, dynamic>);

  Future<void> _set(String field, String? value) async {
    await _write(() => _services.api.put(_path, SetTicketFieldRequest(field: field, value: value).toJson()));
  }

  Future<void> _move(TicketMoveDto move) async {
    setState(() => _moving = move.transitionId);
    final moved = await _write(() => _services.api.post('$_path/Transitions/${move.transitionId}', const <String, Object?>{}));
    if (!mounted) return;
    setState(() => _moving = null);
    if (moved) {
      unawaited(HapticFeedback.mediumImpact());
      showSnack(context, Tk.moved(_ticket?.status ?? move.toStatus), tone: Tone.success);
    }
  }

  Future<void> _chooseMove(TicketDto t) async {
    final move = await pickMove(context, t.moves);
    if (move != null) await _move(move);
  }

  // Opened at a comment: scrolled to it and lit up, once.
  void _jumpToComment() {
    final wanted = widget.commentId?.toLowerCase();
    if (_jumped || wanted == null) return;
    _jumped = true;
    WidgetsBinding.instance.addPostFrameCallback((_) {
      final place = _commentKeys[wanted]?.currentContext;
      if (!mounted || place == null) return;
      unawaited(Scrollable.ensureVisible(place, alignment: 0.3, duration: const Duration(milliseconds: 300)));
      setState(() => _highlight = wanted);
    });
  }

  // ---- Fields ----------------------------------------------------------------------------------------------------

  Future<void> _editTitle(TicketDto t) async {
    final title = (await editText(context, title: Tk.editTitle, initial: t.title, maxLength: 255))?.text;
    if (title != null && title.isNotEmpty && title != t.title) await _set(_Field.title, title);
  }

  Future<void> _chooseAssignee(TicketDto t) async {
    final people = [...t.people];
    // Someone who has it but may no longer work in the project stays listed until it is given to another.
    if (t.ownerId != null && !people.any((p) => p.id == t.ownerId)) {
      people.insert(0, PersonOptionDto(id: t.ownerId!, name: t.ownerName));
    }
    final chosen = await pickOption(
      context,
      title: Tk.assignee,
      selected: t.ownerId,
      options: [
        (id: null, label: Tk.nobody, detail: '', person: false),
        for (final p in people) (id: p.id, label: p.name, detail: p.detail, person: true),
      ],
    );
    if (chosen != null && chosen.id != t.ownerId) await _set(_Field.owner, chosen.id);
  }

  Future<void> _choosePriority(TicketDto t) async {
    final chosen = await pickOption(
      context,
      title: Tk.priority,
      selected: t.priorityId,
      options: [
        (id: null, label: Tk.none, detail: '', person: false),
        for (final p in t.priorities) (id: p.id, label: p.name, detail: '', person: false),
      ],
    );
    if (chosen != null && chosen.id != t.priorityId) await _set(_Field.priority, chosen.id);
  }

  Future<void> _chooseDueDate(TicketDto t) async {
    final chosen = await pickDay(context, title: Tk.dueDate, current: DateTime.tryParse(t.dueDate));
    if (chosen == null) return;
    final value = chosen.day == null ? null : dayText(chosen.day!);
    if (value != (t.dueDate.isEmpty ? null : t.dueDate)) await _set(_Field.dueDate, value);
  }

  Future<void> _choosePoints(TicketDto t) async {
    final points = t.storyPoints;
    // Edited as a plain number ("2.5"): the locale's way of showing it may group digits.
    final initial = points == null ? '' : (points == points.truncateToDouble() ? '${points.toInt()}' : '$points');
    final chosen = await editText(
      context,
      title: Tk.points,
      initial: initial,
      number: true,
      clearable: points != null,
      hint: Tk.pointsHint,
    );
    if (chosen == null) return;
    // The server reads a dot; a phone may type a comma.
    final value = chosen.text?.replaceAll(',', '.');
    await _set(_Field.points, value == null || value.isEmpty ? null : value);
  }

  Future<void> _chooseType(TicketDto t) async {
    final chosen = await pickOption(
      context,
      title: Tk.type,
      selected: t.typeId,
      options: [for (final o in t.typeOptions) (id: o.id, label: o.name, detail: '', person: false)],
    );
    if (chosen?.id != null && chosen!.id != t.typeId) await _set(_Field.type, chosen.id);
  }

  Future<void> _editLabels(TicketDto t) async {
    final names = await pickMany(
      context,
      title: Tk.labels,
      typed: true,
      selected: t.labels,
      options: [for (final name in t.labelOptions) (id: name, label: name, detail: '', person: false)],
    );
    if (names != null) await _write(() => _services.api.put('$_path/Labels', SetLabelsRequest(names: names).toJson()));
  }

  List<String> _watcherIds(TicketDto t) => [for (final w in t.watchers) w.id];

  Future<void> _editWatchers(TicketDto t) async {
    // Anyone who can see the project, and every watcher (the server lists only watchers who still can see it).
    final people = [...t.mentionable];
    for (final w in t.watchers) {
      if (!people.any((p) => p.id == w.id)) people.add(w);
    }
    final ids = await pickMany(
      context,
      title: Tk.watchers,
      selected: _watcherIds(t),
      options: [for (final p in people) (id: p.id, label: p.name, detail: p.detail, person: true)],
    );
    if (ids != null) await _write(() => _services.api.put('$_path/Watchers', SetWatchersRequest(people: ids).toJson()));
  }

  // Anyone who can see the ticket starts or stops watching it themselves.
  Future<void> _toggleWatch(TicketDto t) async {
    final me = _services.session.userId ?? '';
    final ids = _watcherIds(t);
    final watching = t.watching;
    final people = watching ? ids.where((id) => id.toLowerCase() != me.toLowerCase()).toList() : [...ids, me];
    if (await _write(() => _services.api.put('$_path/Watchers', SetWatchersRequest(people: people).toJson())) && mounted) {
      showSnack(context, watching ? Tk.notWatching : Tk.watchingNow, tone: Tone.success);
    }
  }

  /// A custom field of the ticket's type, edited by its kind; "none" is offered unless a required one has a value.
  Future<void> _editField(TicketDto t, TicketFieldDto f) async {
    final current = f.value.isEmpty ? null : f.value;
    // Someone chosen who no longer sees the project stays listed until another is chosen.
    final people = [...t.mentionable];
    if (f.type == 'User' && current != null && !people.any((p) => p.id == current)) {
      people.insert(0, PersonOptionDto(id: current, name: f.shown));
    }
    final chosen = await pickFieldValue(
      context,
      title: f.requiredValue ? Tk.required(f.name) : f.name,
      type: f.type,
      value: current,
      options: f.options,
      people: people,
      clearable: !(f.requiredValue && current != null),
    );
    if (chosen != null && chosen.value != current) await _set(_Field.custom(f.id), chosen.value);
  }

  Future<void> _editEstimate(TicketDto t) async {
    final chosen = await editText(context, title: Tk.estimate, initial: t.estimate, clearable: t.estimate.isNotEmpty, hint: Tk.estimateHint);
    if (chosen == null) return;
    final value = chosen.text ?? '';
    if (value != t.estimate) await _set(_Field.estimate, value.isEmpty ? null : value);
  }

  // ---- Links, processes, time ------------------------------------------------------------------------------------

  Future<void> _addLink(TicketDto t) async {
    final link = await linkSheet(context, t.linkTypes);
    if (link == null) return;
    await _write(
      () => _services.api.post('$_path/Links', AddLinkRequest(typeId: link.typeId, otherKey: link.key, outward: link.outward).toJson()),
    );
  }

  List<SheetAction> _linkActions(TicketLinkDto l) => [
    if (_may(TicketPermission.link))
      (
        label: Tk.removeLink,
        icon: Icons.link_off_rounded,
        danger: true,
        run: () => unawaited(_write(() => _services.api.delete('$_path/Links/${l.id}'))),
      ),
  ];

  // The start form opens with the ticket (starting it keeps the ticket on the process); back here, the list is fetched.
  Future<void> _startProcess(TicketDto t) async {
    final chosen = await pickOption(
      context,
      title: Tk.startProcess,
      selected: null,
      options: [for (final o in t.startable) (id: o.id, label: o.name, detail: '', person: false)],
    );
    final id = chosen?.id;
    if (id == null || !mounted) return;
    await _services.navigation.openStart(id, title: t.startable.firstWhere((o) => o.id == id).name, ticketKey: t.key);
    if (mounted) unawaited(_load());
  }

  Future<void> _logWork() async {
    final log = await logWorkSheet(context);
    if (log == null) return;
    // The day is noon of it where the person is (the log keeps an instant).
    final startedAt = DateTime(log.day.year, log.day.month, log.day.day, 12).toUtc();
    await _write(
      () => _services.api.post(
        '$_path/Worklogs',
        LogWorkRequest(startedAt: startedAt, duration: log.duration, note: log.note.isEmpty ? null : log.note).toJson(),
      ),
    );
  }

  Future<void> _removeWorklog(TicketWorklogDto w) async {
    if (!await confirmStep(context, title: Tk.removeTime, line: Tk.deleteCommentLine, action: S.remove)) return;
    await _write(() => _services.api.delete('$_path/Worklogs/${w.id}'));
  }

  // The copy opens: the person goes on with the new ticket.
  Future<void> _copy() async {
    if (_saving) return;
    setState(() => _saving = true);
    try {
      final answer = await _services.api.post('$_path/Copies', const <String, Object?>{});
      final copy = TicketCreatedDto.fromJson(answer! as Map<String, dynamic>);
      if (!mounted) return;
      showSnack(context, Tk.copiedAs(copy.key), tone: Tone.success);
      _services.navigation.openTicket(copy.key);
    } on ApiException catch (e) {
      if (mounted) showSnack(context, e.message, tone: Tone.danger);
    } finally {
      if (mounted) setState(() => _saving = false);
    }
  }

  static String _pointsText(double points) => NumberFormat.decimalPattern().format(points);

  // ---- Description and comments ----------------------------------------------------------------------------------

  Future<void> _openEditor(TicketEditor editor) async {
    final answer = await Navigator.of(context).push<TicketDto>(MaterialPageRoute(builder: (_) => editor));
    if (answer != null && mounted) setState(() => _ticket = answer);
  }

  Future<void> _editDescription(TicketDto t) => _openEditor(
    TicketEditor(
      title: Tk.description,
      ticket: t,
      action: S.save,
      initial: t.description,
      send: (body) async => _ticketOf(
        await _services.api.put(_path, SetTicketFieldRequest(field: _Field.description, value: body.isEmpty ? null : body).toJson()),
      ),
    ),
  );

  Future<void> _newComment(TicketDto t) => _openEditor(
    TicketEditor(
      title: Tk.newComment,
      ticket: t,
      action: Tk.send,
      hint: Tk.addComment,
      send: (body) async => _ticketOf(await _services.api.post('$_path/Comments', SaveCommentRequest(body: body).toJson())),
    ),
  );

  Future<void> _editComment(TicketDto t, TicketCommentDto c) => _openEditor(
    TicketEditor(
      title: Tk.editComment,
      ticket: t,
      action: S.save,
      initial: c.body,
      send: (body) async => _ticketOf(await _services.api.put('Tickets/Comments/${c.id}', SaveCommentRequest(body: body).toJson())),
    ),
  );

  Future<void> _deleteComment(TicketCommentDto c) async {
    if (!await confirmStep(context, title: Tk.deleteComment, line: Tk.deleteCommentLine, action: Tk.delete)) return;
    await _write(() => _services.api.delete('Tickets/Comments/${c.id}'));
  }

  List<SheetAction> _commentActions(TicketDto t, TicketCommentDto c) => [
    if (c.canEdit) (label: Tk.edit, icon: Icons.edit_outlined, danger: false, run: () => unawaited(_editComment(t, c))),
    if (c.canDelete) (label: Tk.delete, icon: Icons.delete_outline_rounded, danger: true, run: () => unawaited(_deleteComment(c))),
  ];

  // ---- Pictures --------------------------------------------------------------------------------------------------

  // Camera, photos or any file - the chat's own sheet and pickers. A picture goes as a JPEG (shrunk, without its
  // location); any other file as it is, unless it is a program (the server refuses those).
  Future<void> _addFiles() async {
    final from = await showAttachSheet(context);
    if (from == null || !mounted) return;
    final picked = await AttachPicker.pick(context, from);
    if (picked.isEmpty || !mounted) return;
    setState(() => _uploading = true);
    try {
      // Each is uploaded (a file of the person's), then all are attached to the ticket in one request.
      final ids = <String>[];
      for (final file in picked) {
        final Object? uploaded;
        if (_isPicture(file.name)) {
          final ready = await _prepared(XFile(file.path));
          if (ready == null) {
            if (mounted) showSnack(context, Tk.pictureNotRead, tone: Tone.danger);
            return;
          }
          uploaded = await _services.api.upload('Files', ready, name: _jpegName(file.name));
        } else {
          uploaded = await _services.api.upload('Files', File(file.path), name: file.name, query: const {'attachment': 'true'});
        }
        ids.add(UploadedFileDto.fromJson(uploaded! as Map<String, dynamic>).id);
      }
      await _write(() => _services.api.post('$_path/Files', AddTicketFilesRequest(fileIds: ids).toJson()));
    } on ApiException catch (e) {
      if (mounted) showSnack(context, e.message, tone: Tone.danger);
    } finally {
      if (mounted) setState(() => _uploading = false);
    }
  }

  static bool _isPicture(String name) {
    final dot = name.lastIndexOf('.');
    return const {'jpg', 'jpeg', 'heic', 'heif', 'png', 'webp'}.contains(dot < 0 ? '' : name.substring(dot + 1).toLowerCase());
  }

  // A picture goes as a JPEG, shrunk and without its location (EXPERIENCE.md §9); one that cannot be made so does not go.
  static Future<File?> _prepared(XFile picked) async {
    try {
      final folder = await getTemporaryDirectory();
      final target = '${folder.path}/ticket-${DateTime.now().microsecondsSinceEpoch}.jpg';
      final made = await FlutterImageCompress.compressAndGetFile(picked.path, target, quality: 85);
      return made == null ? null : File(made.path);
    } catch (_) {
      return null;
    }
  }

  static String _jpegName(String name) {
    final dot = name.lastIndexOf('.');
    return '${dot > 0 ? name.substring(0, dot) : name}.jpg';
  }

  Future<void> _removePicture(TicketFileDto file) async {
    await _write(() => _services.api.delete('$_path/Files/${file.id}'));
  }

  void _openPicture(TicketFileDto file) => _services.navigation.pushOver<void>(PictureViewer(link: file.url, name: file.name));

  String _addressOf(TicketFileDto file) => _services.company.serverUrl.resolve(file.url).toString();

  void _copyKey(TicketDto t) {
    unawaited(Clipboard.setData(ClipboardData(text: t.key)));
    showSnack(context, S.copied, tone: Tone.success);
  }

  // ---- Drawing ---------------------------------------------------------------------------------------------------

  @override
  Widget build(BuildContext context) {
    final t = _ticket;
    final where = [t?.project?.name ?? '', t?.sprint ?? ''].where((s) => s.isNotEmpty).join(' · ');
    return Scaffold(
      appBar: PushedBar(
        title: t?.key ?? widget.ticketKey,
        subtitle: where.isEmpty ? null : where,
        actions: [
          if (t != null) ...[
            IconButton(
              tooltip: t.watching ? Tk.stopWatching : Tk.watch,
              isSelected: t.watching,
              icon: const Icon(Icons.visibility_outlined),
              selectedIcon: const Icon(Icons.visibility_rounded, color: BpmTokens.link),
              onPressed: _busy ? null : () => unawaited(_toggleWatch(t)),
            ),
            PopupMenuButton<void>(
              tooltip: Tk.moreActions,
              icon: const Icon(Icons.more_horiz_rounded),
              itemBuilder: (_) => [
                PopupMenuItem<void>(onTap: () => _copyKey(t), child: const Text(Tk.copyKey)),
                if (_may(TicketPermission.create))
                  PopupMenuItem<void>(onTap: () => unawaited(_copy()), child: const Text(Tk.copyTicket)),
              ],
            ),
          ],
        ],
      ),
      body: _error != null
          ? ErrorState(_error!, onRetry: _retry)
          : t == null
          ? const SkeletonList(cards: 3)
          : _content(t),
      bottomNavigationBar: _error == null && t != null ? _moves(t) : null,
    );
  }

  /// The moves allowed from where the ticket is (the server's list; none without "Move tickets"): two or fewer as
  /// buttons, more as "Move to…" plus one. The move into a Done-category status is the primary one.
  Widget? _moves(TicketDto t) {
    final moves = t.moves;
    if (moves.isEmpty || !_may(TicketPermission.transition)) return null;
    final done = moves.where((m) => m.toCategory == 'Done').firstOrNull;
    // ActionBar puts the primary - or, without one, the first - on the right: that one is given first.
    final right = done ?? moves.first;
    final shown = moves.length <= 2 ? [right, ...moves.where((m) => m != right)] : [right];
    return ActionBar(
      actions: [
        for (final move in shown)
          BarAction(moveName(move), _busy ? null : () => unawaited(_move(move)), primary: move == done, busy: _moving == move.transitionId),
        if (moves.length > 2)
          BarAction(
            Tk.moveTo,
            _busy ? null : () => unawaited(_chooseMove(t)),
            busy: _moving != null && !shown.any((m) => m.transitionId == _moving),
          ),
      ],
    );
  }

  Widget _content(TicketDto t) {
    final edit = _may(TicketPermission.edit);
    final canLink = _may(TicketPermission.link);
    final canLog = _may(TicketPermission.worklogAdd);
    final canAttach = _may(TicketPermission.fileAdd);
    // A file's uploader is not in the answer: someone who may remove their own may try (the server decides).
    final canRemoveFile = _may(TicketPermission.fileDeleteOwn) || _may(TicketPermission.fileDeleteAll);
    final canComment = _may(TicketPermission.commentAdd);
    final text = Theme.of(context).textTheme;
    final dueDate = DateTime.tryParse(t.dueDate);
    final points = t.storyPoints;
    return Stack(
      children: [
        RefreshIndicator(
          onRefresh: () => _load(asked: true),
          child: SingleChildScrollView(
            physics: const AlwaysScrollableScrollPhysics(),
            padding: const EdgeInsets.only(bottom: BpmTokens.xl),
            child: Center(
              child: ConstrainedBox(
                constraints: const BoxConstraints(maxWidth: BpmTokens.maxContentWidth),
                child: Column(
                  crossAxisAlignment: CrossAxisAlignment.stretch,
                  children: [
                    TicketHeader(ticket: t, onEditTitle: edit ? () => unawaited(_editTitle(t)) : null),
                    if (t.project?.isArchived == true)
                      SectionPadding(
                        top: BpmTokens.md,
                        child: Container(
                          padding: const EdgeInsets.all(BpmTokens.md),
                          decoration: BoxDecoration(color: BpmTokens.fill, borderRadius: BorderRadius.circular(BpmTokens.radiusControl)),
                          child: Text(Tk.archived, style: text.bodyMedium?.copyWith(color: BpmTokens.textMuted)),
                        ),
                      ),
                    SectionPadding(
                      top: BpmTokens.lg,
                      child: BpmGroup(
                        children: [
                          if (edit && t.typeOptions.length > 1)
                            FieldRow(label: Tk.type, value: t.type, onTap: () => unawaited(_chooseType(t))),
                          FieldRow(
                            label: Tk.assignee,
                            value: t.ownerName.isEmpty ? Tk.nobody : t.ownerName,
                            lead: t.ownerName.isEmpty ? null : PersonAvatar(name: t.ownerName, userId: t.ownerId, size: 24),
                            onTap: _may(TicketPermission.assign) ? () => unawaited(_chooseAssignee(t)) : null,
                          ),
                          FieldRow(
                            label: Tk.reporter,
                            value: t.reporterName,
                            lead: t.reporterName.isEmpty ? null : PersonAvatar(name: t.reporterName, userId: t.reporterId, size: 24),
                          ),
                          FieldRow(
                            label: Tk.priority,
                            value: t.priority.isEmpty ? Tk.none : t.priority,
                            onTap: edit ? () => unawaited(_choosePriority(t)) : null,
                          ),
                          FieldRow(
                            label: Tk.dueDate,
                            value: dueDate == null ? Tk.none : Format.day(dueDate),
                            onTap: _may(TicketPermission.schedule) ? () => unawaited(_chooseDueDate(t)) : null,
                          ),
                          if (t.isPlanned && t.project?.features.contains('Estimation') == true)
                            FieldRow(
                              label: Tk.points,
                              value: points == null ? Tk.none : _pointsText(points),
                              onTap: edit ? () => unawaited(_choosePoints(t)) : null,
                            ),
                          if (t.parentKey.isNotEmpty)
                            FieldRow(
                              label: Tk.parent,
                              value: [t.parentKey, t.parentTitle].where((s) => s.isNotEmpty).join(' · '),
                              hint: Tk.open,
                              onTap: () => _services.navigation.openTicket(t.parentKey),
                            ),
                          FieldRow(
                            label: Tk.labels,
                            value: t.labels.isEmpty ? Tk.none : t.labels.join(', '),
                            onTap: edit ? () => unawaited(_editLabels(t)) : null,
                          ),
                          FieldRow(
                            label: Tk.watchers,
                            value: t.watchers.isEmpty ? Tk.nobody : t.watchers.map((w) => w.name).join(', '),
                            onTap: _may(TicketPermission.watchers) ? () => unawaited(_editWatchers(t)) : null,
                          ),
                          for (final f in t.fields)
                            FieldRow(
                              label: f.requiredValue ? Tk.required(f.name) : f.name,
                              value: f.shown.isEmpty ? Tk.none : f.shown,
                              onTap: edit ? () => unawaited(_editField(t, f)) : null,
                            ),
                        ],
                      ),
                    ),
                    if (edit || t.description.isNotEmpty) ...[
                      ListHeader(Tk.description, action: edit ? Tk.edit : null, onAction: () => unawaited(_editDescription(t))),
                      SectionPadding(
                        child: BpmCard(
                          padding: const EdgeInsets.all(BpmTokens.lg),
                          child: t.description.isEmpty
                              ? Text(Tk.noDescription, style: text.bodyLarge?.copyWith(color: BpmTokens.textMuted))
                              : RichTextView(t.description, mentions: t.mentions, files: t.richFiles),
                        ),
                      ),
                    ],
                    if (t.children.isNotEmpty) ...[
                      ListHeader(Tk.subTickets, trailing: Text(Tk.doneOf(t.doneChildren, t.children.length), style: text.labelMedium)),
                      SectionPadding(
                        child: BpmGroup(
                          children: [for (final c in t.children) ChildRow(ticket: c, onTap: () => _services.navigation.openTicket(c.key))],
                        ),
                      ),
                    ],
                    if (canLink || t.links.isNotEmpty) ...[
                      ListHeader(
                        Tk.counted(Tk.linkedTickets, t.links.length),
                        action: canLink && t.linkTypes.isNotEmpty ? Tk.add : null,
                        onAction: () => unawaited(_addLink(t)),
                      ),
                      if (t.links.isNotEmpty)
                        SectionPadding(
                          child: BpmGroup(
                            children: [
                              for (final l in t.links)
                                LinkRow(link: l, onTap: () => _services.navigation.openTicket(l.key), actions: _linkActions(l)),
                            ],
                          ),
                        ),
                    ],
                    if (t.processes.isNotEmpty || t.startable.isNotEmpty) ...[
                      ListHeader(
                        Tk.counted(Tk.processes, t.processes.length),
                        action: t.startable.isNotEmpty ? Tk.startProcess : null,
                        onAction: () => unawaited(_startProcess(t)),
                      ),
                      SectionPadding(
                        child: t.processes.isEmpty
                            ? Text(Tk.noProcesses, style: text.bodyMedium?.copyWith(color: BpmTokens.textMuted))
                            : BpmGroup(
                                children: [
                                  for (final p in t.processes)
                                    ProcessLinkRow(process: p, onTap: () => _services.navigation.openFlow(instanceId: p.instanceId)),
                                ],
                              ),
                      ),
                    ],
                    if (canLog || edit || t.estimateMinutes != null || t.spentMinutes > 0) ...[
                      ListHeader(Tk.time, action: canLog ? Tk.logWork : null, onAction: () => unawaited(_logWork())),
                      SectionPadding(
                        child: BpmGroup(
                          children: [
                            if ((t.estimateMinutes ?? 0) > 0 || t.spentMinutes > 0)
                              Padding(
                                padding: const EdgeInsets.fromLTRB(BpmTokens.lg, BpmTokens.md, BpmTokens.lg, BpmTokens.sm),
                                child: TimeBar(
                                  estimateMinutes: t.estimateMinutes ?? 0,
                                  spentMinutes: t.spentMinutes,
                                  label: Tk.timeLabel(t.spent, t.estimate),
                                ),
                              ),
                            FieldRow(
                              label: Tk.estimate,
                              value: t.estimate.isEmpty ? Tk.none : t.estimate,
                              onTap: edit ? () => unawaited(_editEstimate(t)) : null,
                            ),
                            FieldRow(label: Tk.logged, value: t.spent.isEmpty ? Tk.none : t.spent),
                            FieldRow(label: Tk.remaining, value: t.remaining.isEmpty ? Tk.none : t.remaining),
                          ],
                        ),
                      ),
                      if (t.worklogs.isNotEmpty) ...[
                        ListHeader(Tk.counted(Tk.workLog, t.worklogs.length)),
                        SectionPadding(
                          child: BpmGroup(
                            children: [
                              for (final w in t.worklogs)
                                WorklogCell(
                                  worklog: w,
                                  actions: [
                                    if (w.canRemove)
                                      (
                                        label: S.remove,
                                        icon: Icons.delete_outline_rounded,
                                        danger: true,
                                        run: () => unawaited(_removeWorklog(w)),
                                      ),
                                  ],
                                ),
                            ],
                          ),
                        ),
                      ],
                    ],
                    if (canAttach || t.files.isNotEmpty) ...[
                      ListHeader(Tk.counted(Tk.attachments, t.files.length)),
                      SectionPadding(
                        child: Wrap(
                          spacing: BpmTokens.sm,
                          runSpacing: BpmTokens.sm,
                          children: [
                            for (final file in t.files.where((f) => f.isImage))
                              PictureThumb(
                                name: file.name,
                                address: _addressOf(file),
                                onOpen: () => _openPicture(file),
                                actions: [
                                  if (canRemoveFile)
                                    (
                                      label: Tk.removeAttachment,
                                      icon: Icons.delete_outline_rounded,
                                      danger: true,
                                      run: () => unawaited(_removePicture(file)),
                                    ),
                                ],
                              ),
                            if (canAttach) AddPictureTile(busy: _uploading, onTap: _busy ? null : () => unawaited(_addFiles())),
                            // Any other file: the chat's row - a tap downloads it and hands it to the phone.
                            for (final file in t.files.where((f) => !f.isImage))
                              GestureDetector(
                                onLongPress: canRemoveFile
                                    ? () => unawaited(showActions(context, [
                                          (
                                            label: Tk.removeAttachment,
                                            icon: Icons.delete_outline_rounded,
                                            danger: true,
                                            run: () => unawaited(_removePicture(file)),
                                          ),
                                        ]))
                                    : null,
                                child: FileRow(
                                  file: ChatFileDto(id: file.id, name: file.name, url: file.url, isImage: false, size: file.size),
                                ),
                              ),
                          ],
                        ),
                      ),
                    ],
                    if (canComment || t.comments.isNotEmpty) ...[
                      ListHeader(Tk.counted(Tk.comments, t.comments.length)),
                      if (t.comments.isNotEmpty)
                        SectionPadding(
                          child: BpmGroup(
                            children: [
                              for (final c in t.comments)
                                CommentCell(
                                  key: _commentKeys.putIfAbsent(c.id.toLowerCase(), GlobalKey.new),
                                  comment: c,
                                  mentions: t.mentions,
                                  files: t.richFiles,
                                  highlighted: _highlight == c.id.toLowerCase(),
                                  actions: _commentActions(t, c),
                                ),
                            ],
                          ),
                        ),
                      if (canComment)
                        SectionPadding(
                          top: t.comments.isEmpty ? 0 : BpmTokens.sm,
                          child: AddCommentField(onTap: () => unawaited(_newComment(t))),
                        ),
                    ],
                    if (t.history.isNotEmpty) ...[
                      HistoryHeader(count: t.history.length, open: _historyOpen, onTap: () => setState(() => _historyOpen = !_historyOpen)),
                      if (_historyOpen) SectionPadding(child: BpmGroup(children: [for (final entry in t.history) HistoryEntry(entry)])),
                    ],
                  ],
                ),
              ),
            ),
          ),
        ),
        if (_busy) const Positioned(top: 0, left: 0, right: 0, child: LinearProgressIndicator()),
      ],
    );
  }
}
