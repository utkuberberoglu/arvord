import 'dart:async';
import 'dart:io';

import 'package:flutter/material.dart';

import '../api/models.g.dart';
import '../l10n/strings.dart';
import '../ui/ui.dart';
import 'attachments.dart';
import 'chat_hub.dart';
import 'chat_look.dart';
import 'chat_strings.dart';
import 'feed.dart';
import 'message_files.dart';

/// What a box to write in holds: the text, the people chosen after "@" in it ("@Name" -> their Id - by the person
/// chosen, never by a name looked up afterwards: two people may share a name), the files being attached, and the
/// message being edited. The screen hands a message to [edit]; the rest is the composer's.
class ComposerController extends ChangeNotifier {
  ComposerController() {
    text.addListener(notifyListeners);
  }

  final text = TextEditingController();
  final focus = FocusNode();
  final _chosen = <String, String>{};
  final _files = <Attachment>[];
  ChatMessageDto? _editing;
  Draft? _before;

  List<Attachment> get files => List.unmodifiable(_files);
  ChatMessageDto? get editing => _editing;

  bool get uploading => _files.any((f) => f.state == AttachState.preparing || f.state == AttachState.uploading);
  Attachment? get failed => _files.where((f) => f.state == AttachState.failed).firstOrNull;
  List<String> get fileIds => [
    for (final f in _files)
      if (f.id != null) f.id!,
  ];

  /// The text as the server keeps it: each chosen "@Name" as <@Id>, the longest names first ("@Ali Can Demir" is not
  /// "@Ali Can").
  String get body => Mentions.tokens(text.text.trim(), _chosen);

  /// The people the text mentions now (to show a message while it is being sent).
  List<PersonOptionDto> get mentions => [
    for (final entry in _chosen.entries)
      if (text.text.contains(entry.key)) PersonOptionDto(id: entry.value, name: entry.key.substring(1)),
  ];

  Draft get draft => Draft(text.text, Map.of(_chosen));

  void restore(Draft draft) {
    _chosen
      ..clear()
      ..addAll(draft.mentions);
    text.value = TextEditingValue(
      text: draft.text,
      selection: TextSelection.collapsed(offset: draft.text.length),
    );
  }

  void choose(String name, String personId) => _chosen['@$name'] = personId;

  /// Puts a message into the box to change it ("Editing message · Cancel"); what was being written - its text and its
  /// files - comes back after.
  void edit(ChatMessageDto message) {
    _before ??= _editing == null ? draft : null;
    _editing = message;
    restore(Draft(Mentions.plain(message.body, message.mentions), {for (final p in message.mentions) '@${p.name}': p.id}));
    focus.requestFocus();
    notifyListeners();
  }

  void stopEditing() {
    _editing = null;
    restore(_before ?? const Draft('', {}));
    _before = null;
    notifyListeners();
  }

  void attach(Attachment file) {
    _files.add(file);
    file.addListener(notifyListeners);
    notifyListeners();
  }

  void remove(Attachment file) {
    file
      ..cancel()
      ..removeListener(notifyListeners);
    _files.remove(file);
    notifyListeners();
  }

  /// Empties the box (the message went).
  void clear() {
    text.clear();
    _chosen.clear();
    for (final file in _files) {
      file.removeListener(notifyListeners);
    }
    _files.clear();
    notifyListeners();
  }

  @override
  void dispose() {
    for (final file in _files) {
      file
        ..cancel()
        ..removeListener(notifyListeners);
    }
    text.dispose();
    focus.dispose();
    super.dispose();
  }
}

/// The box to write in (DESIGN.md "Composer"): "+" (Camera · Photos · File), a field that grows to five lines, Send - lit
/// when there is something to send. Above it when needed: the people matching what follows "@", "Editing message ·
/// Cancel", the files with their state (a wheel and ×; failed: a red edge, a tap retries) and why Send waits. Send
/// waits for the uploads; the text goes out with its mentions as <@Id>. While the person types the others hear it
/// (onTyping, every few seconds); what is not sent stays on the phone as the conversation's draft.
class Composer extends StatefulWidget {
  const Composer({
    super.key,
    required this.controller,
    required this.placeholder,
    required this.onSend,
    required this.onEdit,
    this.onTyping,
    this.draftKey,
  });

  final ComposerController controller;
  final String placeholder;
  final ValueChanged<Outgoing> onSend;

  /// Saves an edit; true: it went (the box empties), false: it stays (the screen said why).
  final Future<bool> Function(ChatMessageDto message, String body) onEdit;
  final VoidCallback? onTyping;

  /// Where the draft is kept (null: none).
  final String? draftKey;

  @override
  State<Composer> createState() => _ComposerState();
}

class _ComposerState extends State<Composer> {
  late ChatHub _hub;
  bool _started = false;
  bool _saving = false;
  String _lastText = '';
  DateTime _lastTyping = DateTime.fromMillisecondsSinceEpoch(0);
  Timer? _keep;

  // "@" being typed: where it is, who matches; the "@" a person was just chosen for does not open the list again.
  int _at = -1;
  int _done = -1;
  List<FlowAssigneeDto> _matches = const [];

  static const _typingEvery = Duration(seconds: 3);
  static const _keepAfter = Duration(milliseconds: 600);
  static const _offered = 8;

  ComposerController get _c => widget.controller;

  @override
  void didChangeDependencies() {
    super.didChangeDependencies();
    if (_started) return;
    _started = true;
    _hub = ChatHub.of(context);
    final key = widget.draftKey;
    final kept = key == null ? null : _hub.drafts.of(_hub.userId, key);
    if (kept != null && _c.text.text.isEmpty && _c.editing == null) _c.restore(kept);
    _lastText = _c.text.text;
    _c.addListener(_changed);
    _c.focus.addListener(_focused);
  }

  @override
  void didUpdateWidget(Composer oldWidget) {
    super.didUpdateWidget(oldWidget);
    if (oldWidget.controller != widget.controller) {
      oldWidget.controller
        ..removeListener(_changed)
        ..focus.removeListener(_focused);
      widget.controller
        ..addListener(_changed)
        ..focus.addListener(_focused);
    }
  }

  @override
  void dispose() {
    _keep?.cancel();
    _keepDraft();
    _c
      ..removeListener(_changed)
      ..focus.removeListener(_focused);
    super.dispose();
  }

  // The people to mention come with the picker, asked once the box is used.
  void _focused() {
    if (_c.focus.hasFocus) unawaited(_hub.picker().then((_) {}, onError: (_) {}));
  }

  void _changed() {
    final now = _c.text.text;
    if (now != _lastText) {
      _lastText = now;
      final moment = DateTime.now();
      if (now.trim().isNotEmpty && _c.editing == null && moment.difference(_lastTyping) > _typingEvery) {
        _lastTyping = moment;
        widget.onTyping?.call();
      }
      _keep?.cancel();
      _keep = Timer(_keepAfter, _keepDraft);
    }
    _findMentions();
    if (mounted) setState(() {});
  }

  void _keepDraft() {
    final key = widget.draftKey;
    if (key == null || _c.editing != null) return;
    unawaited(_hub.drafts.keep(_hub.userId, key, _c.draft));
  }

  // Every word typed after "@" starts one of a name's words: "ay ka" finds "Ayşe Kaya".
  // "@" being typed: the people whose name it matches (Mentions: every word typed starts one of the name's words).
  void _findMentions() {
    final value = _c.text.value;
    if (_done >= 0 && (_done >= value.text.length || value.text[_done] != '@')) _done = -1;
    final typing = Mentions.typing(value, done: _done);
    if (typing == null) return _closeMentions();
    _at = typing.at;
    _matches = _hub.people.where((person) => Mentions.matches(person.name, typing.query)).take(_offered).toList();
  }

  void _closeMentions() => _matches = const [];

  void _choose(FlowAssigneeDto person) {
    _c.choose(person.name, person.userId!);
    _done = _at;
    _c.text.value = Mentions.choose(_c.text.value, _at, person.name);
  }

  bool get _canSend {
    if (_saving) return false;
    final editing = _c.editing;
    if (editing != null) return _c.text.text.trim().isNotEmpty || editing.files.isNotEmpty;
    if (_c.uploading || _c.failed != null) return false;
    return _c.text.text.trim().isNotEmpty || _c.fileIds.isNotEmpty;
  }

  Future<void> _send() async {
    if (!_canSend) return;
    final editing = _c.editing;
    if (editing != null) {
      setState(() => _saving = true);
      final saved = await widget.onEdit(editing, _c.body);
      if (!mounted) return;
      setState(() => _saving = false);
      if (saved) _c.stopEditing();
      return;
    }
    final outgoing = Outgoing(
      body: _c.body,
      fileIds: _c.fileIds,
      files: [
        for (final file in _c.files)
          if (file.id != null) ChatFileDto(id: file.id!, name: file.name, size: file.ready?.lengthSync() ?? 0),
      ],
      mentions: _c.mentions,
    );
    _c.clear();
    _keep?.cancel();
    final key = widget.draftKey;
    if (key != null) unawaited(_hub.drafts.keep(_hub.userId, key, null));
    widget.onSend(outgoing);
  }

  Future<void> _attach() async {
    final from = await showAttachSheet(context);
    if (from == null || !mounted) return;
    final picked = await AttachPicker.pick(context, from);
    for (final file in picked) {
      final attachment = Attachment(_hub.api, File(file.path), file.name, maxBytes: _hub.maxFileBytes);
      _c.attach(attachment);
      unawaited(attachment.start());
    }
  }

  @override
  Widget build(BuildContext context) {
    // An edit changes the text alone: the files waiting for the next message stay out of sight meanwhile.
    final writing = _c.editing == null;
    final failed = writing ? _c.failed : null;
    final text = Theme.of(context).textTheme;
    return Frosted(
      top: false,
      child: SafeArea(
        top: false,
        child: Padding(
          padding: const EdgeInsets.fromLTRB(BpmTokens.xs, BpmTokens.sm, BpmTokens.xs, BpmTokens.sm),
          child: Column(
            mainAxisSize: MainAxisSize.min,
            crossAxisAlignment: CrossAxisAlignment.stretch,
            children: [
              if (_matches.isNotEmpty)
                MentionList(
                  people: [
                    for (final p in _matches) (id: p.userId ?? '', name: p.name, detail: p.detail, presence: _hub.presenceOf(p.userId)),
                  ],
                  onChoose: (chosen) => _choose(_matches.firstWhere((p) => p.userId == chosen.id)),
                ),
              if (_c.editing != null) _EditBar(onCancel: _c.stopEditing),
              if (writing && _c.files.isNotEmpty) _Uploads(files: _c.files, onRemove: _c.remove),
              if (failed != null)
                Padding(
                  padding: const EdgeInsets.symmetric(horizontal: BpmTokens.md, vertical: BpmTokens.xs),
                  child: Text(
                    failed.canRetry ? '${failed.error} ${C.removeOrRetry}' : '${failed.error}',
                    style: text.bodySmall?.copyWith(color: BpmTokens.errorInk),
                  ),
                ),
              Row(
                crossAxisAlignment: CrossAxisAlignment.end,
                children: [
                  IconButton(tooltip: C.attach, onPressed: writing ? _attach : null, icon: const Icon(Icons.add_rounded)),
                  Expanded(
                    child: _Field(controller: _c, placeholder: widget.placeholder),
                  ),
                  IconButton(
                    tooltip: C.send,
                    onPressed: _canSend ? _send : null,
                    icon: _saving
                        ? const SizedBox.square(dimension: 20, child: CircularProgressIndicator(strokeWidth: 2))
                        : Icon(Icons.send_rounded, color: _canSend ? BpmTokens.of(context).brand : BpmTokens.textFaint),
                  ),
                ],
              ),
            ],
          ),
        ),
      ),
    );
  }
}

/// The text field itself: an L1 box with the card radius, growing to five lines, then scrolling.
class _Field extends StatelessWidget {
  const _Field({required this.controller, required this.placeholder});
  final ComposerController controller;
  final String placeholder;

  @override
  Widget build(BuildContext context) {
    final theme = Theme.of(context).inputDecorationTheme;
    OutlineInputBorder? rounded(InputBorder? border) =>
        border is OutlineInputBorder ? border.copyWith(borderRadius: BorderRadius.circular(BpmTokens.radiusCard)) : null;
    return Padding(
      padding: const EdgeInsets.symmetric(vertical: BpmTokens.xs),
      child: TextField(
        controller: controller.text,
        focusNode: controller.focus,
        minLines: 1,
        maxLines: 5,
        keyboardType: TextInputType.multiline,
        textCapitalization: TextCapitalization.sentences,
        style: Theme.of(context).textTheme.bodyLarge,
        decoration: InputDecoration(
          hintText: placeholder,
          isDense: true,
          border: rounded(theme.border),
          enabledBorder: rounded(theme.enabledBorder),
          focusedBorder: rounded(theme.focusedBorder),
        ),
      ),
    );
  }
}

/// "Editing message · Cancel" above the box.
class _EditBar extends StatelessWidget {
  const _EditBar({required this.onCancel});
  final VoidCallback onCancel;

  @override
  Widget build(BuildContext context) => Padding(
    padding: const EdgeInsets.only(left: BpmTokens.md),
    child: Row(
      children: [
        const Icon(Icons.edit_outlined, size: 16, color: BpmTokens.textMuted),
        const SizedBox(width: BpmTokens.xs),
        Expanded(child: Text(C.editing, style: Theme.of(context).textTheme.bodySmall)),
        TextButton(onPressed: onCancel, child: const Text(S.cancel)),
      ],
    ),
  );
}

/// The files being attached, in a row above the box.
class _Uploads extends StatelessWidget {
  const _Uploads({required this.files, required this.onRemove});
  final List<Attachment> files;
  final ValueChanged<Attachment> onRemove;

  @override
  Widget build(BuildContext context) => SizedBox(
    height: ChatLook.uploadTile + BpmTokens.lg,
    child: ListView(
      scrollDirection: Axis.horizontal,
      padding: const EdgeInsets.fromLTRB(BpmTokens.md, BpmTokens.sm, BpmTokens.md, 0),
      children: [
        for (final file in files)
          Padding(
            padding: const EdgeInsets.only(right: BpmTokens.md),
            child: _UploadTile(file: file, onRemove: () => onRemove(file)),
          ),
      ],
    ),
  );
}

/// One file being attached (DESIGN.md "Attachments"): its picture or its kind, a wheel while it goes, × to take it out;
/// failed: a red edge, and a tap tries again when that can help.
class _UploadTile extends StatelessWidget {
  const _UploadTile({required this.file, required this.onRemove});
  final Attachment file;
  final VoidCallback onRemove;

  @override
  Widget build(BuildContext context) {
    final failed = file.state == AttachState.failed;
    final busy = file.state == AttachState.preparing || file.state == AttachState.uploading;
    final shown = file.ready ?? file.source;
    final tile = Container(
      width: ChatLook.uploadTile,
      height: ChatLook.uploadTile,
      clipBehavior: Clip.antiAlias,
      decoration: BoxDecoration(
        color: BpmTokens.fill,
        borderRadius: BorderRadius.circular(BpmTokens.radiusControl),
        border: Border.all(color: failed ? BpmTokens.error : BpmTokens.hairline),
      ),
      child: Stack(
        fit: StackFit.expand,
        children: [
          if (file.isPicture)
            Image.file(
              shown,
              fit: BoxFit.cover,
              errorBuilder: (_, _, _) => Icon(iconOfFile(file.name), color: BpmTokens.textMuted),
            )
          else
            Icon(iconOfFile(file.name), color: BpmTokens.textMuted),
          if (busy)
            ColoredBox(
              color: BpmTokens.surface.withValues(alpha: 0.55),
              // Made ready first (no share known), then how much of it has gone.
              child: Center(
                child: SizedBox.square(
                  dimension: 24,
                  child: CircularProgressIndicator(strokeWidth: 3, value: file.state == AttachState.uploading ? file.sent : null),
                ),
              ),
            ),
          if (failed)
            ColoredBox(
              color: BpmTokens.errorBg.withValues(alpha: 0.75),
              child: Icon(file.canRetry ? Icons.refresh_rounded : Icons.block_rounded, color: BpmTokens.errorInk),
            ),
        ],
      ),
    );
    return Semantics(
      label: failed
          ? '${file.name}, ${C.failed}'
          : busy
          ? C.uploading(file.name)
          : file.name,
      child: Stack(
        clipBehavior: Clip.none,
        children: [
          failed && file.canRetry
              ? Semantics(
                  button: true,
                  label: C.retryFile(file.name),
                  child: GestureDetector(onTap: () => unawaited(file.retry()), child: tile),
                )
              : tile,
          Positioned(
            top: -BpmTokens.md,
            right: -BpmTokens.md,
            child: IconButton(
              tooltip: C.removeFile(file.name),
              onPressed: onRemove,
              icon: Container(
                padding: const EdgeInsets.all(2),
                decoration: BoxDecoration(
                  color: BpmTokens.surface,
                  shape: BoxShape.circle,
                  border: Border.all(color: BpmTokens.contour),
                ),
                child: const Icon(Icons.close_rounded, size: 16, color: BpmTokens.textStrong),
              ),
            ),
          ),
        ],
      ),
    );
  }
}

/// In place of the box when the person cannot write: "This channel is archived.", "You cannot write here.".
class ComposerNote extends StatelessWidget {
  const ComposerNote(this.text, {super.key});
  final String text;

  @override
  Widget build(BuildContext context) => Frosted(
    top: false,
    child: SafeArea(
      top: false,
      child: Padding(
        padding: const EdgeInsets.all(BpmTokens.edge),
        child: Text(text, textAlign: TextAlign.center, style: Theme.of(context).textTheme.bodySmall),
      ),
    ),
  );
}
