import 'dart:async';

import 'package:flutter/material.dart';

import '../api/api_client.dart';
import '../api/models.g.dart';
import '../app_services.dart';
import '../l10n/strings.dart';
import '../ui/ui.dart';
import 'delegates_editor.dart';
import 'me_strings.dart';

/// My delegations (EXPERIENCE.md §13): the person's own - the ones they gave and the ones that reach them -, each with
/// its state, its days and its delegates; a new one; ending a running one, removing one not started. Who may do what,
/// overlaps and each state are the server's (api/Delegations); every change answers the whole list again. Everyone's
/// delegations stay on the web for administrators.
class DelegationsPage extends StatefulWidget {
  const DelegationsPage({super.key});

  @override
  State<DelegationsPage> createState() => _DelegationsPageState();
}

class _DelegationsPageState extends State<DelegationsPage> {
  late AppServices _services;
  bool _started = false;
  DelegationsDto? _screen;
  String? _error;

  /// The delegation being ended or removed.
  String? _changing;

  @override
  void didChangeDependencies() {
    super.didChangeDependencies();
    if (_started) return;
    _started = true;
    _services = AppServices.of(context);
    unawaited(_load());
  }

  Future<void> _load({bool asked = false}) async {
    try {
      final screen = DelegationsDto.fromJson(await _services.api.getObject('Delegations'));
      if (mounted) {
        setState(() {
          _screen = screen;
          _error = null;
        });
      }
    } on ApiException catch (e) {
      if (!mounted) return;
      if (_screen == null) {
        setState(() => _error = e.message);
      } else if (asked) {
        showSnack(context, e.message, tone: Tone.danger);
      }
    }
  }

  Future<void> _change(DelegationDto d, {required bool end}) async {
    final sure = await confirmStep(
      context,
      title: end ? M.endAsk : M.removeAsk,
      line: end ? M.endLine : M.removeLine,
      action: end ? M.endNow : S.remove,
    );
    if (!sure || !mounted) return;
    setState(() => _changing = d.id);
    try {
      final answer = end
          ? await _services.api.post('Delegations/${d.id}/End', const <String, Object?>{})
          : await _services.api.delete('Delegations/${d.id}');
      if (!mounted) return;
      setState(() => _screen = DelegationsDto.fromJson(answer! as Map<String, dynamic>));
      showSnack(context, end ? M.delegationEnded : M.delegationRemoved, tone: Tone.success);
    } on ApiException catch (e) {
      if (mounted) showSnack(context, e.message, tone: Tone.danger);
    } finally {
      if (mounted) setState(() => _changing = null);
    }
  }

  Future<void> _new() async {
    final answer = await Navigator.of(
      context,
    ).push<DelegationsDto>(MaterialPageRoute(builder: (_) => _NewDelegationPage(targets: _screen?.targets ?? const [])));
    if (answer == null || !mounted) return;
    setState(() => _screen = answer);
    showSnack(context, M.delegationSaved, tone: Tone.success);
  }

  void _retry() {
    setState(() => _error = null);
    unawaited(_load());
  }

  @override
  Widget build(BuildContext context) {
    final screen = _screen;
    return Scaffold(
      backgroundColor: BpmTokens.surface,
      appBar: PushedBar(
        title: M.myDelegations,
        actions: [if (screen != null) IconButton(tooltip: M.newDelegation, onPressed: _new, icon: const Icon(Icons.add_rounded))],
      ),
      body: _error != null
          ? ErrorState(_error!, onRetry: _retry)
          : screen == null
          ? const SkeletonList(cards: 3)
          : RefreshIndicator(
              onRefresh: () => _load(asked: true),
              child: ListView(
                physics: const AlwaysScrollableScrollPhysics(),
                padding: const EdgeInsets.only(bottom: BpmTokens.xl),
                children: [
                  Padding(
                    padding: const EdgeInsets.fromLTRB(BpmTokens.edge, BpmTokens.sm, BpmTokens.edge, BpmTokens.sm),
                    child: Text(M.delegationsLead, style: Theme.of(context).textTheme.bodySmall),
                  ),
                  if (screen.delegations.isEmpty)
                    EmptyState(M.noDelegations, action: M.newDelegation, onAction: _new)
                  else
                    for (final d in screen.delegations) ...[
                      const Divider(),
                      _DelegationRow(
                        delegation: d,
                        mine: d.fromUserId == screen.userId,
                        changing: _changing == d.id,
                        onEnd: d.canEnd && _changing == null ? () => unawaited(_change(d, end: true)) : null,
                        onRemove: d.canRemove && _changing == null ? () => unawaited(_change(d, end: false)) : null,
                      ),
                    ],
                ],
              ),
            ),
    );
  }
}

/// One delegation: whose tasks go to whom (the delegates, or the person whose tasks the reader covers), its state, its
/// days; End now / Remove when the server allows them.
class _DelegationRow extends StatelessWidget {
  const _DelegationRow({required this.delegation, required this.mine, required this.changing, this.onEnd, this.onRemove});
  final DelegationDto delegation;
  final bool mine;
  final bool changing;
  final VoidCallback? onEnd;
  final VoidCallback? onRemove;

  // The server's moments as days when they fall on a day's start (the end is exclusive: its day is the one before).
  static String _period(DelegationDto d) {
    bool startOfDay(DateTime t) => t.hour == 0 && t.minute == 0 && t.second == 0;
    final start = d.startDate.toLocal();
    final end = d.endDate.toLocal();
    return M.period(
      startOfDay(start) ? Format.day(start) : Format.dateTime(start),
      startOfDay(end) ? M.untilEndOf(Format.day(end.subtract(const Duration(milliseconds: 1)))) : M.until(Format.dateTime(end)),
    );
  }

  @override
  Widget build(BuildContext context) {
    final text = Theme.of(context).textTheme;
    final d = delegation;
    return Padding(
      padding: const EdgeInsets.fromLTRB(BpmTokens.edge, BpmTokens.md, BpmTokens.edge, BpmTokens.md),
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.stretch,
        children: [
          Row(
            crossAxisAlignment: CrossAxisAlignment.start,
            children: [
              Expanded(child: Text(mine ? d.toName : d.fromName, style: text.titleSmall)),
              const SizedBox(width: BpmTokens.sm),
              StatusPill(label: M.delegationState(d.state), tone: BpmTokens.toneOfDelegation(d.state)),
            ],
          ),
          const SizedBox(height: BpmTokens.xs),
          Text(mine ? M.coversYou : M.youCover, style: text.bodySmall),
          Text(_period(d), style: text.bodySmall),
          if (changing)
            const Align(
              alignment: Alignment.centerRight,
              child: Padding(padding: EdgeInsets.all(BpmTokens.md), child: BpmSpinner()),
            )
          else if (onEnd != null || onRemove != null)
            Align(
              alignment: Alignment.centerRight,
              child: Row(
                mainAxisSize: MainAxisSize.min,
                children: [
                  if (onEnd != null) TextButton(onPressed: onEnd, child: const Text(M.endNow)),
                  if (onRemove != null)
                    TextButton(
                      onPressed: onRemove,
                      style: TextButton.styleFrom(foregroundColor: BpmTokens.errorInk),
                      child: const Text(S.remove),
                    ),
                ],
              ),
            ),
        ],
      ),
    );
  }
}

/// A new delegation: the first and the last day (local days: from the start of the first to the end of the last), and
/// the delegates. The server checks the rest (days from today on, no overlap, someone besides the person) and its
/// refusal is shown as it words it.
class _NewDelegationPage extends StatefulWidget {
  const _NewDelegationPage({required this.targets});
  final List<FlowAssigneeDto> targets;

  @override
  State<_NewDelegationPage> createState() => _NewDelegationPageState();
}

class _NewDelegationPageState extends State<_NewDelegationPage> {
  late DateTime _first = DateUtils.dateOnly(DateTime.now());
  late DateTime _last = _first;
  List<FlowAssigneeDto> _chosen = const [];
  bool _busy = false;
  String? _error;

  Future<void> _pickFirst() async {
    final today = DateUtils.dateOnly(DateTime.now());
    final day = await showDatePicker(
      context: context,
      helpText: M.fromDay,
      initialDate: _first,
      firstDate: today,
      lastDate: DateTime(today.year + 5, 12, 31),
    );
    if (day == null) return;
    setState(() {
      _first = day;
      if (_last.isBefore(day)) _last = day;
    });
  }

  Future<void> _pickLast() async {
    final day = await showDatePicker(
      context: context,
      helpText: M.toDay,
      initialDate: _last,
      firstDate: _first,
      lastDate: DateTime(_first.year + 5, 12, 31),
    );
    if (day != null) setState(() => _last = day);
  }

  Future<void> _save() async {
    setState(() {
      _busy = true;
      _error = null;
    });
    try {
      final answer = await AppServices.of(context).api.post(
        'Delegations',
        CreateDelegationRequest(
          delegates: Assignees.requestOf(_chosen),
          // The start of the first day and the start of the day after the last (the end is exclusive), local time.
          startDate: DateTime(_first.year, _first.month, _first.day),
          endDate: DateTime(_last.year, _last.month, _last.day + 1),
        ).toJson(),
      );
      if (mounted) Navigator.of(context).pop(DelegationsDto.fromJson(answer! as Map<String, dynamic>));
    } on ApiException catch (e) {
      if (mounted) setState(() => _error = e.message);
    } finally {
      if (mounted) setState(() => _busy = false);
    }
  }

  @override
  Widget build(BuildContext context) {
    return Scaffold(
      backgroundColor: BpmTokens.surface,
      appBar: const PushedBar(title: M.newDelegation),
      body: ListView(
        padding: const EdgeInsets.fromLTRB(BpmTokens.edge, BpmTokens.sm, BpmTokens.edge, BpmTokens.xl),
        children: [
          Text(M.delegationsLead, style: Theme.of(context).textTheme.bodySmall),
          const FieldLabel(M.fromDay),
          _DayField(text: Format.day(_first), onTap: _busy ? null : _pickFirst),
          const FieldLabel(M.toDay),
          // The last day is included: the delegation runs until its end.
          _DayField(text: M.untilEndOf(Format.day(_last)), onTap: _busy ? null : _pickLast),
          const FieldLabel(M.delegates),
          DelegatesEditor(
            options: widget.targets,
            chosen: _chosen,
            enabled: !_busy,
            onChanged: (chosen) => setState(() => _chosen = chosen),
          ),
          if (_error != null) ErrorBanner(_error!),
        ],
      ),
      bottomNavigationBar: ActionBar(actions: [BarAction(S.save, _busy ? null : _save, primary: true, busy: _busy)]),
    );
  }
}

/// A day, looking like a field; a tap opens the calendar.
class _DayField extends StatelessWidget {
  const _DayField({required this.text, required this.onTap});
  final String text;
  final VoidCallback? onTap;

  @override
  Widget build(BuildContext context) {
    final radius = BorderRadius.circular(BpmTokens.radiusControl);
    return Semantics(
      button: true,
      hint: M.chooseDay,
      child: Material(
        color: BpmTokens.surface,
        shape: RoundedRectangleBorder(
          borderRadius: radius,
          side: const BorderSide(color: BpmTokens.contour),
        ),
        child: InkWell(
          onTap: onTap,
          borderRadius: radius,
          child: Container(
            constraints: const BoxConstraints(minHeight: BpmTokens.touch),
            padding: const EdgeInsets.symmetric(horizontal: BpmTokens.md),
            child: Row(
              children: [
                Expanded(child: Text(text, style: Theme.of(context).textTheme.bodyLarge)),
                const Icon(Icons.calendar_today_rounded, size: 20, color: BpmTokens.textMuted),
              ],
            ),
          ),
        ),
      ),
    );
  }
}
