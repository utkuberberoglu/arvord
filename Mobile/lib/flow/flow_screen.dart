import 'dart:async';
import 'dart:io';

import 'package:flutter/material.dart';

import '../api/api_client.dart';
import '../api/models.g.dart';
import '../app_services.dart';
import '../l10n/strings.dart';
import '../processes/process_widgets.dart';
import '../processes/processes_strings.dart';
import '../ui/ui.dart';
import 'flow_section.dart';
import 'flow_strings.dart';

/// A process's flow (EXPERIENCE.md §7; GET api/WorkflowInstances/{id}/Flow, or api/Requests/{no} for a number): the
/// header, the drawn flow - the one picture of the process: its steps' dates, actions and who they wait for - and the
/// process family; the same order for a running, a completed and a cancelled process. Everything comes from
/// the one call (who waits, why nobody can act, timers, who may act now); live with task news, so a step someone else
/// did is drawn done.
class FlowScreen extends StatefulWidget {
  const FlowScreen({super.key, this.instanceId, this.number});
  final String? instanceId;
  final int? number;

  @override
  State<FlowScreen> createState() => _FlowScreenState();
}

class _FlowScreenState extends State<FlowScreen> with ScreenData<FlowScreen, InstanceFlowDto> {
  @override
  List<String> get news => const ['task.opened', 'task.closed'];

  @override
  Future<InstanceFlowDto> fetch() async {
    final path = widget.instanceId != null
        ? 'WorkflowInstances/${widget.instanceId}/Flow'
        : widget.number != null
        ? 'Requests/${widget.number}'
        : null;
    if (path == null) throw ApiException(HttpStatus.notFound, const [F.notFound]);
    return InstanceFlowDto.fromJson(await services.api.getObject(path));
  }

  // 403 and 404 in the flow's own words, with nothing to try again (the bar goes back).
  @override
  Widget failed(ApiException error) => switch (error.status) {
    HttpStatus.forbidden => const ErrorState(F.forbidden),
    HttpStatus.notFound => const ErrorState(F.notFound),
    _ => super.failed(error),
  };

  @override
  Widget build(BuildContext context) {
    final flow = data;
    final number = flow?.requestNumber ?? widget.number;
    return Scaffold(
      appBar: PushedBar(
        title: flow?.workflowName ?? '',
        subtitle: number == null ? null : S.processNo(number),
        actions: [
          if (number != null)
            PopupMenuButton<void>(
              tooltip: F.more,
              icon: const Icon(Icons.more_vert_rounded),
              itemBuilder: (_) => [
                PopupMenuItem<void>(onTap: () => unawaited(copyProcessNumber(context, number)), child: const Text(P.copyNumber)),
              ],
            ),
        ],
      ),
      body: loaded(_flow, cards: 5),
    );
  }

  Widget _flow(InstanceFlowDto flow) {
    return RefreshIndicator(
      onRefresh: () => reload(loud: true),
      child: Center(
        child: ConstrainedBox(
          constraints: const BoxConstraints(maxWidth: BpmTokens.maxContentWidth),
          child: ListView(
            physics: const AlwaysScrollableScrollPhysics(),
            padding: const EdgeInsets.only(bottom: BpmTokens.xl),
            children: [
              _Header(flow: flow),
              // The drawing right under the header for every process, above the family only some have: it never moves.
              if (flow.nodes.isNotEmpty) FlowSection(flow: flow, onChanged: reloadSoon),
              if (_hasFamily(flow.family)) _Family(flow: flow),
            ],
          ),
        ),
      ),
    );
  }

  static bool _hasFamily(ProcessFamilyDto? family) => family != null && (family.parents.isNotEmpty || family.subProcesses.isNotEmpty);
}

/// The process (DESIGN.md "Header card"): its name, status, number and version; who started it and when; when it
/// ended; the ticket it was started from, which a tap opens (shown only to someone who can see its project).
class _Header extends StatelessWidget {
  const _Header({required this.flow});
  final InstanceFlowDto flow;

  @override
  Widget build(BuildContext context) {
    final text = Theme.of(context).textTheme;
    final facts = <(String, Widget)>[
      (
        F.startedBy,
        Row(
          children: [
            PersonAvatar(name: flow.initiatorName, userId: flow.initiatorId, size: BpmTokens.lineAvatar),
            const SizedBox(width: BpmTokens.sm),
            Flexible(child: Text(flow.initiatorName, style: text.bodyMedium)),
          ],
        ),
      ),
      (F.startedAt, Text(Format.dateTime(flow.startedAt), softWrap: false, style: text.bodyMedium)),
      if (flow.completedAt != null)
        (S.status(flow.status), Text(Format.dateTime(flow.completedAt), softWrap: false, style: text.bodyMedium)),
    ];
    return Padding(
      padding: const EdgeInsets.fromLTRB(BpmTokens.edge, BpmTokens.md, BpmTokens.edge, 0),
      child: BpmCard(
        padding: const EdgeInsets.all(BpmTokens.lg),
        child: Column(
          crossAxisAlignment: CrossAxisAlignment.stretch,
          children: [
            Semantics(header: true, child: Text(flow.workflowName, style: text.headlineMedium)),
            const SizedBox(height: BpmTokens.sm),
            Wrap(
              spacing: BpmTokens.sm,
              runSpacing: BpmTokens.xs,
              crossAxisAlignment: WrapCrossAlignment.center,
              children: [
                StatusPill.status(flow.status),
                Text(S.processNo(flow.requestNumber), style: text.labelMedium),
                if (flow.version.isNotEmpty) Text('${F.version} ${flow.version}', style: text.labelMedium),
              ],
            ),
            const SizedBox(height: BpmTokens.md),
            const Divider(),
            const SizedBox(height: BpmTokens.md),
            // Two columns of label and value.
            for (var i = 0; i < facts.length; i += 2)
              Padding(
                padding: EdgeInsets.only(top: i == 0 ? 0 : BpmTokens.md),
                child: Row(
                  crossAxisAlignment: CrossAxisAlignment.start,
                  children: [
                    Expanded(
                      child: _Fact(label: facts[i].$1, value: facts[i].$2),
                    ),
                    const SizedBox(width: BpmTokens.md),
                    Expanded(
                      child: i + 1 < facts.length ? _Fact(label: facts[i + 1].$1, value: facts[i + 1].$2) : const SizedBox(),
                    ),
                  ],
                ),
              ),
            if (flow.ticket case final ticket?) ...[
              const SizedBox(height: BpmTokens.md),
              Semantics(
                button: true,
                child: InkWell(
                  onTap: () => AppServices.of(context).navigation.openTicket(ticket.key),
                  borderRadius: BorderRadius.circular(BpmTokens.radiusControl),
                  child: ConstrainedBox(
                    constraints: const BoxConstraints(minHeight: BpmTokens.touch),
                    child: Row(
                      children: [
                        const Icon(EntityIcons.ticket, size: BpmTokens.lg, color: BpmTokens.link),
                        const SizedBox(width: BpmTokens.sm),
                        Expanded(
                          child: Text(F.fromTicket(ticket.key, ticket.title), style: text.bodyMedium?.copyWith(color: BpmTokens.link)),
                        ),
                      ],
                    ),
                  ),
                ),
              ),
            ],
          ],
        ),
      ),
    );
  }
}

class _Fact extends StatelessWidget {
  const _Fact({required this.label, required this.value});
  final String label;
  final Widget value;

  @override
  Widget build(BuildContext context) => MergeSemantics(
    child: Column(
      crossAxisAlignment: CrossAxisAlignment.start,
      children: [
        Text(label, style: Theme.of(context).textTheme.labelMedium),
        const SizedBox(height: BpmTokens.xs),
        value,
      ],
    ),
  );
}

/// Process family (the web's process-family.ts): read top to bottom, the processes above it (each started the one
/// under it), this process, and the sub-processes its steps started. A row's place and its first word say what it is;
/// it opens when the person may see that process (the backend's CanOpen).
class _Family extends StatelessWidget {
  const _Family({required this.flow});
  final InstanceFlowDto flow;

  @override
  Widget build(BuildContext context) {
    final family = flow.family!;
    final parents = family.parents;
    final current = FamilyMemberDto(requestNumber: flow.requestNumber, processName: flow.workflowName, status: flow.status);
    return Padding(
      padding: const EdgeInsets.fromLTRB(BpmTokens.edge, BpmTokens.sm, BpmTokens.edge, 0),
      child: BpmCard(
        padding: const EdgeInsets.symmetric(vertical: BpmTokens.xs),
        child: Column(
          crossAxisAlignment: CrossAxisAlignment.stretch,
          children: [
            Padding(
              padding: const EdgeInsets.fromLTRB(BpmTokens.md, BpmTokens.sm, BpmTokens.md, BpmTokens.xs),
              child: Semantics(header: true, child: Text(F.family.toUpperCase(), style: BpmTokens.of(context).section)),
            ),
            for (final (i, parent) in parents.indexed)
              _FamilyRow(
                depth: i,
                role: F.parent,
                member: parent,
                // What it started is the row right under it: the next parent, or this process.
                note: F.startedBelow(parent.stepName, i + 1 < parents.length ? parents[i + 1].requestNumber : flow.requestNumber),
              ),
            _FamilyRow(depth: parents.length, role: F.thisProcess, member: current, current: true),
            for (final sub in family.subProcesses)
              _FamilyRow(depth: parents.length + 1, role: F.subProcess, member: sub, note: F.fromStep(sub.stepName)),
          ],
        ),
      ),
    );
  }
}

class _FamilyRow extends StatelessWidget {
  const _FamilyRow({required this.depth, required this.role, required this.member, this.note = '', this.current = false});

  final int depth;
  final String role;
  final FamilyMemberDto member;
  final String note;
  final bool current;

  static const _edge = 3.0; // DESIGN.md: the toned row's brand edge

  @override
  Widget build(BuildContext context) {
    final text = Theme.of(context).textTheme;
    final opens = member.canOpen && !current;
    return MergeSemantics(
      child: Material(
        color: current ? BpmTokens.linkTint6 : Colors.transparent,
        child: InkWell(
          onTap: opens ? () => AppServices.of(context).navigation.openFlow(instanceId: member.instanceId) : null,
          child: Container(
            constraints: const BoxConstraints(minHeight: BpmTokens.touch),
            decoration: current
                ? BoxDecoration(
                    border: Border(
                      left: BorderSide(color: BpmTokens.link, width: _edge),
                    ),
                  )
                : null,
            padding: EdgeInsets.fromLTRB(BpmTokens.md + depth * BpmTokens.md, BpmTokens.sm, BpmTokens.md, BpmTokens.sm),
            child: Row(
              crossAxisAlignment: CrossAxisAlignment.start,
              children: [
                Expanded(
                  child: Column(
                    crossAxisAlignment: CrossAxisAlignment.start,
                    children: [
                      Text(role, style: text.labelSmall?.copyWith(color: BpmTokens.textMuted)),
                      Text(
                        F.member(member.processName, member.requestNumber),
                        style: text.titleSmall?.copyWith(color: opens ? BpmTokens.link : BpmTokens.textStrong),
                      ),
                      if (note.isNotEmpty && member.stepName.isNotEmpty) Text(note, style: text.bodySmall),
                    ],
                  ),
                ),
                const SizedBox(width: BpmTokens.sm),
                StatusPill.status(member.status),
              ],
            ),
          ),
        ),
      ),
    );
  }
}
