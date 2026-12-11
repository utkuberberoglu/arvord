import 'dart:async';

import 'package:flutter/material.dart';
import 'package:flutter/services.dart';

import '../api/api_client.dart';
import '../api/models.g.dart';
import '../ui/ui.dart';
import 'ticket_parts.dart';
import 'ticket_sheets.dart';
import 'tickets_strings.dart';

/// A new ticket in a project (the web's Create ticket, GET api/Projects/{code}/TicketForm): its type, title,
/// description, priority, assignee, and what its type's kind takes - a sub-task its ticket, a standard ticket an epic
/// and a sprint -, then the custom fields the project requires on that type. Create sends it (POST
/// api/Projects/{code}/Tickets) and the screen closes with the new key; a refusal says the server's words and the form
/// stays. Leaving with something written asks first.
class TicketCreateScreen extends StatefulWidget {
  const TicketCreateScreen({super.key, required this.code});
  final String code;

  @override
  State<TicketCreateScreen> createState() => _TicketCreateScreenState();
}

class _TicketCreateScreenState extends State<TicketCreateScreen> with ScreenData<TicketCreateScreen, TicketFormDto> {
  final _title = TextEditingController();
  final _description = TextEditingController();
  String? _typeId;
  String? _priorityId;
  String? _ownerId;
  String? _parentId;
  String? _sprintId;
  // The required custom fields' values by field Id, as the server takes them.
  final _values = <String, String>{};
  bool _sending = false;

  String get _path => 'Projects/${Uri.encodeComponent(widget.code)}';

  @override
  Future<TicketFormDto> fetch() async {
    final form = TicketFormDto.fromJson(await services.api.getObject('$_path/TicketForm'));
    // The first standard type, as the web's form starts.
    _typeId ??= (form.types.where((t) => t.kind == 'Standard').firstOrNull ?? form.types.firstOrNull)?.id;
    return form;
  }

  @override
  void dispose() {
    _title.dispose();
    _description.dispose();
    super.dispose();
  }

  TicketTypeOptionDto? _typeOf(TicketFormDto form) => form.types.where((t) => t.id == _typeId).firstOrNull;

  // What a kind may have as its parent: a sub-task a ticket (required), a standard ticket an epic, an epic none.
  static List<TicketRefDto> _parentsFor(TicketFormDto form, String kind) => switch (kind) {
    'SubTask' => form.tickets,
    'Standard' => form.epics,
    _ => const [],
  };

  Future<void> _chooseType(TicketFormDto form) async {
    final chosen = await pickOption(
      context,
      title: Tk.type,
      selected: _typeId,
      options: [for (final t in form.types) (id: t.id, label: t.name, detail: '', person: false)],
    );
    if (chosen?.id == null || chosen!.id == _typeId) return;
    setState(() {
      _typeId = chosen.id;
      // What the new kind cannot have goes.
      final kind = _typeOf(form)?.kind ?? '';
      if (!_parentsFor(form, kind).any((p) => p.id == _parentId)) _parentId = null;
      if (kind != 'Standard') _sprintId = null;
      _values.removeWhere((id, _) => !form.fields.any((f) => f.id == id && f.typeId == _typeId));
    });
  }

  Future<void> _choose(String title, String? current, List<SheetOption> options, void Function(String?) set, {bool none = true}) async {
    final chosen = await pickOption(
      context,
      title: title,
      selected: current,
      options: [if (none) (id: null, label: Tk.none, detail: '', person: false), ...options],
    );
    if (chosen != null) setState(() => set(chosen.id));
  }

  Future<void> _editValue(TicketFormDto form, TicketFormFieldDto f) async {
    final chosen = await pickFieldValue(
      context,
      title: Tk.required(f.name),
      type: f.type,
      value: _values[f.id],
      options: f.options,
      people: form.people,
      clearable: false,
    );
    if (chosen?.value != null) setState(() => _values[f.id] = chosen!.value!);
  }

  // How a value reads in its row (the form's own choices name it).
  static String _shown(TicketFormDto form, TicketFormFieldDto f, String? value) {
    if (value == null) return Tk.none;
    return switch (f.type) {
      'Option' => f.options.where((o) => o.id == value).firstOrNull?.name ?? value,
      'User' => form.people.where((p) => p.id == value).firstOrNull?.name ?? value,
      'Bool' => value == 'true' ? Tk.yes : Tk.no,
      'Date' => Format.day(DateTime.tryParse(value)),
      _ => value,
    };
  }

  Future<void> _create(TicketFormDto form) async {
    final title = _title.text.trim();
    if (title.isEmpty || _sending) return;
    setState(() => _sending = true);
    try {
      final description = _description.text.trim();
      final answer = await services.api.post(
        '$_path/Tickets',
        CreateTicketRequest(
          typeId: _typeId,
          title: title,
          description: description.isEmpty ? null : description,
          priorityId: _priorityId,
          ownerId: _ownerId,
          parentId: _parentId,
          sprintId: _sprintId,
          fields: {for (final f in form.fields.where((f) => f.typeId == _typeId)) if (_values[f.id] != null) f.id: _values[f.id]!},
        ).toJson(),
      );
      final created = TicketCreatedDto.fromJson(answer! as Map<String, dynamic>);
      if (!mounted) return;
      showSnack(context, Tk.created(created.key), tone: Tone.success);
      Navigator.of(context).pop(created.key);
    } on ApiException catch (e) {
      unawaited(HapticFeedback.heavyImpact());
      if (mounted) showSnack(context, e.message, tone: Tone.danger);
    } finally {
      if (mounted) setState(() => _sending = false);
    }
  }

  Future<void> _leave() async {
    final discard = await confirmStep(context, title: Tk.discardAsk, line: Tk.discardLine, action: Tk.discard, keep: Tk.keepEditing);
    if (discard && mounted) Navigator.of(context).pop();
  }

  @override
  Widget build(BuildContext context) {
    final form = data;
    return ListenableBuilder(
      listenable: Listenable.merge([_title, _description]),
      builder: (context, _) {
        final written = _title.text.trim().isNotEmpty || _description.text.trim().isNotEmpty;
        return PopScope(
          canPop: !written,
          onPopInvokedWithResult: (didPop, _) {
            if (!didPop && !_sending) unawaited(_leave());
          },
          child: Scaffold(
            appBar: PushedBar(
              title: Tk.newTicket,
              subtitle: form?.project?.name,
              actions: [
                TextButton(
                  onPressed: form == null || _sending || _title.text.trim().isEmpty ? null : () => unawaited(_create(form)),
                  child: _sending ? const BpmSpinner() : const Text(Tk.create),
                ),
              ],
            ),
            body: loaded(_form, cards: 3),
          ),
        );
      },
    );
  }

  Widget _form(TicketFormDto form) {
    final type = _typeOf(form);
    final kind = type?.kind ?? '';
    final parents = _parentsFor(form, kind);
    final fields = form.fields.where((f) => f.typeId == _typeId).toList();
    String nameIn(List<TicketOptionDto> options, String? id) => options.where((o) => o.id == id).firstOrNull?.name ?? Tk.none;
    final parent = parents.where((p) => p.id == _parentId).firstOrNull;
    final sprint = form.sprints.where((s) => s.id == _sprintId).firstOrNull;
    final owner = form.people.where((p) => p.id == _ownerId).firstOrNull;
    return ListView(
      padding: const EdgeInsets.only(bottom: BpmTokens.xl),
      children: [
        SectionPadding(
          top: BpmTokens.lg,
          child: Column(
            crossAxisAlignment: CrossAxisAlignment.stretch,
            children: [
              TextField(
                controller: _title,
                autofocus: true,
                maxLength: 255,
                textCapitalization: TextCapitalization.sentences,
                textInputAction: TextInputAction.next,
                decoration: const InputDecoration(labelText: Tk.title, hintText: Tk.whatNeedsDoing),
              ),
              const SizedBox(height: BpmTokens.sm),
              TextField(
                controller: _description,
                minLines: 3,
                maxLines: 8,
                textCapitalization: TextCapitalization.sentences,
                keyboardType: TextInputType.multiline,
                decoration: const InputDecoration(labelText: Tk.description),
              ),
            ],
          ),
        ),
        SectionPadding(
          top: BpmTokens.lg,
          child: BpmGroup(
            children: [
              FieldRow(label: Tk.type, value: type?.name ?? Tk.none, onTap: form.types.length > 1 ? () => unawaited(_chooseType(form)) : null),
              FieldRow(
                label: Tk.priority,
                value: nameIn(form.priorities, _priorityId),
                onTap: () => unawaited(
                  _choose(Tk.priority, _priorityId, [
                    for (final p in form.priorities) (id: p.id, label: p.name, detail: '', person: false),
                  ], (id) => _priorityId = id),
                ),
              ),
              FieldRow(
                label: Tk.assignee,
                value: owner?.name ?? Tk.nobody,
                lead: owner == null ? null : PersonAvatar(name: owner.name, userId: owner.id, size: 24),
                onTap: () => unawaited(
                  _choose(Tk.assignee, _ownerId, [
                    for (final p in form.people) (id: p.id, label: p.name, detail: p.detail, person: true),
                  ], (id) => _ownerId = id),
                ),
              ),
              if (kind == 'SubTask' || (kind == 'Standard' && parents.isNotEmpty))
                FieldRow(
                  label: kind == 'SubTask' ? Tk.required(Tk.parentTicket) : Tk.parentEpic,
                  value: parent == null ? Tk.none : '${parent.key} · ${parent.title}',
                  onTap: () => unawaited(
                    _choose(
                      kind == 'SubTask' ? Tk.parentTicket : Tk.parentEpic,
                      _parentId,
                      [for (final p in parents) (id: p.id, label: '${p.key} · ${p.title}', detail: '', person: false)],
                      (id) => _parentId = id,
                      none: kind != 'SubTask',
                    ),
                  ),
                ),
              if (kind == 'Standard' && form.sprints.isNotEmpty)
                FieldRow(
                  label: Tk.sprint,
                  value: sprint == null ? Tk.backlog : sprint.name,
                  onTap: () => unawaited(
                    _choose(Tk.sprint, _sprintId, [
                      (id: null, label: Tk.backlog, detail: '', person: false),
                      for (final s in form.sprints)
                        (id: s.id, label: s.state == 'Active' ? Tk.running(s.name) : s.name, detail: '', person: false),
                    ], (id) => _sprintId = id, none: false),
                  ),
                ),
              for (final f in fields)
                FieldRow(label: Tk.required(f.name), value: _shown(form, f, _values[f.id]), onTap: () => unawaited(_editValue(form, f))),
            ],
          ),
        ),
      ],
    );
  }
}
