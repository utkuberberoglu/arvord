import 'dart:async';

import 'package:flutter/material.dart';

import '../api/models.g.dart';
import '../l10n/strings.dart';
import '../ui/ui.dart';
import 'tickets_strings.dart';

// A list longer than this gets a search field.
const _searchFrom = 8;

/// What a move's button says: its name, or where it leads when it has none.
String moveName(TicketMoveDto move) => move.name.isEmpty ? move.toStatus : move.name;

/// One choice in a sheet: its Id (null: none), its words, and whether it is a person (drawn with their initials).
typedef SheetOption = ({String? id, String label, String detail, bool person});

/// One thing to do in an actions sheet; a destructive one is red.
typedef SheetAction = ({String label, IconData icon, bool danger, VoidCallback run});

/// A ticket's bottom sheet (DESIGN.md "Bottom sheet"): the title, then the content - scrolling inside past 90% of the
/// screen, lifted over the keyboard.
Future<T?> _sheet<T>(BuildContext context, String? title, Widget Function(BuildContext sheet) content) {
  return showModalBottomSheet<T>(
    context: context,
    isScrollControlled: true,
    useSafeArea: true,
    builder: (sheet) => Padding(
      padding: EdgeInsets.only(bottom: MediaQuery.viewInsetsOf(sheet).bottom),
      child: ConstrainedBox(
        constraints: BoxConstraints(maxHeight: MediaQuery.sizeOf(sheet).height * 0.9),
        child: SafeArea(
          top: false,
          child: Column(
            mainAxisSize: MainAxisSize.min,
            crossAxisAlignment: CrossAxisAlignment.stretch,
            children: [
              if (title != null)
                Padding(
                  padding: const EdgeInsets.fromLTRB(BpmTokens.edge, 0, BpmTokens.edge, BpmTokens.sm),
                  child: Semantics(header: true, child: Text(title, style: Theme.of(sheet).textTheme.headlineSmall)),
                ),
              Flexible(child: content(sheet)),
            ],
          ),
        ),
      ),
    ),
  );
}

/// One of [options], the current one ticked. Null: closed without a choice; (id: null): "none" was chosen.
Future<({String? id})?> pickOption(
  BuildContext context, {
  required String title,
  required List<SheetOption> options,
  required String? selected,
}) => _sheet(context, title, (_) => _OptionList(options: options, selected: selected));

class _OptionList extends StatefulWidget {
  const _OptionList({required this.options, required this.selected});
  final List<SheetOption> options;
  final String? selected;

  @override
  State<_OptionList> createState() => _OptionListState();
}

class _OptionListState extends State<_OptionList> {
  final _search = TextEditingController();

  @override
  void dispose() {
    _search.dispose();
    super.dispose();
  }

  @override
  Widget build(BuildContext context) {
    final words = searchWords(_search.text);
    final shown = widget.options.where((o) => words.every(searchFold('${o.label} ${o.detail}').contains)).toList();
    return Column(
      mainAxisSize: MainAxisSize.min,
      crossAxisAlignment: CrossAxisAlignment.stretch,
      children: [
        if (widget.options.length > _searchFrom)
          Padding(
            padding: const EdgeInsets.fromLTRB(BpmTokens.edge, 0, BpmTokens.edge, BpmTokens.sm),
            child: TextField(
              controller: _search,
              onChanged: (_) => setState(() {}),
              textInputAction: TextInputAction.search,
              decoration: const InputDecoration(hintText: S.search, prefixIcon: Icon(Icons.search_rounded)),
            ),
          ),
        Flexible(
          child: shown.isEmpty
              ? const EmptyState(Tk.noMatch)
              : ListView(
                  shrinkWrap: true,
                  children: [
                    for (final option in shown)
                      ListTile(
                        leading: option.person ? PersonAvatar(name: option.label, userId: option.id) : null,
                        title: Text(option.label),
                        subtitle: option.detail.isEmpty ? null : Text(option.detail),
                        selected: option.id == widget.selected,
                        trailing: option.id == widget.selected ? const Icon(Icons.check_rounded, color: BpmTokens.link) : null,
                        onTap: () => Navigator.of(context).pop((id: option.id)),
                      ),
                  ],
                ),
        ),
      ],
    );
  }
}

/// A day. Null: closed; (day: null): cleared (offered only when there is one).
Future<({DateTime? day})?> pickDay(BuildContext context, {required String title, required DateTime? current}) {
  final shown = current ?? DateUtils.dateOnly(DateTime.now());
  return _sheet(
    context,
    title,
    (sheet) => SingleChildScrollView(
      child: Column(
        mainAxisSize: MainAxisSize.min,
        crossAxisAlignment: CrossAxisAlignment.stretch,
        children: [
          CalendarDatePicker(
            initialDate: shown,
            firstDate: DateTime(shown.year - 10),
            lastDate: DateTime(shown.year + 10, 12, 31),
            onDateChanged: (day) => Navigator.of(sheet).pop((day: day)),
          ),
          if (current != null)
            Padding(
              padding: const EdgeInsets.fromLTRB(BpmTokens.edge, 0, BpmTokens.edge, BpmTokens.edge),
              child: OutlinedButton(onPressed: () => Navigator.of(sheet).pop((day: null)), child: const Text(Tk.clear)),
            ),
        ],
      ),
    ),
  );
}

/// A short text or a number. Null: closed; (text: null): cleared (offered with [clearable]).
Future<({String? text})?> editText(
  BuildContext context, {
  required String title,
  required String initial,
  bool number = false,
  bool clearable = false,
  String? hint,
  int? maxLength,
}) => _sheet(context, title, (_) => _TextSheet(initial: initial, number: number, clearable: clearable, hint: hint, maxLength: maxLength));

class _TextSheet extends StatefulWidget {
  const _TextSheet({required this.initial, required this.number, required this.clearable, this.hint, this.maxLength});
  final String initial;
  final bool number;
  final bool clearable;
  final String? hint;
  final int? maxLength;

  @override
  State<_TextSheet> createState() => _TextSheetState();
}

class _TextSheetState extends State<_TextSheet> {
  late final _text = TextEditingController(text: widget.initial)
    ..selection = TextSelection(baseOffset: 0, extentOffset: widget.initial.length);

  @override
  void dispose() {
    _text.dispose();
    super.dispose();
  }

  void _save() => Navigator.of(context).pop((text: _text.text.trim()));

  @override
  Widget build(BuildContext context) {
    return Padding(
      padding: const EdgeInsets.fromLTRB(BpmTokens.edge, 0, BpmTokens.edge, BpmTokens.edge),
      child: Column(
        mainAxisSize: MainAxisSize.min,
        crossAxisAlignment: CrossAxisAlignment.stretch,
        children: [
          TextField(
            controller: _text,
            autofocus: true,
            maxLength: widget.maxLength,
            keyboardType: widget.number ? const TextInputType.numberWithOptions(decimal: true) : TextInputType.text,
            textCapitalization: widget.number ? TextCapitalization.none : TextCapitalization.sentences,
            textInputAction: TextInputAction.done,
            onSubmitted: (_) => _save(),
            decoration: InputDecoration(helperText: widget.hint),
          ),
          const SizedBox(height: BpmTokens.md),
          Row(
            children: [
              if (widget.clearable) ...[
                Expanded(
                  child: OutlinedButton(onPressed: () => Navigator.of(context).pop((text: null)), child: const Text(Tk.clear)),
                ),
                const SizedBox(width: BpmTokens.md),
              ],
              Expanded(
                child: FilledButton(onPressed: _save, child: const Text(S.save)),
              ),
            ],
          ),
        ],
      ),
    );
  }
}

/// Every move the ticket may make from where it is (the server's list), each with the status it leads to.
Future<TicketMoveDto?> pickMove(BuildContext context, List<TicketMoveDto> moves) => _sheet(
  context,
  Tk.moveToTitle,
  (sheet) => ListView(
    shrinkWrap: true,
    children: [
      for (final move in moves)
        ListTile(
          title: Text(moveName(move)),
          trailing: StatusPill(label: move.toStatus, tone: BpmTokens.toneOfTicketCategory(move.toCategory)),
          onTap: () => Navigator.of(sheet).pop(move),
        ),
    ],
  ),
);

/// What can be done with one thing (its long press); the sheet closes before the action runs.
Future<void> showActions(BuildContext context, List<SheetAction> actions) => _sheet<void>(
  context,
  null,
  (sheet) => ListView(
    shrinkWrap: true,
    children: [
      for (final action in actions)
        ListTile(
          leading: Icon(action.icon, color: action.danger ? BpmTokens.errorInk : null),
          title: Text(action.label, style: action.danger ? const TextStyle(color: BpmTokens.errorInk) : null),
          onTap: () {
            Navigator.of(sheet).pop();
            action.run();
          },
        ),
    ],
  ),
);

/// Several of [options] (labels, watchers): each ticked or not; with [typed], a new name can be added too. Null: closed
/// without saving; otherwise the ticked Ids (the new names last).
Future<List<String>?> pickMany(
  BuildContext context, {
  required String title,
  required List<SheetOption> options,
  required List<String> selected,
  bool typed = false,
}) => _sheet(context, title, (_) => _ManyList(options: options, selected: selected, typed: typed));

class _ManyList extends StatefulWidget {
  const _ManyList({required this.options, required this.selected, required this.typed});
  final List<SheetOption> options;
  final List<String> selected;
  final bool typed;

  @override
  State<_ManyList> createState() => _ManyListState();
}

class _ManyListState extends State<_ManyList> {
  final _search = TextEditingController();
  late final _chosen = [...widget.selected];
  // The names typed and added here.
  final _added = <String>[];

  @override
  void dispose() {
    _search.dispose();
    super.dispose();
  }

  // The options, then what is chosen but not among them (a label typed now or before).
  List<SheetOption> get _all => [
    ...widget.options,
    for (final name in {..._added, ...widget.selected.where((id) => !widget.options.any((o) => o.id == id))})
      (id: name, label: name, detail: '', person: false),
  ];

  void _toggle(String id) => setState(() => _chosen.contains(id) ? _chosen.remove(id) : _chosen.add(id));

  void _addTyped() {
    final name = _search.text.trim();
    if (name.isEmpty) return;
    final known = _all.where((o) => o.label.toLowerCase() == name.toLowerCase()).firstOrNull;
    setState(() {
      if (known == null) _added.add(name);
      final id = known?.id ?? name;
      if (!_chosen.contains(id)) _chosen.add(id);
      _search.clear();
    });
  }

  @override
  Widget build(BuildContext context) {
    final words = searchWords(_search.text);
    final shown = _all.where((o) => words.every(searchFold('${o.label} ${o.detail}').contains)).toList();
    return Column(
      mainAxisSize: MainAxisSize.min,
      crossAxisAlignment: CrossAxisAlignment.stretch,
      children: [
        if (widget.typed || _all.length > _searchFrom)
          Padding(
            padding: const EdgeInsets.fromLTRB(BpmTokens.edge, 0, BpmTokens.edge, BpmTokens.sm),
            child: TextField(
              controller: _search,
              onChanged: (_) => setState(() {}),
              onSubmitted: widget.typed ? (_) => _addTyped() : null,
              textInputAction: widget.typed ? TextInputAction.done : TextInputAction.search,
              decoration: InputDecoration(
                hintText: widget.typed ? Tk.newLabelHint : S.search,
                prefixIcon: const Icon(Icons.search_rounded),
                suffixIcon: widget.typed && _search.text.trim().isNotEmpty
                    ? IconButton(tooltip: Tk.add, icon: const Icon(Icons.add_rounded), onPressed: _addTyped)
                    : null,
              ),
            ),
          ),
        Flexible(
          child: shown.isEmpty
              ? EmptyState(widget.typed ? Tk.newLabelHint : Tk.noMatch)
              : ListView(
                  shrinkWrap: true,
                  children: [
                    for (final option in shown)
                      CheckboxListTile(
                        secondary: option.person ? PersonAvatar(name: option.label, userId: option.id) : null,
                        title: Text(option.label),
                        subtitle: option.detail.isEmpty ? null : Text(option.detail),
                        value: _chosen.contains(option.id),
                        onChanged: (_) => _toggle(option.id!),
                      ),
                  ],
                ),
        ),
        Padding(
          padding: const EdgeInsets.fromLTRB(BpmTokens.edge, BpmTokens.sm, BpmTokens.edge, BpmTokens.edge),
          child: FilledButton(onPressed: () => Navigator.of(context).pop([..._chosen]), child: const Text(S.save)),
        ),
      ],
    );
  }
}

/// What "Log work" sends: how long, on which day, a note.
typedef WorkLog = ({String duration, DateTime day, String note});

/// Time spent on the ticket: how long ("2h", "45m"), the day (today at first), a note. Null: closed.
Future<WorkLog?> logWorkSheet(BuildContext context) => _sheet(context, Tk.logWork, (_) => const _LogWorkSheet());

class _LogWorkSheet extends StatefulWidget {
  const _LogWorkSheet();

  @override
  State<_LogWorkSheet> createState() => _LogWorkSheetState();
}

class _LogWorkSheetState extends State<_LogWorkSheet> {
  final _duration = TextEditingController();
  final _note = TextEditingController();
  DateTime _day = DateUtils.dateOnly(DateTime.now());

  @override
  void dispose() {
    _duration.dispose();
    _note.dispose();
    super.dispose();
  }

  Future<void> _chooseDay() async {
    final chosen = await showDatePicker(
      context: context,
      initialDate: _day,
      firstDate: DateTime(_day.year - 5),
      lastDate: DateTime(_day.year + 1, 12, 31),
    );
    if (chosen != null) setState(() => _day = chosen);
  }

  void _save() {
    final duration = _duration.text.trim();
    if (duration.isEmpty) return;
    Navigator.of(context).pop((duration: duration, day: _day, note: _note.text.trim()));
  }

  @override
  Widget build(BuildContext context) {
    return SingleChildScrollView(
      padding: const EdgeInsets.fromLTRB(BpmTokens.edge, 0, BpmTokens.edge, BpmTokens.edge),
      child: Column(
        mainAxisSize: MainAxisSize.min,
        crossAxisAlignment: CrossAxisAlignment.stretch,
        children: [
          const FieldLabel(Tk.duration),
          TextField(
            controller: _duration,
            autofocus: true,
            textInputAction: TextInputAction.next,
            decoration: const InputDecoration(hintText: Tk.durationHint),
            onChanged: (_) => setState(() {}),
          ),
          const SizedBox(height: BpmTokens.md),
          const FieldLabel(Tk.day),
          OutlinedButton.icon(
            onPressed: () => unawaited(_chooseDay()),
            icon: const Icon(Icons.event_outlined),
            label: Text(Format.day(_day)),
          ),
          const SizedBox(height: BpmTokens.md),
          const FieldLabel(Tk.note),
          TextField(controller: _note, minLines: 2, maxLines: 5, maxLength: 1000, textCapitalization: TextCapitalization.sentences),
          const SizedBox(height: BpmTokens.sm),
          FilledButton(onPressed: _duration.text.trim().isEmpty ? null : _save, child: const Text(Tk.logWork)),
        ],
      ),
    );
  }
}

/// What "Link a ticket" sends: the link type, the side this ticket reads ("blocks" or "is blocked by"), the other key.
typedef NewLink = ({String typeId, bool outward, String key});

/// A link to another ticket: how this one relates to it (each type read from both sides) and the other's key. Null: closed.
Future<NewLink?> linkSheet(BuildContext context, List<TicketLinkTypeOptionDto> types) =>
    _sheet(context, Tk.linkTicket, (_) => _LinkSheet(types: types));

class _LinkSheet extends StatefulWidget {
  const _LinkSheet({required this.types});
  final List<TicketLinkTypeOptionDto> types;

  @override
  State<_LinkSheet> createState() => _LinkSheetState();
}

class _LinkSheetState extends State<_LinkSheet> {
  final _key = TextEditingController();
  late final _ways = [
    for (final t in widget.types) ...[
      (typeId: t.id, outward: true, label: t.outward),
      if (t.inward != t.outward) (typeId: t.id, outward: false, label: t.inward),
    ],
  ];
  late var _way = _ways.first;

  @override
  void dispose() {
    _key.dispose();
    super.dispose();
  }

  void _save() {
    final key = _key.text.trim().toUpperCase();
    if (key.isEmpty) return;
    Navigator.of(context).pop((typeId: _way.typeId, outward: _way.outward, key: key));
  }

  @override
  Widget build(BuildContext context) {
    return SingleChildScrollView(
      padding: const EdgeInsets.fromLTRB(BpmTokens.edge, 0, BpmTokens.edge, BpmTokens.edge),
      child: Column(
        mainAxisSize: MainAxisSize.min,
        crossAxisAlignment: CrossAxisAlignment.stretch,
        children: [
          const FieldLabel(Tk.linkHow),
          DropdownButtonFormField(
            initialValue: _way,
            isExpanded: true,
            items: [for (final way in _ways) DropdownMenuItem(value: way, child: Text(way.label))],
            onChanged: (way) => setState(() => _way = way ?? _way),
          ),
          const SizedBox(height: BpmTokens.md),
          const FieldLabel(Tk.otherKey),
          TextField(
            controller: _key,
            autofocus: true,
            textCapitalization: TextCapitalization.characters,
            textInputAction: TextInputAction.done,
            onSubmitted: (_) => _save(),
            onChanged: (_) => setState(() {}),
            decoration: const InputDecoration(hintText: Tk.otherKeyHint),
          ),
          const SizedBox(height: BpmTokens.md),
          FilledButton(onPressed: _key.text.trim().isEmpty ? null : _save, child: const Text(Tk.link)),
        ],
      ),
    );
  }
}

/// The day as the server takes it (yyyy-MM-dd).
String dayText(DateTime day) =>
    '${day.year.toString().padLeft(4, '0')}-${day.month.toString().padLeft(2, '0')}-${day.day.toString().padLeft(2, '0')}';

/// A custom field's value, chosen by its kind (Text, Number, Date, Bool, Option, User) as the server takes it: an
/// option's or person's Id, true / false, a day, a number with a dot, the text. Null: closed; (value: null): none
/// (offered with [clearable]).
Future<({String? value})?> pickFieldValue(
  BuildContext context, {
  required String title,
  required String type,
  required String? value,
  List<TicketOptionDto> options = const [],
  List<PersonOptionDto> people = const [],
  bool clearable = true,
}) async {
  Future<({String? value})?> choose(List<SheetOption> choices) async {
    final chosen = await pickOption(
      context,
      title: title,
      selected: value,
      options: [if (clearable) (id: null, label: Tk.none, detail: '', person: false), ...choices],
    );
    return chosen == null ? null : (value: chosen.id);
  }

  switch (type) {
    case 'Option':
      return choose([for (final o in options) (id: o.id, label: o.name, detail: '', person: false)]);
    case 'User':
      return choose([for (final p in people) (id: p.id, label: p.name, detail: p.detail, person: true)]);
    case 'Bool':
      return choose([(id: 'true', label: Tk.yes, detail: '', person: false), (id: 'false', label: Tk.no, detail: '', person: false)]);
    case 'Date':
      final chosen = await pickDay(context, title: title, current: DateTime.tryParse(value ?? ''));
      if (chosen == null || (chosen.day == null && !clearable)) return null;
      return (value: chosen.day == null ? null : dayText(chosen.day!));
    default:
      final number = type == 'Number';
      final chosen = await editText(context, title: title, initial: value ?? '', number: number, clearable: clearable && value != null);
      if (chosen == null) return null;
      // The server reads a dot; a phone may type a comma.
      final text = number ? chosen.text?.replaceAll(',', '.') : chosen.text;
      return (value: text == null || text.isEmpty ? null : text);
  }
}
