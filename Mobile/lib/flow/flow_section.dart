import 'dart:async';
import 'dart:math' as math;

import 'package:flutter/material.dart';

import '../api/models.g.dart';
import '../app_services.dart';
import '../l10n/strings.dart';
import '../processes/process_widgets.dart';
import '../ui/ui.dart';
import 'flow_map.dart';
import 'flow_strings.dart';
import 'step_look.dart';
import 'who_can_act_sheet.dart';

/// The drawn flow on the flow screen, right under the header for every process (EXPERIENCE.md §7): the one picture of
/// the process - where it is, when each step was done and by whom, who it waits for, every action with the taken one
/// apart. At its natural size; a flow wider than the screen scrolls sideways, opened on the waiting step. A step opens
/// its sheet, Open task its page; the full screen zooms.
class FlowSection extends StatefulWidget {
  const FlowSection({super.key, required this.flow, required this.onChanged});

  final InstanceFlowDto flow;

  /// Someone was added to or taken off a step (Who can act): the screen fetches the flow again.
  final VoidCallback onChanged;

  @override
  State<FlowSection> createState() => _FlowSectionState();
}

class _FlowSectionState extends State<FlowSection> {
  ScrollController? _sideways;

  @override
  void dispose() {
    _sideways?.dispose();
    super.dispose();
  }

  @override
  Widget build(BuildContext context) {
    final navigation = AppServices.of(context).navigation;
    return Padding(
      padding: const EdgeInsets.fromLTRB(BpmTokens.edge, BpmTokens.md, BpmTokens.edge, 0),
      child: BpmCard(
        padding: EdgeInsets.zero,
        child: Column(
          crossAxisAlignment: CrossAxisAlignment.stretch,
          children: [
            _Head(onFullScreen: () => unawaited(navigation.push<void>(FlowMapScreen(flow: widget.flow, onChanged: widget.onChanged)))),
            LayoutBuilder(
              builder: (context, space) {
                final width = space.maxWidth;
                final map = FlowMap.of(widget.flow, text: Theme.of(context).textTheme, scaler: MediaQuery.textScalerOf(context), width: width);
                final view = _drawing(context, map, widget.flow, widget.onChanged);
                if (map.size.width <= width) return Center(child: view);
                final focus = map.focus;
                final sideways = _sideways ??= ScrollController(
                  initialScrollOffset: focus == null ? 0 : (focus.rect.center.dx - width / 2).clamp(0.0, map.size.width - width),
                );
                return SingleChildScrollView(controller: sideways, scrollDirection: Axis.horizontal, child: view);
              },
            ),
          ],
        ),
      ),
    );
  }
}

FlowMapView _drawing(BuildContext context, FlowMap map, InstanceFlowDto flow, VoidCallback onChanged) => FlowMapView(
  map: map,
  onStep: (box) => unawaited(showFlowStep(context, box, onChanged: onChanged)),
  onOpenTask: (box) => AppServices.of(context).navigation.openTask(box.node.stepId!),
);

/// The section's head: "Flow", the legend (a mark and a word each), the full-screen button.
class _Head extends StatelessWidget {
  const _Head({required this.onFullScreen});
  final VoidCallback onFullScreen;

  @override
  Widget build(BuildContext context) {
    return Row(
      children: [
        const SizedBox(width: BpmTokens.lg),
        Semantics(header: true, child: Text(F.flow, style: Theme.of(context).textTheme.titleMedium)),
        const SizedBox(width: BpmTokens.md),
        const Expanded(
          child: Wrap(
            spacing: BpmTokens.md,
            runSpacing: BpmTokens.xs,
            children: [_Legend(StepLook.done), _Legend(StepLook.waiting), _Legend(StepLook.notReached)],
          ),
        ),
        IconButton(tooltip: F.fullScreen, icon: const Icon(Icons.open_in_full_rounded), onPressed: onFullScreen),
      ],
    );
  }
}

class _Legend extends StatelessWidget {
  const _Legend(this.look);
  final StepLook look;

  static const _mark = BpmTokens.sm;

  @override
  Widget build(BuildContext context) {
    final decoration = switch (look) {
      StepLook.waiting => BoxDecoration(shape: BoxShape.circle, border: Border.all(color: BpmTokens.attention, width: 2)),
      StepLook.notReached => BoxDecoration(shape: BoxShape.circle, border: Border.all(color: BpmTokens.contour, width: 1.5)),
      _ => const BoxDecoration(shape: BoxShape.circle, color: BpmTokens.done),
    };
    return Row(
      mainAxisSize: MainAxisSize.min,
      children: [
        Container(width: _mark, height: _mark, decoration: decoration),
        const SizedBox(width: BpmTokens.xs),
        Text(look.word, style: Theme.of(context).textTheme.labelSmall),
      ],
    );
  }
}

/// The drawn flow full screen (EXPERIENCE.md §7): pinch to zoom, drag to move; it opens fitted to the width, moved so the
/// waiting step - or the last one done - is in view; Fit shows all of it.
class FlowMapScreen extends StatefulWidget {
  const FlowMapScreen({super.key, required this.flow, required this.onChanged});

  final InstanceFlowDto flow;
  final VoidCallback onChanged;

  @override
  State<FlowMapScreen> createState() => _FlowMapScreenState();
}

class _FlowMapScreenState extends State<FlowMapScreen> {
  TransformationController? _view;

  static const _pad = BpmTokens.xl;
  static const _minScale = 0.4;
  static const _maxScale = 2.5;

  @override
  void dispose() {
    _view?.dispose();
    super.dispose();
  }

  @override
  Widget build(BuildContext context) {
    final flow = widget.flow;
    return Scaffold(
      backgroundColor: BpmTokens.canvas,
      appBar: PushedBar(title: flow.workflowName, subtitle: S.processNo(flow.requestNumber)),
      body: LayoutBuilder(
        builder: (context, space) {
          final viewport = space.biggest;
          final map = FlowMap.of(flow, text: Theme.of(context).textTheme, scaler: MediaQuery.textScalerOf(context), width: viewport.width);
          final content = map.size + const Offset(2 * _pad, 2 * _pad);
          final focus = map.focus;
          final view = _view ??= TransformationController(
            _at(
              (viewport.width / content.width).clamp(_minScale, 1.0),
              focus == null ? content.center(Offset.zero) : focus.rect.center + const Offset(_pad, _pad),
              content,
              viewport,
            ),
          );
          return Stack(
            children: [
              Positioned.fill(
                child: InteractiveViewer(
                  transformationController: view,
                  constrained: false,
                  minScale: _minScale,
                  maxScale: _maxScale,
                  boundaryMargin: const EdgeInsets.all(BpmTokens.xxl * 4),
                  child: Padding(padding: const EdgeInsets.all(_pad), child: _drawing(context, map, flow, widget.onChanged)),
                ),
              ),
              Positioned(
                right: BpmTokens.edge,
                bottom: BpmTokens.edge + MediaQuery.paddingOf(context).bottom,
                child: CompactButton(
                  label: F.fit,
                  icon: Icons.fit_screen_rounded,
                  onPressed: () => view.value = _at(
                    math.min(viewport.width / content.width, viewport.height / content.height).clamp(_minScale, 1.0),
                    content.center(Offset.zero),
                    content,
                    viewport,
                  ),
                ),
              ),
            ],
          );
        },
      ),
    );
  }

  // The content's point `at` in the middle of the screen at `scale` - but where the drawing is larger than the screen,
  // never past its edges; where it is smaller, centred.
  static Matrix4 _at(double scale, Offset at, Size content, Size viewport) {
    double axis(double view, double size, double point) {
      final drawn = size * scale;
      if (drawn <= view) return (view - drawn) / 2;
      return (view / 2 - point * scale).clamp(view - drawn, 0.0);
    }

    return Matrix4.diagonal3Values(scale, scale, 1)
      ..setTranslationRaw(axis(viewport.width, content.width, at.dx), axis(viewport.height, content.height, at.dy), 0);
  }
}

/// A step's sheet (EXPERIENCE.md §7 "Step sheet"): its name and pill, then every time the process was there, the latest
/// first - who took which action and when (it opens that step's page), who it waits for now and since when, its timer,
/// what it waits for; or, not reached yet, who it is assigned to. Open task / Who can act on a waiting step.
Future<void> showFlowStep(BuildContext context, MapBox box, {required VoidCallback onChanged}) => showModalBottomSheet<void>(
  context: context,
  useSafeArea: true,
  isScrollControlled: true,
  builder: (sheet) => _StepSheet(box: box, screen: context, onChanged: onChanged),
);

class _StepSheet extends StatelessWidget {
  const _StepSheet({required this.box, required this.screen, required this.onChanged});

  final MapBox box;

  /// The screen under the sheet: what the buttons open is opened from there, once the sheet has closed.
  final BuildContext screen;
  final VoidCallback onChanged;

  @override
  Widget build(BuildContext context) {
    final text = Theme.of(context).textTheme;
    final node = box.node;
    final stepId = node.stepId;
    final navigation = AppServices.of(context).navigation;
    void close(void Function() open) {
      Navigator.of(context).pop();
      open();
    }

    return SingleChildScrollView(
      padding: const EdgeInsets.fromLTRB(BpmTokens.edge, BpmTokens.lg, BpmTokens.edge, BpmTokens.xl),
      child: Column(
        mainAxisSize: MainAxisSize.min,
        crossAxisAlignment: CrossAxisAlignment.stretch,
        children: [
          Row(
            crossAxisAlignment: CrossAxisAlignment.start,
            children: [
              Expanded(child: Text(node.name, style: text.titleLarge)),
              const SizedBox(width: BpmTokens.sm),
              Padding(padding: const EdgeInsets.only(top: BpmTokens.xs), child: box.look.pill),
            ],
          ),
          const SizedBox(height: BpmTokens.sm),
          if (box.visits.isEmpty) ...[
            InfoLine(box.look == StepLook.notReached ? F.notReachedYet : F.passed),
            if (node.assignees.isNotEmpty)
              _Spaced(InfoLine(F.assignedTo(node.assignees.map((a) => a.label).join(', ')), icon: Icons.group_rounded)),
            if (node.watchers.isNotEmpty)
              _Spaced(InfoLine(F.watchedBy(node.watchers.map((a) => a.label).join(', ')), icon: Icons.visibility_outlined)),
          ],
          for (final (i, visit) in box.visits.reversed.indexed) ...[
            if (i > 0) const Divider(),
            _Visit(
              box: box,
              visit: visit,
              again: visit != box.visits.first,
              onView: visit.state == 'Completed' ? () => close(() => navigation.openTask(visit.stepId)) : null,
            ),
          ],
          if (box.open && stepId != null) ...[
            const SizedBox(height: BpmTokens.lg),
            Wrap(
              spacing: BpmTokens.sm,
              runSpacing: BpmTokens.sm,
              children: [
                if (box.canAct)
                  CompactButton(
                    label: F.openTask,
                    primary: true,
                    icon: Icons.edit_note_rounded,
                    onPressed: () => close(() => navigation.openTask(stepId)),
                  ),
                CompactButton(
                  label: F.whoCanAct,
                  icon: Icons.group_rounded,
                  onPressed: () => close(() => unawaited(showWhoCanAct(screen, stepId: stepId, onChanged: onChanged))),
                ),
              ],
            ),
          ],
        ],
      ),
    );
  }
}

class _Spaced extends StatelessWidget {
  const _Spaced(this.child);
  final Widget child;

  @override
  Widget build(BuildContext context) => Padding(padding: const EdgeInsets.only(top: BpmTokens.xs), child: child);
}

/// One time the process was at the step: its mark; who took which action and when (a tap opens that step's page), or
/// who it waits for now, since when, its timer and what it waits for, or that the process ended first; the path that
/// brought it back.
class _Visit extends StatelessWidget {
  const _Visit({required this.box, required this.visit, required this.again, required this.onView});

  final MapBox box;
  final FlowHistoryDto visit;
  final bool again;
  final VoidCallback? onView;

  @override
  Widget build(BuildContext context) {
    final text = Theme.of(context).textTheme;
    final node = box.node;
    final machine = StepLook.byMachine(visit.actorType);
    final look = switch (visit.state) {
      'Completed' => machine ? StepLook.timer : StepLook.done,
      'Pending' => box.look,
      _ => StepLook.closed,
    };
    final pending = visit.state == 'Pending';
    final lines = <Widget>[
      if (visit.state == 'Completed' && visit.actedByName.isNotEmpty) StepActor(name: visit.actedByName, userId: visit.actedById, action: visit.actionName, machine: machine),
      if (look == StepLook.closed) const InfoLine(F.closed),
      if (pending) ...[
        if (node.approvers.isNotEmpty) StepWaitingFor(approvers: node.approvers),
        if (node.approverProblem.isNotEmpty) InfoLine(node.approverProblem, icon: Icons.error_outline_rounded, tone: Tone.danger),
        ?TimerView.line(at: node.timerAt, action: node.timerAction, problem: node.timerProblem),
        if (visit.waitsFor.isNotEmpty) InfoLine(visit.waitsFor, icon: Icons.hourglass_top_rounded, tone: Tone.attention),
        InfoLine(F.opened(Format.dateTime(visit.openedAt), Format.waited(visit.openedAt))),
      ],
      if (again && visit.cameFromStep.isNotEmpty) InfoLine(F.via(visit.cameFromAction, visit.cameFromStep), icon: Icons.reply_rounded),
    ];
    final row = Padding(
      padding: const EdgeInsets.symmetric(vertical: BpmTokens.sm),
      child: Row(
        crossAxisAlignment: CrossAxisAlignment.start,
        children: [
          StepMark(look: look),
          const SizedBox(width: BpmTokens.sm),
          Expanded(
            child: Column(
              crossAxisAlignment: CrossAxisAlignment.stretch,
              children: [
                for (final (i, line) in lines.indexed)
                  Padding(
                    padding: EdgeInsets.only(top: i == 0 ? 2 : BpmTokens.xs),
                    child: line,
                  ),
              ],
            ),
          ),
          if (!pending) ...[
            const SizedBox(width: BpmTokens.sm),
            Padding(
              padding: const EdgeInsets.only(top: 2),
              child: Text(Format.dateTime(visit.actedAt ?? visit.openedAt), softWrap: false, style: text.labelMedium),
            ),
          ],
          if (onView != null) const Icon(Icons.chevron_right_rounded, color: BpmTokens.textMuted),
        ],
      ),
    );
    if (onView == null) return row;
    return Semantics(
      button: true,
      hint: F.viewStep,
      child: InkWell(onTap: onView, child: row),
    );
  }
}
