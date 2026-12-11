import 'dart:math' as math;

import 'package:flutter/material.dart';

import '../api/models.g.dart';
import '../processes/processes_strings.dart';
import '../ui/ui.dart';
import 'flow_strings.dart';
import 'step_look.dart';

// ---- Where things sit -------------------------------------------------------------------------------------------

/// One action of a step, on the step's box: its name, whether it is the one taken, and where it sits - its paths leave
/// from its bottom.
class MapAction {
  MapAction._(this.name, {required this.taken});

  final String name;
  final bool taken;
  Rect rect = Rect.zero;
}

/// One step of the drawn flow: the backend's node, every time the process was at it (the history's rows, in order), how
/// it looks, the lines under its name, its actions, and where it all sits.
class MapBox {
  MapBox._(this.node, this.visits, this.look, this.lines, this.actions);

  final FlowNodeDto node;
  final List<FlowHistoryDto> visits;
  final StepLook look;
  final List<String> lines;
  final List<MapAction> actions;
  double left = 0;
  double top = 0;
  double width = 0;
  double height = 0;

  /// The Open task button's place: only on a step the viewer can act on now.
  Rect? openTask;

  Rect get rect => Rect.fromLTWH(left, top, width, height);
  bool get open => look == StepLook.waiting || look == StepLook.stuck;
  bool get canAct => open && node.canAct && node.stepId != null;

  /// The visit the step's state is about (the open one, otherwise the latest).
  FlowHistoryDto? get row => visits.where((v) => v.stepId == node.stepId).firstOrNull;
}

/// One path of the drawn flow: from a step's action (none: an automatic path) to the next step - or back to the same
/// step (2026-12-01: taking the action opens it again).
class MapPath {
  MapPath._(this.from, this.action, this.to);

  final MapBox from;
  final MapAction? action;
  final MapBox to;
  bool taken = false;
  List<Offset> points = const [];
}

/// The process drawn top to bottom - the one picture of a process (EXPERIENCE.md §7, DESIGN.md "Flow map"): the web's
/// layering (`flow-diagram.ts`) turned for a tall screen. Start on top, every step one row below the farthest step
/// leading to it; a step's box carries its dates and all its actions, the taken one apart, and the paths leave from the
/// actions (the web's "labelled handle"); a path going back runs up a lane on the right, one skipping rows down a lane
/// on the left, and one back to its own step loops round the box's right side, close to it. Only where things sit is
/// decided here; what a step is and which paths were taken are the backend's.
class FlowMap {
  FlowMap._(this.boxes, this.paths, this.size);

  final List<MapBox> boxes;
  final List<MapPath> paths;
  final Size size;

  static const margin = BpmTokens.lg;
  static const minBoxWidth = 168.0;
  static const maxBoxWidth = 300.0;
  static const padH = 10.0;
  static const padV = BpmTokens.sm;
  static const lineGap = 2.0;
  static const minBoxHeight = BpmTokens.touch;
  static const gapX = BpmTokens.lg;
  static const lane = BpmTokens.lg;
  static const chipHeight = BpmTokens.xl;
  static const chipPad = BpmTokens.sm;
  static const chipGap = 6.0;
  static const minChip = 40.0;
  static const check = 10.0;
  static const level = BpmTokens.sm;
  static const arrow = BpmTokens.sm;
  static const minGap = 40.0;

  /// width: the room the drawing has (the screen's); a step's box is as wide as the widest row lets it be.
  factory FlowMap.of(InstanceFlowDto flow, {required TextTheme text, required TextScaler scaler, required double width}) {
    final visits = <String, List<FlowHistoryDto>>{};
    for (final row in flow.history) {
      visits.putIfAbsent(row.templateStepId, () => []).add(row);
    }
    final edgesFrom = <String, List<FlowEdgeDto>>{};
    for (final edge in flow.edges) {
      edgesFrom.putIfAbsent(edge.fromStepId, () => []).add(edge);
    }
    final boxes = [for (final node in flow.nodes) _boxOf(node, visits[node.templateStepId] ?? const [], edgesFrom[node.templateStepId] ?? const [])];
    if (boxes.isEmpty) return FlowMap._(const [], const [], Size.zero);

    // A path per action and next step (an action may open several steps); a path with no action leaves from the box.
    final byId = {for (final box in boxes) box.node.templateStepId: box};
    final joined = <String, MapPath>{};
    for (final edge in flow.edges) {
      final from = byId[edge.fromStepId];
      final to = byId[edge.toStepId];
      if (from == null || to == null) continue;
      final action = from.actions.where((a) => a.name == edge.actionName && edge.actionName.isNotEmpty).firstOrNull;
      final path = joined.putIfAbsent('${edge.fromStepId}|${action?.name}|${edge.toStepId}', () => MapPath._(from, action, to));
      path.taken |= edge.traversed;
    }
    final paths = joined.values.toList();

    // 1. Paths that go back (found walking from the start): left out of the rows, so a loop never pushes a step down.
    final order = [...boxes]
      ..sort((a, b) {
        final start = (b.node.stepType == 'Start' ? 1 : 0) - (a.node.stepType == 'Start' ? 1 : 0);
        return start != 0 ? start : a.node.sortOrder.compareTo(b.node.sortOrder);
      });
    // A box's paths in the order of the actions they leave from (the automatic ones after).
    int portOf(MapPath path) => path.action == null ? path.from.actions.length : path.from.actions.indexOf(path.action!);
    final out = {for (final box in boxes) box: <MapPath>[]};
    for (final path in paths) {
      out[path.from]!.add(path);
    }
    for (final list in out.values) {
      list.sort((p, q) => portOf(p).compareTo(portOf(q)));
    }
    final back = <MapPath>{};
    final walking = <MapBox, bool>{};
    void walk(MapBox box) {
      walking[box] = true;
      for (final path in out[box]!) {
        final seen = walking[path.to];
        if (seen == true) {
          back.add(path);
        } else if (seen == null) {
          walk(path.to);
        }
      }
      walking[box] = false;
    }

    for (final box in order) {
      if (!walking.containsKey(box)) walk(box);
    }
    // A path back to its own step is no lane's: it loops round its box's right side (step 6).
    final loops = back.where((p) => p.from == p.to).toList();
    back.removeAll(loops);
    final forward = paths.where((p) => !back.contains(p) && p.from != p.to).toList();

    // 2. Rows: one below the farthest step leading to it (longest path), the start alone on top.
    final incoming = {for (final box in boxes) box: 0};
    for (final path in forward) {
      incoming[path.to] = incoming[path.to]! + 1;
    }
    final layer = <MapBox, int>{};
    final queue = [for (final box in order) if (incoming[box] == 0) box];
    for (final box in queue) {
      layer[box] = box.node.stepType == 'Start' ? 0 : 1;
    }
    for (var i = 0; i < queue.length; i++) {
      final box = queue[i];
      for (final path in out[box]!.where(forward.contains)) {
        layer[path.to] = math.max(layer[path.to] ?? 0, layer[box]! + 1);
        incoming[path.to] = incoming[path.to]! - 1;
        if (incoming[path.to] == 0) queue.add(path.to);
      }
    }
    final rowCount = layer.values.fold(0, math.max) + 1;
    final rowsOf = List.generate(rowCount, (_) => <MapBox>[]);
    for (final box in boxes) {
      rowsOf[layer[box] ?? 0].add(box);
    }
    final adjacent = forward.where((p) => layer[p.to] == layer[p.from]! + 1).toList();
    final skips = forward.where((p) => layer[p.to]! > layer[p.from]! + 1).toList();

    // 3. Sizes: the boxes as wide as the widest row and the lanes let them be, within limits; their height holds the
    // name, the lines, the Open task button and the actions.
    final widestRow = rowsOf.map((row) => row.length).fold(1, math.max);
    final lanes = (back.isEmpty && loops.isEmpty ? 0 : lane * (back.length + 1)) + (skips.isEmpty ? 0 : lane * (skips.length + 1));
    final boxWidth = ((width - 2 * margin - lanes - gapX * (widestRow - 1)) / widestRow).clamp(minBoxWidth, maxBoxWidth);
    for (final box in boxes) {
      box.width = boxWidth;
      box.height = _heightOf(box, text, scaler);
    }

    // 4. Inside a row, the boxes sit in the order their paths leave the row above (as on the web), so paths do not
    // cross; a step nothing leads to keeps its design order, after the others. Every row is centred.
    final down = {for (final box in boxes) box: out[box]!.where(forward.contains).toList()};
    final rank = <MapBox, double>{};
    for (final row in rowsOf) {
      double keyOf(MapBox box) {
        final keys = [
          for (final path in forward)
            if (path.to == box && rank.containsKey(path.from))
              rank[path.from]! + (down[path.from]!.indexOf(path) + 1) / (down[path.from]!.length + 1),
        ];
        return keys.isEmpty ? double.maxFinite : keys.reduce((a, b) => a + b) / keys.length;
      }

      final keys = {for (final box in row) box: keyOf(box)};
      row.sort((a, b) {
        final byKey = keys[a]!.compareTo(keys[b]!);
        return byKey != 0 ? byKey : a.node.sortOrder.compareTo(b.node.sortOrder);
      });
      for (final (i, box) in row.indexed) {
        rank[box] = i.toDouble();
      }
    }
    double widthOf(List<MapBox> row) => row.fold(0.0, (sum, box) => sum + box.width) + gapX * (row.length - 1);
    final widest = rowsOf.map(widthOf).fold(0.0, math.max);
    for (final row in rowsOf) {
      var x = (widest - widthOf(row)) / 2;
      for (final box in row) {
        box.left = x;
        x += box.width + gapX;
      }
    }

    // 5. Rows from the top; under a row one level per path leaving it, so no two paths run on top of each other.
    final levelOf = <MapPath, double>{};
    var y = margin;
    for (var r = 0; r < rowCount; r++) {
      final row = rowsOf[r];
      for (final box in row) {
        box.top = y;
        _placeInside(box, text, scaler);
      }
      final bottom = y + row.fold(0.0, (most, box) => math.max(most, box.height));
      final leaving = paths.where((p) => layer[p.from] == r).toList()
        ..sort((p, q) => _startX(p, out).compareTo(_startX(q, out)));
      for (final (i, path) in leaving.indexed) {
        levelOf[path] = bottom + BpmTokens.md + i * level;
      }
      y = math.max(bottom + minGap, bottom + BpmTokens.md + leaving.length * level + arrow + BpmTokens.md);
    }

    // 6. Paths to the next row arrive spread along the next box's top; the others run in the lanes - the nearer the
    // two steps, the nearer the lane - and arrive spread down the step's side.
    final endX = <MapPath, double>{};
    for (final box in boxes) {
      final arriving = adjacent.where((p) => p.to == box).toList()..sort((p, q) => _startX(p, out).compareTo(_startX(q, out)));
      for (final (i, path) in arriving.indexed) {
        endX[path] = box.left + box.width * (i + 1) / (arriving.length + 1);
      }
      // A lone path comes straight down when it leaves from above the box.
      if (arriving.length == 1) {
        final sx = _startX(arriving.single, out);
        if (sx >= box.left + BpmTokens.xl && sx <= box.rect.right - BpmTokens.xl) endX[arriving.single] = sx;
      }
    }
    for (final path in adjacent) {
      final (sx, ex, lv) = (_startX(path, out), endX[path]!, levelOf[path]!);
      path.points = (sx - ex).abs() < 0.5
          ? [Offset(sx, path.from.rect.bottom), Offset(ex, path.to.top)]
          : [Offset(sx, path.from.rect.bottom), Offset(sx, lv), Offset(ex, lv), Offset(ex, path.to.top)];
    }
    double span(MapPath path) => (path.from.top - path.to.top).abs();
    final sideY = <MapPath, double>{};
    // Down a box's side in the order the paths come; a box's own loops last, the one round the outside first, so no
    // two cross there.
    int arrival(MapPath p, MapPath q) {
      final loop = (p.from == p.to ? 1 : 0) - (q.from == q.to ? 1 : 0);
      if (loop != 0) return loop;
      return p.from == p.to ? levelOf[q]!.compareTo(levelOf[p]!) : p.from.top.compareTo(q.from.top);
    }

    void spread(Iterable<MapPath> side) {
      for (final box in boxes) {
        final arriving = side.where((p) => p.to == box).toList()..sort(arrival);
        for (final (i, path) in arriving.indexed) {
          sideY[path] = box.top + box.height * (i + 1) / (arriving.length + 1);
        }
      }
    }

    spread([...back, ...loops]);
    spread(skips);
    final right = boxes.fold(0.0, (most, box) => math.max(most, box.rect.right));
    final left = boxes.fold(double.infinity, (least, box) => math.min(least, box.left));
    for (final (i, path) in (back.toList()..sort((p, q) => span(p).compareTo(span(q)))).indexed) {
      final (x, sx, lv, ty) = (right + lane * (i + 1), _startX(path, out), levelOf[path]!, sideY[path]!);
      path.points = [Offset(sx, path.from.rect.bottom), Offset(sx, lv), Offset(x, lv), Offset(x, ty), Offset(path.to.rect.right, ty)];
    }
    for (final (i, path) in (skips..sort((p, q) => span(p).compareTo(span(q)))).indexed) {
      final (x, sx, lv, ty) = (left - lane * (i + 1), _startX(path, out), levelOf[path]!, sideY[path]!);
      path.points = [Offset(sx, path.from.rect.bottom), Offset(sx, lv), Offset(x, lv), Offset(x, ty), Offset(path.to.left, ty)];
    }
    // A box's own loops: down from the action, round the box's right side in the gap beside it, back into that side
    // (the line, arrow and colours of every path); several nest, the deeper one outside.
    for (final box in boxes) {
      final own = loops.where((p) => p.from == box).toList()..sort((p, q) => levelOf[p]!.compareTo(levelOf[q]!));
      for (final (k, path) in own.indexed) {
        final x = box.rect.right + gapX / 2 + (k - (own.length - 1) / 2) * BpmTokens.xs;
        final (sx, lv, ty) = (_startX(path, out), levelOf[path]!, sideY[path]!);
        path.points = [Offset(sx, box.rect.bottom), Offset(sx, lv), Offset(x, lv), Offset(x, ty), Offset(box.rect.right, ty)];
      }
    }

    // 7. Everything moved right of the margin; the size holds the boxes and the lanes.
    var bounds = boxes.map((box) => box.rect).reduce((a, b) => a.expandToInclude(b));
    for (final path in paths) {
      for (final point in path.points) {
        bounds = bounds.expandToInclude(Rect.fromLTWH(point.dx, point.dy, 0, 0));
      }
    }
    final shift = Offset(margin - bounds.left, 0);
    for (final box in boxes) {
      box.left += shift.dx;
      box.openTask = box.openTask?.shift(shift);
      for (final action in box.actions) {
        action.rect = action.rect.shift(shift);
      }
    }
    for (final path in paths) {
      path.points = [for (final point in path.points) point + shift];
    }
    return FlowMap._(boxes, paths, Size(math.max(bounds.width + 2 * margin, 0), bounds.bottom + margin));
  }

  // Where a path leaves its box: under its action, or - automatic - spread along the bottom after the actions.
  static double _startX(MapPath path, Map<MapBox, List<MapPath>> out) {
    final box = path.from;
    if (path.action != null) return path.action!.rect.center.dx;
    final automatic = out[box]!.where((p) => p.action == null).toList();
    return box.left + box.width * (automatic.indexOf(path) + 1) / (automatic.length + 1);
  }

  static MapBox _boxOf(FlowNodeDto node, List<FlowHistoryDto> visits, List<FlowEdgeDto> edges) {
    final row = visits.where((v) => v.stepId == node.stepId).firstOrNull;
    final look = StepLook.ofNode(node, row);
    // The start reached once is the process starting: the header says who and when, the box does not say it again.
    final started = node.stepType == 'Start' && visits.length <= 1;
    final lines = switch (look) {
      StepLook.done || StepLook.timer => started ? const <String>[] : [F.doneBy(node.actedByName, Format.dateTime(node.actedAt))],
      StepLook.waiting => [
        if (node.approvers.isNotEmpty) F.waitingLine(node.approvers.first.name, node.approvers.length - 1),
        if (node.openedAt != null) F.opened(Format.dateTime(node.openedAt), Format.waited(node.openedAt)),
        if (node.timerAt != null) P.timerAt(node.timerAction, Format.dateTime(node.timerAt)),
      ],
      StepLook.stuck => [
        node.approverProblem.isNotEmpty ? F.nobodyCanAct : P.timerFailed,
        if (node.openedAt != null) F.opened(Format.dateTime(node.openedAt), Format.waited(node.openedAt)),
      ],
      StepLook.closed => [F.stateClosed],
      StepLook.notReached => const <String>[],
    };
    // Every action of the step (an older server sends none: the ones on its paths).
    final names = node.actions.isNotEmpty
        ? [for (final action in node.actions) action.name]
        : {for (final edge in edges) if (edge.actionName.isNotEmpty) edge.actionName, if (node.actionName.isNotEmpty) node.actionName}.toList();
    final taken = look == StepLook.done || look == StepLook.timer;
    return MapBox._(node, visits, look, lines, [
      for (final name in names) MapAction._(name, taken: taken && name == node.actionName),
    ]);
  }

  // The box holds its name (2 lines) and its lines beside the mark, then the Open task button, then the actions.
  static double _heightOf(MapBox box, TextTheme text, TextScaler scaler) {
    final textWidth = box.width - 2 * padH - StepMark.size - BpmTokens.sm;
    var words = _measure(box.node.name, text.titleSmall, scaler, maxLines: 2, width: textWidth).height;
    for (final line in box.lines) {
      words += lineGap + _measure(line, text.labelSmall, scaler, width: textWidth).height;
    }
    var height = padV + math.max(StepMark.size, words);
    if (box.canAct) height += BpmTokens.sm + BpmTokens.compactHeight;
    if (box.actions.isNotEmpty) height += BpmTokens.sm + chipHeightOf(text, scaler);
    return math.max(minBoxHeight, height + padV);
  }

  /// An action's height: 24, or more with a large system text size.
  static double chipHeightOf(TextTheme text, TextScaler scaler) => math.max(chipHeight, _measure('Ag', text.labelSmall, scaler).height + BpmTokens.sm);

  // The Open task button and the actions inside a placed box: the actions in one row at the bottom, centred (shrunk to
  // fit, never under 40), the button over them.
  static void _placeInside(MapBox box, TextTheme text, TextScaler scaler) {
    final inner = box.width - 2 * padH;
    final chip = chipHeightOf(text, scaler);
    var bottom = box.top + box.height - padV;
    if (box.actions.isNotEmpty) {
      final natural = [
        for (final action in box.actions)
          _measure(action.name, text.labelSmall?.copyWith(fontWeight: FontWeight.w600), scaler).width + 2 * chipPad + (action.taken ? check + BpmTokens.xs : 0),
      ];
      final gaps = chipGap * (natural.length - 1);
      final total = natural.fold(0.0, (sum, w) => sum + w) + gaps;
      final scale = total <= inner ? 1.0 : (inner - gaps) / (total - gaps);
      final widths = [for (final w in natural) math.max(minChip, w * scale)];
      var x = box.left + padH + math.max(0, (inner - widths.fold(0.0, (sum, w) => sum + w) - gaps) / 2);
      for (final (i, action) in box.actions.indexed) {
        action.rect = Rect.fromLTWH(x, bottom - chip, widths[i], chip);
        x += widths[i] + chipGap;
      }
      bottom -= chip + BpmTokens.sm;
    }
    box.openTask = box.canAct ? Rect.fromLTWH(box.left + padH, bottom - BpmTokens.compactHeight, inner, BpmTokens.compactHeight) : null;
  }

  static Size _measure(String text, TextStyle? style, TextScaler scaler, {int maxLines = 1, double width = double.infinity}) {
    final painter = TextPainter(
      text: TextSpan(text: text, style: style),
      maxLines: maxLines,
      ellipsis: '…',
      textDirection: TextDirection.ltr,
      textScaler: scaler,
    )..layout(maxWidth: width);
    final size = painter.size;
    painter.dispose();
    return size;
  }

  /// The step a view opens on: the first one waiting, otherwise the last one done.
  MapBox? get focus {
    final waiting = boxes.where((box) => box.open).firstOrNull;
    if (waiting != null) return waiting;
    final done = boxes.where((box) => box.node.actedAt != null).toList()..sort((a, b) => a.node.actedAt!.compareTo(b.node.actedAt!));
    return done.lastOrNull;
  }
}

// ---- How it is drawn --------------------------------------------------------------------------------------------

/// The drawing at its natural size: the boxes, the paths and the actions painted; every step's mark and words on top,
/// the whole box one tap (onStep: its sheet), the Open task button where the viewer can act.
class FlowMapView extends StatelessWidget {
  const FlowMapView({super.key, required this.map, required this.onStep, required this.onOpenTask});

  final FlowMap map;
  final void Function(MapBox box) onStep;
  final void Function(MapBox box) onOpenTask;

  @override
  Widget build(BuildContext context) {
    final painter = _MapPainter(map, BpmTokens.of(context), Theme.of(context).textTheme.labelSmall, MediaQuery.textScalerOf(context));
    return SizedBox.fromSize(
      size: map.size,
      child: Stack(
        children: [
          Positioned.fill(child: CustomPaint(painter: painter)),
          for (final box in map.boxes) ...[
            Positioned.fromRect(rect: box.rect, child: _BoxWords(box: box, onTap: () => onStep(box))),
            if (box.openTask != null)
              Positioned.fromRect(
                rect: box.openTask!,
                child: CompactButton(label: F.openTask, primary: true, icon: Icons.edit_note_rounded, onPressed: () => onOpenTask(box)),
              ),
          ],
        ],
      ),
    );
  }
}

/// A box's mark and words (DESIGN.md "Flow map"): the state mark, the name in 2 lines, the lines under it. A screen
/// reader hears the state, the name, the lines and the actions.
class _BoxWords extends StatelessWidget {
  const _BoxWords({required this.box, this.onTap});
  final MapBox box;
  final VoidCallback? onTap;

  @override
  Widget build(BuildContext context) {
    final text = Theme.of(context).textTheme;
    final muted = box.look == StepLook.notReached;
    final taken = box.actions.where((a) => a.taken).firstOrNull;
    final label = [
      box.look.word,
      box.node.name,
      if (box.visits.length > 1) F.reached(box.visits.length),
      ...box.lines,
      if (taken != null) F.tookAction(taken.name),
      if (box.actions.isNotEmpty) F.actionsOf([for (final a in box.actions) a.name]),
    ].join(', ');
    return Semantics(
      button: true,
      label: label,
      excludeSemantics: true,
      onTap: onTap,
      child: Material(
        type: MaterialType.transparency,
        child: InkWell(
          borderRadius: BorderRadius.circular(BpmTokens.radiusCard),
          onTap: onTap,
          child: Padding(
            padding: const EdgeInsets.fromLTRB(FlowMap.padH, FlowMap.padV, FlowMap.padH, FlowMap.padV),
            child: Align(
              alignment: Alignment.topLeft,
              child: Row(
                crossAxisAlignment: CrossAxisAlignment.start,
                children: [
                  StepMark(look: box.look),
                  const SizedBox(width: BpmTokens.sm),
                  Expanded(
                    child: Column(
                      crossAxisAlignment: CrossAxisAlignment.start,
                      children: [
                        Text(
                          box.node.name,
                          maxLines: 2,
                          overflow: TextOverflow.ellipsis,
                          style: muted ? text.titleSmall?.copyWith(color: BpmTokens.textMuted) : text.titleSmall,
                        ),
                        for (final line in box.lines) ...[
                          const SizedBox(height: FlowMap.lineGap),
                          Text(line, maxLines: 1, overflow: TextOverflow.ellipsis, style: text.labelSmall?.copyWith(color: BpmTokens.textMuted)),
                        ],
                      ],
                    ),
                  ),
                ],
              ),
            ),
          ),
        ),
      ),
    );
  }
}

/// Paints the boxes (fill and border by their state; not reached dashed; "×2" on a step reached twice), the paths
/// (taken: brand, solid; not taken: contour, dashed; rounded corners, an arrowhead) and the actions (the taken one
/// filled with a check, the others outlined).
class _MapPainter extends CustomPainter {
  _MapPainter(this.map, this.tokens, this.labelStyle, this.scaler);

  final FlowMap map;
  final BpmTokens tokens;
  final TextStyle? labelStyle;
  final TextScaler scaler;

  @override
  void paint(Canvas canvas, Size size) {
    for (final box in map.boxes) {
      _box(canvas, box);
    }
    // The taken paths over the others, the actions over the paths.
    final paths = [...map.paths]..sort((a, b) => (a.taken ? 1 : 0) - (b.taken ? 1 : 0));
    for (final path in paths) {
      _path(canvas, path);
    }
    for (final box in map.boxes) {
      for (final action in box.actions) {
        _action(canvas, box, action);
      }
      if (box.visits.length > 1) _times(canvas, box);
    }
  }

  void _box(Canvas canvas, MapBox box) {
    final neutral = BpmTokens.tones[Tone.neutral]!;
    final notReached = box.look == StepLook.notReached;
    final (Color fill, Color border, double width) = switch (box.look) {
      StepLook.done || StepLook.timer => (BpmTokens.doneBg, BpmTokens.done, 1.5),
      StepLook.waiting => (BpmTokens.attentionBg, BpmTokens.attention, 2.0),
      StepLook.stuck => (BpmTokens.errorBg, BpmTokens.error, 2.0),
      StepLook.closed => (neutral.fill, neutral.ink, 1.5),
      StepLook.notReached => (BpmTokens.surface, BpmTokens.contour, 1.5),
    };
    final shape = RRect.fromRectAndRadius(box.rect, Radius.circular(BpmTokens.radiusCard));
    canvas.drawRRect(shape, Paint()..color = fill);
    final outline = Path()..addRRect(shape.deflate(width / 2));
    canvas.drawPath(
      notReached ? _dashed(outline) : outline,
      Paint()
        ..color = border
        ..style = PaintingStyle.stroke
        ..strokeWidth = width,
    );
  }

  void _path(Canvas canvas, MapPath path) {
    final points = <Offset>[];
    for (final point in path.points) {
      if (points.isEmpty || (points.last - point).distance > 0.5) points.add(point);
    }
    if (points.length < 2) return;
    final color = path.taken ? BpmTokens.done : BpmTokens.contour;
    final end = points.last;
    final along = end - points[points.length - 2];
    final direction = along / along.distance;
    // The line stops at the arrowhead's base.
    final line = _rounded([...points.take(points.length - 1), end - direction * FlowMap.arrow], BpmTokens.sm);
    canvas.drawPath(
      path.taken ? line : _dashed(line),
      Paint()
        ..color = color
        ..style = PaintingStyle.stroke
        ..strokeWidth = path.taken ? 2.5 : 1.5
        ..strokeCap = StrokeCap.round
        ..strokeJoin = StrokeJoin.round,
    );
    final side = Offset(-direction.dy, direction.dx) * (FlowMap.arrow / 2);
    final base = end - direction * FlowMap.arrow;
    canvas.drawPath(
      Path()
        ..moveTo(end.dx, end.dy)
        ..lineTo((base + side).dx, (base + side).dy)
        ..lineTo((base - side).dx, (base - side).dy)
        ..close(),
      Paint()..color = color,
    );
  }

  // An action: the taken one filled green (done) with a white check, the others outlined - in body ink while the step can
  // still take them, muted once it cannot.
  void _action(Canvas canvas, MapBox box, MapAction action) {
    final rect = action.rect;
    final shape = RRect.fromRectAndRadius(rect, Radius.circular(rect.height / 2));
    final offered = box.open;
    if (action.taken) {
      canvas.drawRRect(shape, Paint()..color = BpmTokens.done);
    } else {
      canvas.drawRRect(shape, Paint()..color = BpmTokens.surface);
      canvas.drawRRect(
        shape.deflate(0.5),
        Paint()
          ..color = offered ? BpmTokens.textMuted : BpmTokens.contour
          ..style = PaintingStyle.stroke
          ..strokeWidth = 1,
      );
    }
    var left = rect.left + FlowMap.chipPad;
    if (action.taken) {
      final mid = rect.center.dy;
      canvas.drawPath(
        Path()
          ..moveTo(left, mid)
          ..lineTo(left + FlowMap.check * 0.35, mid + FlowMap.check * 0.35)
          ..lineTo(left + FlowMap.check, mid - FlowMap.check * 0.4),
        Paint()
          ..color = Colors.white
          ..style = PaintingStyle.stroke
          ..strokeWidth = 2
          ..strokeCap = StrokeCap.round
          ..strokeJoin = StrokeJoin.round,
      );
      left += FlowMap.check + BpmTokens.xs;
    }
    final ink = action.taken ? Colors.white : (offered ? BpmTokens.textBody : BpmTokens.textMuted);
    final painter = TextPainter(
      text: TextSpan(text: action.name, style: labelStyle?.copyWith(color: ink, fontWeight: FontWeight.w600)),
      maxLines: 1,
      ellipsis: '…',
      textDirection: TextDirection.ltr,
      textScaler: scaler,
    )..layout(maxWidth: math.max(0, rect.right - FlowMap.chipPad - left));
    painter.paint(canvas, Offset(left + (rect.right - FlowMap.chipPad - left - painter.width) / 2, rect.center.dy - painter.height / 2));
    painter.dispose();
  }

  // "×2" on the box's top right corner: the process was at this step more than once (the sheet lists every time).
  void _times(Canvas canvas, MapBox box) {
    final neutral = BpmTokens.tones[Tone.neutral]!;
    final painter = TextPainter(
      text: TextSpan(text: F.times(box.visits.length), style: labelStyle?.copyWith(color: neutral.ink, fontWeight: FontWeight.w600)),
      maxLines: 1,
      textDirection: TextDirection.ltr,
      textScaler: scaler,
    )..layout();
    final rect = Rect.fromCenter(
      center: Offset(box.rect.right - BpmTokens.sm - painter.width / 2, box.top),
      width: painter.width + 2 * BpmTokens.xs + 2,
      height: painter.height + 2,
    );
    final shape = RRect.fromRectAndRadius(rect, Radius.circular(rect.height / 2));
    canvas.drawRRect(shape, Paint()..color = neutral.fill);
    canvas.drawRRect(
      shape.deflate(0.5),
      Paint()
        ..color = BpmTokens.contour
        ..style = PaintingStyle.stroke
        ..strokeWidth = 1,
    );
    painter.paint(canvas, rect.center - Offset(painter.width / 2, painter.height / 2));
    painter.dispose();
  }

  // Orthogonal points joined with rounded corners.
  static Path _rounded(List<Offset> points, double radius) {
    final path = Path()..moveTo(points.first.dx, points.first.dy);
    for (var i = 1; i < points.length - 1; i++) {
      final (before, corner, after) = (points[i - 1], points[i], points[i + 1]);
      final r = math.min(radius, math.min((corner - before).distance, (after - corner).distance) / 2);
      final into = corner - (corner - before) / (corner - before).distance * r;
      final out = corner + (after - corner) / (after - corner).distance * r;
      path
        ..lineTo(into.dx, into.dy)
        ..quadraticBezierTo(corner.dx, corner.dy, out.dx, out.dy);
    }
    return path..lineTo(points.last.dx, points.last.dy);
  }

  static Path _dashed(Path source) {
    const dash = 5.0;
    const gap = 4.0;
    final dashed = Path();
    for (final metric in source.computeMetrics()) {
      for (var at = 0.0; at < metric.length; at += dash + gap) {
        dashed.addPath(metric.extractPath(at, math.min(at + dash, metric.length)), Offset.zero);
      }
    }
    return dashed;
  }

  @override
  bool shouldRepaint(_MapPainter old) => old.map != map || old.tokens != tokens || old.scaler != scaler;
}
