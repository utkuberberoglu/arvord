import 'dart:async';

import 'package:flutter/material.dart';

import '../api/models.g.dart';
import '../l10n/strings.dart';
import '../ui/ui.dart';
import 'process_widgets.dart';
import 'processes_strings.dart';
import 'search_screen.dart';

/// A process's own page (EXPERIENCE.md §6; the web's process.html, GET api/Processes/{id}/Page): Start when the person
/// may, and the processes of it they and their team took part in (administrators: all) - by status with the backend's
/// counts, for one person (who started it, or who it waits for: part of a name, as the backend matches it), newest
/// first, the first 100. The chips show what the answer says it holds; a row opens the flow.
class ProcessScreen extends StatefulWidget {
  const ProcessScreen({super.key, required this.templateId, this.name});
  final String templateId;
  final String? name;

  @override
  State<ProcessScreen> createState() => _ProcessScreenState();
}

class _ProcessScreenState extends State<ProcessScreen> with ScreenData<ProcessScreen, ProcessPageDto> {
  static const _views = ['All', 'Running', 'Stuck', 'Completed', 'Cancelled'];

  String _view = 'All';
  String _person = '';
  bool _switching = false;

  @override
  List<String> get news => const ['task.opened', 'task.closed'];

  @override
  Future<ProcessPageDto> fetch() async =>
      ProcessPageDto.fromJson(await services.api.getObject('Processes/${widget.templateId}/Page', {'view': _view, 'person': _person}));

  Future<void> _show({String? view, String? person}) async {
    setState(() {
      _view = view ?? _view;
      _person = person ?? _person;
      _switching = true;
    });
    await reload(loud: true);
    if (!mounted) return;
    // What is asked next is what the answer holds (a failed change keeps the list it had).
    setState(() {
      _view = data?.list?.view ?? _view;
      _person = data?.list?.person ?? _person;
      _switching = false;
    });
  }

  Future<void> _pickPerson() async {
    final api = services.api;
    final pick = await pickAssignees(
      context,
      title: P.personTitle,
      takesWords: true,
      // The company's people: the chat's picker is the list everyone may read.
      load: () async => ChatPickerDto.fromJson(await api.getObject('Chat/Picker')).targets.where((t) => t.type == 'User').toList(),
    );
    if (pick != null && mounted) await _show(person: pick.chosen.isEmpty ? pick.words : Assignees.nameOf(pick.chosen.first));
  }

  // The menu group the process sits in, as the menu names it.
  String? _group() {
    final me = services.me.me;
    final groupId = me?.processes.where((p) => p.id == widget.templateId).firstOrNull?.groupId;
    return me?.groups.where((g) => g.id == groupId).firstOrNull?.name;
  }

  @override
  Widget build(BuildContext context) {
    final name = data?.name ?? widget.name ?? '';
    return Scaffold(
      appBar: PushedBar(
        title: name,
        subtitle: _group(),
        actions: [
          IconButton(
            tooltip: P.searchTitle,
            icon: const Icon(Icons.search_rounded),
            onPressed: () => Navigator.of(context).push(
              MaterialPageRoute<void>(
                builder: (_) => SearchScreen(processId: widget.templateId, processName: name),
              ),
            ),
          ),
        ],
      ),
      body: loaded((page) => _page(page, page.list ?? ProcessMonitorDto())),
    );
  }

  Widget _page(ProcessPageDto page, ProcessMonitorDto list) {
    final text = Theme.of(context).textTheme;
    final filtered = list.view != 'All' || list.person.isNotEmpty;
    return RefreshIndicator(
      onRefresh: () => reload(loud: true),
      child: ListView(
        physics: const AlwaysScrollableScrollPhysics(),
        padding: const EdgeInsets.only(bottom: BpmTokens.xl),
        children: [
          if (page.canStart)
            Padding(
              padding: const EdgeInsets.fromLTRB(BpmTokens.edge, BpmTokens.md, BpmTokens.edge, 0),
              child: FilledButton.icon(
                onPressed: () => services.navigation.openStart(widget.templateId, title: page.name),
                icon: const Icon(Icons.add_rounded),
                label: const Text(P.start),
              ),
            ),
          Semantics(
            container: true,
            label: P.views,
            child: SingleChildScrollView(
              scrollDirection: Axis.horizontal,
              padding: const EdgeInsets.fromLTRB(BpmTokens.edge, BpmTokens.xs, BpmTokens.edge, 0),
              child: Row(
                children: [
                  for (final view in _views)
                    Padding(
                      padding: const EdgeInsets.only(right: BpmTokens.sm),
                      child: FilterPill(
                        label: P.view(view),
                        count: _count(list, view),
                        selected: list.view == view,
                        onTap: _switching ? null : () => unawaited(_show(view: view)),
                      ),
                    ),
                ],
              ),
            ),
          ),
          Padding(
            padding: const EdgeInsets.symmetric(horizontal: BpmTokens.edge),
            child: Row(
              children: [
                // With a person chosen the chip takes the filter away (EXPERIENCE.md: "Ayse Kaya ×").
                list.person.isEmpty
                    ? FilterPill(
                        label: P.person,
                        leading: Icons.person_outline_rounded,
                        trailing: const Icon(Icons.expand_more_rounded, size: BpmTokens.lg, color: BpmTokens.textBody),
                        onTap: _switching ? null : () => unawaited(_pickPerson()),
                      )
                    : FilterPill(
                        label: list.person,
                        selected: true,
                        leading: Icons.person_outline_rounded,
                        trailing: const Icon(Icons.close_rounded, size: BpmTokens.lg, color: BpmTokens.link),
                        semanticsLabel: P.clearPerson(list.person),
                        onTap: _switching ? null : () => unawaited(_show(person: '')),
                      ),
                const Spacer(),
                Text(P.newestFirst, style: text.bodySmall),
              ],
            ),
          ),
          SizedBox(height: BpmTokens.xs, child: _switching ? const LinearProgressIndicator() : null),
          if (list.processes.isEmpty)
            EmptyState(filtered ? P.noneMatch : P.noneYet)
          else
            Padding(
              padding: const EdgeInsets.fromLTRB(BpmTokens.edge, BpmTokens.sm, BpmTokens.edge, 0),
              child: BpmGroup(children: [for (final process in list.processes) _row(process)]),
            ),
          if (list.processes.isNotEmpty && list.processes.length < list.total)
            Padding(
              padding: const EdgeInsets.fromLTRB(BpmTokens.xl, BpmTokens.lg, BpmTokens.xl, 0),
              child: Text(P.showing(list.processes.length, list.total), textAlign: TextAlign.center, style: text.bodySmall),
            ),
        ],
      ),
    );
  }

  static int _count(ProcessMonitorDto list, String view) => switch (view) {
    'Running' => list.runningCount,
    'Stuck' => list.stuckCount,
    'Completed' => list.completedCount,
    'Cancelled' => list.cancelledCount,
    _ => list.allCount,
  };

  // "No. 1042 · Ayse Kaya" / what it waits on and when it started (or how it ended), and why nobody can act.
  Widget _row(MonitoredProcessDto process) {
    final running = process.completedAt == null;
    return ProcessRow(
      icon: null,
      title: P.startedBy(process.requestNumber, process.startedBy),
      pill: StatusPill.status(process.isStuck ? 'Stuck' : process.status),
      meta: running
          ? [...process.waiting.map((w) => w.stepName), Format.day(process.startedAt)].join(' · ')
          : P.ended(S.status(process.status), Format.day(process.completedAt)),
      lines: [
        for (final step in process.waiting) ...[
          if (step.problem.isNotEmpty) InfoLine(step.problem, icon: Icons.error_outline_rounded, tone: Tone.danger),
          if (step.timerProblem.isNotEmpty) ?TimerView.line(action: step.timerAction, problem: step.timerProblem),
        ],
      ],
      onTap: () => services.navigation.openFlow(instanceId: process.instanceId),
    );
  }
}
