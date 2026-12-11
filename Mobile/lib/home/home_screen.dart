import 'dart:async';

import 'package:flutter/material.dart';
import 'package:flutter/rendering.dart';

import '../api/models.g.dart';
import '../app_services.dart';
import '../l10n/strings.dart';
import '../me/me_sheet.dart';
import '../processes/menu_items.dart';
import '../processes/process_widgets.dart';
import '../processes/processes_strings.dart';
import '../processes/search_screen.dart';
import '../tickets/ticket_parts.dart';
import '../ui/ui.dart';
import '../web/web_strings.dart';
import 'home_strings.dart';
import 'start_sheet.dart';
import 'task_card.dart';

/// Home (EXPERIENCE.md §5; GET api/Dashboard - the backend counts, resolves who acts and finds the timers): a greeting,
/// the three numbers, the delegations running now, then Waiting for me (a card opens the form), You can watch, My
/// tickets (the unfinished ones given to the person, the due soonest first; none, no section) and My processes (a row
/// opens the flow). Live with task news: a task someone else did fades out where it stood. Start new
/// process is the button bottom right.
class HomeScreen extends StatefulWidget {
  const HomeScreen({super.key});

  @override
  State<HomeScreen> createState() => _HomeScreenState();
}

class _HomeScreenState extends State<HomeScreen> with ScreenData<HomeScreen, DashboardDto> {
  final _waitingHeader = GlobalKey();
  final _mineHeader = GlobalKey();
  bool _wideButton = true;

  @override
  List<String> get news => const ['task.opened', 'task.closed'];

  @override
  Future<DashboardDto> fetch() async => DashboardDto.fromJson(await services.api.getObject('Dashboard'));

  @override
  Widget build(BuildContext context) {
    return Scaffold(
      appBar: RootBar(
        title: S.home,
        searchLabel: P.searchTitle,
        onSearch: () => Navigator.of(context).push(MaterialPageRoute<void>(builder: (_) => const SearchScreen())),
      ),
      body: loaded(_home),
      floatingActionButton: ListenableBuilder(
        listenable: services.me,
        builder: (context, _) {
          final me = services.me.me;
          final any = me != null && MenuSection.of(me, startable: true).isNotEmpty;
          return any
              ? BpmFab(icon: Icons.add_rounded, label: H.startNew, wide: _wideButton, onPressed: () => showStartSheet(context))
              : const SizedBox.shrink();
        },
      ),
    );
  }

  Widget _home(DashboardDto home) {
    final navigation = services.navigation;
    return NotificationListener<UserScrollNotification>(
      // The button shrinks to its icon while the list goes down and comes back when it goes up.
      onNotification: (scroll) {
        final wide = switch (scroll.direction) {
          ScrollDirection.reverse => false,
          ScrollDirection.forward => true,
          ScrollDirection.idle => _wideButton,
        };
        if (wide != _wideButton) setState(() => _wideButton = wide);
        return false;
      },
      child: RefreshIndicator(
        onRefresh: () => reload(loud: true),
        child: SingleChildScrollView(
          physics: const AlwaysScrollableScrollPhysics(),
          // Room for the button over the last row.
          padding: const EdgeInsets.only(bottom: BpmTokens.touch + BpmTokens.xxl + BpmTokens.lg),
          child: Column(
            crossAxisAlignment: CrossAxisAlignment.stretch,
            children: [
              const _Greeting(),
              _Numbers(home: home, onWaiting: () => _scrollTo(_waitingHeader), onMine: () => _scrollTo(_mineHeader)),
              for (final delegation in home.delegations) _DelegationNote(delegation: delegation),
              ListHeader(H.section(H.waitingForMe, home.pendingCount), key: _waitingHeader),
              Padding(
                padding: const EdgeInsets.symmetric(horizontal: BpmTokens.edge),
                child: FadingColumn(
                  gap: BpmTokens.md,
                  children: [
                    for (final task in home.pendingSteps)
                      TaskCard(
                        key: ValueKey(task.stepId),
                        task: task,
                        onTap: () => navigation.openTask(task.stepId),
                        onLongPress: () => _taskMenu(task),
                      ),
                  ],
                ),
              ),
              if (home.pendingSteps.isEmpty) const EmptyState(H.nothingWaiting),
              ListHeader(H.section(H.youCanWatch, home.watching.length)),
              if (home.watching.isEmpty)
                const EmptyState(H.nothingToWatch)
              else
                _Group(children: [for (final step in home.watching) _WatchRow(step: step)]),
              if (home.myTicketCount > 0) ...[
                ListHeader(H.section(H.myTickets, home.myTicketCount)),
                _Group(
                  children: [
                    for (final t in home.myTickets)
                      TicketRow(
                        ticketKey: t.key,
                        title: t.title,
                        status: t.status,
                        category: t.category,
                        meta: [
                          t.projectName,
                          if (t.priority.isNotEmpty) t.priority,
                          if (t.dueDate.isNotEmpty) Format.day(DateTime.tryParse(t.dueDate)),
                        ].join(' · '),
                        onTap: () async {
                          await navigation.openTicket(t.key);
                          reloadSoon();
                        },
                      ),
                  ],
                ),
              ],
              ListHeader(H.myProcesses, key: _mineHeader),
              if (home.myInstances.isEmpty)
                const EmptyState(H.noneStarted)
              else
                _Group(
                  children: [
                    for (final process in home.myInstances)
                      ProcessRow(
                        title: process.workflowName,
                        pill: StatusPill.status(process.status),
                        meta: [
                          S.processNo(process.requestNumber),
                          if (process.currentStepName.isNotEmpty) process.currentStepName,
                          Format.day(process.startedAt),
                        ].join(' · '),
                        onTap: () => navigation.openFlow(instanceId: process.instanceId),
                      ),
                  ],
                ),
            ],
          ),
        ),
      ),
    );
  }

  void _scrollTo(GlobalKey header) {
    final target = header.currentContext;
    if (target == null) return;
    unawaited(
      Scrollable.ensureVisible(
        target,
        duration: MediaQuery.disableAnimationsOf(context) ? Duration.zero : const Duration(milliseconds: 250),
        curve: Curves.easeOut,
      ),
    );
  }

  // Long press on a task: its flow, or its number.
  void _taskMenu(PendingStepDto task) {
    unawaited(
      showModalBottomSheet<void>(
        context: context,
        builder: (sheet) => SafeArea(
          child: Column(
            mainAxisSize: MainAxisSize.min,
            children: [
              ListTile(
                leading: const Icon(EntityIcons.process),
                title: const Text(W.viewFlow),
                onTap: () {
                  Navigator.of(sheet).pop();
                  services.navigation.openFlow(instanceId: task.instanceId);
                },
              ),
              ListTile(
                leading: const Icon(Icons.copy_rounded),
                title: const Text(P.copyNumber),
                onTap: () {
                  Navigator.of(sheet).pop();
                  unawaited(copyProcessNumber(context, task.requestNumber));
                },
              ),
            ],
          ),
        ),
      ),
    );
  }
}

/// "Good morning, Gul" and today's date; the name comes with the menu (GET api/Me).
class _Greeting extends StatelessWidget {
  const _Greeting();

  @override
  Widget build(BuildContext context) {
    final text = Theme.of(context).textTheme;
    final me = AppServices.of(context).me;
    final now = DateTime.now();
    return Padding(
      padding: const EdgeInsets.fromLTRB(BpmTokens.edge, BpmTokens.lg, BpmTokens.edge, BpmTokens.md),
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.start,
        children: [
          ListenableBuilder(
            listenable: me,
            builder: (context, _) {
              final first = (me.me?.name ?? '').trim().split(RegExp(r'\s+')).first;
              return Semantics(header: true, child: Text(H.greeting(now.hour, first), style: text.headlineMedium));
            },
          ),
          Text(Format.longDay(now), style: text.bodySmall),
        ],
      ),
    );
  }
}

/// The three numbers, the backend's: waiting for me, my running processes, completed this month; a tap goes to its
/// section.
class _Numbers extends StatelessWidget {
  const _Numbers({required this.home, required this.onWaiting, required this.onMine});
  final DashboardDto home;
  final VoidCallback onWaiting;
  final VoidCallback onMine;

  @override
  Widget build(BuildContext context) {
    return Padding(
      padding: const EdgeInsets.symmetric(horizontal: BpmTokens.edge),
      child: IntrinsicHeight(
        child: Row(
          crossAxisAlignment: CrossAxisAlignment.stretch,
          children: [
            Expanded(
              child: _Number(count: home.pendingCount, label: H.waitingForMe, dot: BpmTokens.attention, onTap: onWaiting),
            ),
            const SizedBox(width: BpmTokens.sm),
            Expanded(
              child: _Number(count: home.runningCount, label: H.running, dot: BpmTokens.tones[Tone.info]!.ink, onTap: onMine),
            ),
            const SizedBox(width: BpmTokens.sm),
            Expanded(
              child: _Number(
                count: home.completedThisMonthCount,
                label: H.completedThisMonth,
                dot: BpmTokens.tones[Tone.success]!.dot,
                onTap: onMine,
              ),
            ),
          ],
        ),
      ),
    );
  }
}

class _Number extends StatelessWidget {
  const _Number({required this.count, required this.label, required this.dot, required this.onTap});
  final int count;
  final String label;
  final Color dot;
  final VoidCallback onTap;

  static const _dot = 6.0; // the status pill's dot

  @override
  Widget build(BuildContext context) {
    final text = Theme.of(context).textTheme;
    return Semantics(
      button: true,
      label: H.stat(label, count),
      excludeSemantics: true,
      onTap: onTap,
      // The web's tile (Monday): a bar in the state's colour along the top, the number big and navy.
      child: BpmCard(
        onTap: onTap,
        padding: EdgeInsets.zero,
        child: ClipRRect(
          borderRadius: BorderRadius.circular(BpmTokens.radiusCard),
          child: Column(
            crossAxisAlignment: CrossAxisAlignment.stretch,
            children: [
              Container(height: BpmTokens.xs, color: dot),
              Padding(
                padding: const EdgeInsets.fromLTRB(BpmTokens.md, BpmTokens.md - BpmTokens.xs, BpmTokens.md, BpmTokens.md),
                child: Column(
                  crossAxisAlignment: CrossAxisAlignment.start,
                  children: [
                    Text('$count', softWrap: false, style: text.headlineLarge),
                    Text.rich(
                      TextSpan(
                        children: [
                          WidgetSpan(
                            alignment: PlaceholderAlignment.middle,
                            child: Container(
                              width: _dot,
                              height: _dot,
                              decoration: BoxDecoration(color: dot, shape: BoxShape.circle),
                            ),
                          ),
                          TextSpan(text: ' $label'),
                        ],
                      ),
                      style: text.labelMedium,
                    ),
                  ],
                ),
              ),
            ],
          ),
        ),
      ),
    );
  }
}

/// A delegation running now (DashboardDelegationDto): who does the person's tasks, or whose tasks they do, until when.
/// It opens Me, where the person's delegations are.
class _DelegationNote extends StatelessWidget {
  const _DelegationNote({required this.delegation});
  final DashboardDelegationDto delegation;

  @override
  Widget build(BuildContext context) {
    final radius = BorderRadius.circular(BpmTokens.radiusCard);
    // The end is exclusive: the last day it covers is the one before it.
    final day = Format.day(delegation.until.subtract(const Duration(milliseconds: 1)));
    return Padding(
      padding: const EdgeInsets.fromLTRB(BpmTokens.edge, BpmTokens.md, BpmTokens.edge, 0),
      child: Material(
        color: BpmTokens.linkTint6,
        shape: RoundedRectangleBorder(
          borderRadius: radius,
          side: const BorderSide(color: BpmTokens.linkSoft),
        ),
        child: InkWell(
          borderRadius: radius,
          onTap: () => showMe(context),
          child: ConstrainedBox(
            constraints: const BoxConstraints(minHeight: BpmTokens.touch),
            child: Padding(
              padding: const EdgeInsets.fromLTRB(BpmTokens.md, BpmTokens.sm, BpmTokens.sm, BpmTokens.sm),
              child: Row(
                children: [
                  const Icon(Icons.group_rounded, size: BpmTokens.lineIcon, color: BpmTokens.link),
                  const SizedBox(width: BpmTokens.md),
                  Expanded(
                    child: Text(
                      delegation.actsForMe ? H.coversYou(delegation.name, day) : H.youCover(delegation.name, day),
                      style: Theme.of(context).textTheme.bodySmall?.copyWith(color: BpmTokens.textBody),
                    ),
                  ),
                  const Icon(Icons.chevron_right_rounded, color: BpmTokens.textMuted),
                ],
              ),
            ),
          ),
        ),
      ),
    );
  }
}

class _Group extends StatelessWidget {
  const _Group({required this.children});
  final List<Widget> children;

  @override
  Widget build(BuildContext context) => Padding(
    padding: const EdgeInsets.symmetric(horizontal: BpmTokens.edge),
    child: BpmGroup(children: children),
  );
}

/// A step the person watches while it waits: who it waits for, or why nobody can act; its timer. It opens the flow -
/// a watcher follows, they do not act.
class _WatchRow extends StatelessWidget {
  const _WatchRow({required this.step});
  final WatchedStepDto step;

  @override
  Widget build(BuildContext context) {
    return ProcessRow(
      title: step.workflowName,
      pill: WaitingStep.pill(problem: step.problem, timerProblem: step.timerProblem),
      meta: [S.processNo(step.requestNumber), step.stepName, if (step.initiatorName.isNotEmpty) step.initiatorName].join(' · '),
      lines: [
        if (step.problem.isNotEmpty)
          InfoLine(step.problem, icon: Icons.error_outline_rounded, tone: Tone.danger)
        else if (step.waitingOn.isNotEmpty)
          InfoLine(P.waitingFor(step.waitingOn)),
        ?TimerView.line(at: step.timerAt, action: step.timerAction, problem: step.timerProblem),
      ],
      onTap: () => AppServices.of(context).navigation.openFlow(instanceId: step.instanceId),
    );
  }
}
