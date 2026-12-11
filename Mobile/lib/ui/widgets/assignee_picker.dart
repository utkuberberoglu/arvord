import 'dart:async';

import 'package:flutter/material.dart';

import '../../api/api_client.dart';
import '../../api/models.g.dart';
import '../../l10n/strings.dart';
import '../bpm_tokens.dart';
import '../search_words.dart';
import 'basics.dart';
import 'controls.dart';

/// "Who" - people, positions, departments (the backend's Assignments; the web's assignee-picker.ts): the choices,
/// their names and details are the server's (FlowAssigneeDto). One place for how a target is keyed, named, denied and
/// sent, drawn as a row, and picked - a delegation's delegates, a step delegated at the moment, a filter's person.
class Assignees {
  Assignees._();

  /// A target is its kind and the Id it needs (the same one once per list).
  static String keyOf(FlowAssigneeDto t) => '${t.type}|${t.userId ?? ''}|${t.positionId ?? ''}|${t.departmentId ?? ''}';

  /// Its own name, or the server's phrase for it when it has none.
  static String nameOf(FlowAssigneeDto t) => t.name.isNotEmpty ? t.name : t.label;

  /// The same target, denied: its people cannot act even when a department or position above names them (denied
  /// always wins; removing the row takes it back).
  static FlowAssigneeDto denied(FlowAssigneeDto t) => FlowAssigneeDto.fromJson(t.toJson())..isExcluded = true;

  /// A list as a request sends it.
  static List<AssigneeRequest> requestOf(List<FlowAssigneeDto> list) => [
    for (final t in list)
      AssigneeRequest(type: t.type, userId: t.userId, positionId: t.positionId, departmentId: t.departmentId, excluded: t.isExcluded),
  ];
}

/// A target's face (DESIGN.md: people are round, things are square): a person's initials, a position's badge, a
/// department's building.
class AssigneeAvatar extends StatelessWidget {
  const AssigneeAvatar(this.target, {super.key, this.size = BpmTokens.xxl});

  final FlowAssigneeDto target;
  final double size;

  @override
  Widget build(BuildContext context) => switch (target.type) {
    'User' => PersonAvatar(name: Assignees.nameOf(target), userId: target.userId, size: size),
    'Department' => EntityAvatar(icon: Icons.apartment_rounded, size: size),
    _ => EntityAvatar(icon: Icons.badge_rounded, size: size),
  };
}

/// A chosen target in a list: its face, name, kind and detail; denied ones red and struck through with "Denied".
/// [onDeny] / [onRemove] null: not offered (read-only, or already denied); [busy]: a change is being saved.
class AssigneeRow extends StatelessWidget {
  const AssigneeRow({super.key, required this.target, this.onDeny, this.onRemove, this.busy = false});

  final FlowAssigneeDto target;
  final VoidCallback? onDeny;
  final VoidCallback? onRemove;
  final bool busy;

  @override
  Widget build(BuildContext context) {
    final text = Theme.of(context).textTheme;
    final name = Assignees.nameOf(target);
    final denied = target.isExcluded;
    return Padding(
      padding: const EdgeInsets.fromLTRB(BpmTokens.edge, BpmTokens.xs, BpmTokens.xs, BpmTokens.xs),
      child: Row(
        children: [
          AssigneeAvatar(target),
          const SizedBox(width: BpmTokens.md),
          Expanded(
            child: Column(
              crossAxisAlignment: CrossAxisAlignment.start,
              children: [
                Text(
                  name,
                  style: denied
                      ? text.titleSmall?.copyWith(
                          color: BpmTokens.errorInk,
                          decoration: TextDecoration.lineThrough,
                          decorationColor: BpmTokens.errorInk,
                        )
                      : text.titleSmall,
                ),
                Text([S.kind(target.type), target.detail].where((t) => t.isNotEmpty).join(' · '), style: text.bodySmall),
              ],
            ),
          ),
          if (denied)
            const Padding(
              padding: EdgeInsets.symmetric(horizontal: BpmTokens.sm),
              child: ToneChip(label: S.denied, tone: Tone.danger),
            )
          else if (onDeny != null)
            TextButton(
              style: TextButton.styleFrom(foregroundColor: BpmTokens.errorInk),
              onPressed: busy ? null : onDeny,
              child: Text(S.deny, semanticsLabel: S.denyLabel(name)),
            ),
          if (onRemove != null)
            IconButton(tooltip: S.removeLabel(name), icon: const Icon(Icons.close_rounded), onPressed: busy ? null : onRemove),
        ],
      ),
    );
  }
}

/// What a pick gives back: the chosen targets (one, in a single pick), or - when the sheet takes them - the typed words.
typedef AssigneePick = ({List<FlowAssigneeDto> chosen, String words});

/// A sheet that picks from the server's choices: a search over names, details and kinds, the matches grouped by kind.
/// A single pick ([multiple] false) ends on a tap; a multiple one ticks and unticks, starting from [chosen] (their
/// denials kept), and ends with Done. [takesWords]: the typed words are a pick too - for a filter the server matches by
/// part of a name.
Future<AssigneePick?> pickAssignees(
  BuildContext context, {
  required String title,
  required Future<List<FlowAssigneeDto>> Function() load,
  List<FlowAssigneeDto> chosen = const [],
  bool multiple = false,
  bool takesWords = false,
}) => showModalBottomSheet<AssigneePick>(
  context: context,
  isScrollControlled: true,
  useSafeArea: true,
  builder: (_) => FractionallySizedBox(
    heightFactor: 0.9,
    child: _Picker(title: title, load: load, chosen: chosen, multiple: multiple, takesWords: takesWords),
  ),
);

/// The kinds in the order they are listed (EXPERIENCE.md §7: Person / Position / Department).
const _kinds = ['User', 'Position', 'Department'];

/// Matches shown at once; typing narrows the rest, as the web's picker does.
const _shownAtOnce = 60;

class _Picker extends StatefulWidget {
  const _Picker({required this.title, required this.load, required this.chosen, required this.multiple, required this.takesWords});

  final String title;
  final Future<List<FlowAssigneeDto>> Function() load;
  final List<FlowAssigneeDto> chosen;
  final bool multiple;
  final bool takesWords;

  @override
  State<_Picker> createState() => _PickerState();
}

class _PickerState extends State<_Picker> {
  List<FlowAssigneeDto>? _options;
  ApiException? _error;
  String _words = '';
  late final List<FlowAssigneeDto> _chosen = [...widget.chosen];

  @override
  void initState() {
    super.initState();
    unawaited(_fetch());
  }

  Future<void> _fetch() async {
    try {
      final options = await widget.load();
      if (mounted) setState(() => _options = options);
    } on ApiException catch (e) {
      if (mounted) setState(() => _error = e);
    }
  }

  // Every word in the name, the detail or the kind; kind by kind, each in the server's order.
  List<FlowAssigneeDto> _found() {
    final words = searchWords(_words);
    bool matches(FlowAssigneeDto o) => words.every(searchFold('${o.label} ${o.name} ${o.detail} ${S.kind(o.type)}').contains);
    final options = _options ?? const [];
    return [
      for (final kind in _kinds) ...options.where((o) => o.type == kind && matches(o)),
      ...options.where((o) => !_kinds.contains(o.type) && matches(o)),
    ];
  }

  bool _isChosen(FlowAssigneeDto option) => _chosen.any((c) => Assignees.keyOf(c) == Assignees.keyOf(option));

  void _tap(FlowAssigneeDto option) {
    if (!widget.multiple) {
      Navigator.of(context).pop<AssigneePick>((chosen: [option], words: ''));
      return;
    }
    setState(() {
      if (_isChosen(option)) {
        _chosen.removeWhere((c) => Assignees.keyOf(c) == Assignees.keyOf(option));
      } else {
        _chosen.add(option);
      }
    });
  }

  void _takeWords() => Navigator.of(context).pop<AssigneePick>((chosen: const [], words: _words));

  @override
  Widget build(BuildContext context) {
    return Padding(
      padding: EdgeInsets.only(bottom: MediaQuery.viewInsetsOf(context).bottom),
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.stretch,
        children: [
          Padding(
            padding: const EdgeInsets.symmetric(horizontal: BpmTokens.edge),
            child: Text(widget.title, style: Theme.of(context).textTheme.headlineSmall),
          ),
          Padding(
            padding: const EdgeInsets.fromLTRB(BpmTokens.edge, BpmTokens.sm, BpmTokens.edge, BpmTokens.xs),
            child: SearchField(
              hint: S.searchTargets,
              autofocus: true,
              onChanged: (words) => setState(() => _words = words.trim()),
              onSubmitted: widget.takesWords
                  ? (_) {
                      if (_words.isNotEmpty) _takeWords();
                    }
                  : null,
            ),
          ),
          Expanded(child: _list()),
          if (widget.multiple)
            SafeArea(
              top: false,
              child: Padding(
                padding: const EdgeInsets.fromLTRB(BpmTokens.edge, BpmTokens.sm, BpmTokens.edge, BpmTokens.edge),
                child: FilledButton(
                  onPressed: () => Navigator.of(context).pop<AssigneePick>((chosen: _chosen, words: '')),
                  child: const Text(S.done),
                ),
              ),
            ),
        ],
      ),
    );
  }

  Widget _list() {
    if (_error != null) {
      return ErrorState(
        _error!.message,
        onRetry: () {
          setState(() => _error = null);
          unawaited(_fetch());
        },
      );
    }
    if (_options == null) return const Center(child: CircularProgressIndicator());
    final found = _found();
    final shown = found.take(_shownAtOnce).toList();
    final grouped = {for (final o in shown) o.type}.length > 1;
    final rows = <Widget>[
      if (widget.takesWords && _words.isNotEmpty)
        _PickRow(
          leading: const EntityAvatar(icon: Icons.search_rounded, size: BpmTokens.xxl, neutral: true),
          title: S.anyName(_words),
          onTap: _takeWords,
        ),
    ];
    var group = '';
    for (final option in shown) {
      if (grouped && option.type != group) {
        group = option.type;
        rows.add(ListHeader(S.kindGroup(group)));
      }
      final chosen = widget.multiple && _isChosen(option);
      rows.add(
        _PickRow(
          leading: AssigneeAvatar(option),
          title: Assignees.nameOf(option),
          detail: option.detail,
          trailing: chosen ? const Icon(Icons.check_rounded, color: BpmTokens.link) : null,
          selected: chosen,
          onTap: () => _tap(option),
        ),
      );
    }
    if (found.length > shown.length) {
      rows.add(
        Padding(
          padding: const EdgeInsets.all(BpmTokens.edge),
          child: Text(S.moreMatches(found.length - shown.length), style: Theme.of(context).textTheme.bodySmall),
        ),
      );
    }
    if (found.isEmpty) rows.add(EmptyState(_words.isEmpty ? S.noChoices : S.nobodyMatches(_words)));
    return ListView(
      padding: const EdgeInsets.only(bottom: BpmTokens.xl),
      children: rows,
    );
  }
}

class _PickRow extends StatelessWidget {
  const _PickRow({required this.leading, required this.title, required this.onTap, this.detail = '', this.trailing, this.selected = false});

  final Widget leading;
  final String title;
  final String detail;
  final Widget? trailing;
  final bool selected;
  final VoidCallback onTap;

  @override
  Widget build(BuildContext context) {
    final text = Theme.of(context).textTheme;
    return Semantics(
      selected: selected,
      child: MergeSemantics(
        child: InkWell(
          onTap: onTap,
          child: ConstrainedBox(
            constraints: const BoxConstraints(minHeight: BpmTokens.touch + BpmTokens.sm),
            child: Padding(
              padding: const EdgeInsets.symmetric(horizontal: BpmTokens.edge, vertical: BpmTokens.sm),
              child: Row(
                children: [
                  leading,
                  const SizedBox(width: BpmTokens.md),
                  Expanded(
                    child: Column(
                      crossAxisAlignment: CrossAxisAlignment.start,
                      children: [
                        Text(title, style: text.titleSmall),
                        if (detail.isNotEmpty) Text(detail, maxLines: 1, overflow: TextOverflow.ellipsis, style: text.bodySmall),
                      ],
                    ),
                  ),
                  ?trailing,
                ],
              ),
            ),
          ),
        ),
      ),
    );
  }
}
