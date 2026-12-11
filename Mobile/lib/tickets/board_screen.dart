import 'dart:async';

import 'package:flutter/material.dart';
import 'package:flutter/services.dart';
import 'package:intl/intl.dart';

import '../api/api_client.dart';
import '../api/models.g.dart';
import '../realtime/realtime.dart';
import '../ui/ui.dart';
import 'ticket_permissions.dart';
import 'ticket_sheets.dart';
import 'tickets_strings.dart';

// DESIGN.md: a board column on the phone - one and a bit fit the screen, so the next one shows there is more.
const _columnWidth = 288.0;

/// A project's board, simply (user decision 2026-10-30: no dragging on the phone): GET api/Projects/{code}/Board - its
/// columns side by side, scrolled sideways, each with its cards; the running sprint above them. A tap opens the ticket;
/// holding a card offers its moves (the server's, `BoardDto.Moves`; only with "Move tickets", the person's detailed
/// permission), and the answer is the board as it is afterwards.
class BoardScreen extends StatefulWidget {
  const BoardScreen({super.key, required this.code, this.name});
  final String code;
  final String? name;

  @override
  State<BoardScreen> createState() => _BoardScreenState();
}

class _BoardScreenState extends State<BoardScreen> with ScreenData<BoardScreen, BoardDto> {
  String? _moving;

  String get _path => 'Projects/${Uri.encodeComponent(widget.code)}/Board';

  // Someone else's change on this project ("ticket.changed" { projectId, ticketId }) is fetched too.
  @override
  List<String> get news => const ['ticket.changed'];

  @override
  bool hears(News news) => news.id('projectId')?.toLowerCase() == data?.project?.id.toLowerCase();

  @override
  Future<BoardDto> fetch() async => BoardDto.fromJson(await services.api.getObject(_path));

  Future<void> _open(String key) async {
    await services.navigation.openTicket(key);
    reloadSoon();
  }

  Future<void> _offerMoves(BoardDto board, BoardCardDto card) async {
    final project = board.project;
    if (!project.may(TicketPermission.transition) || _moving != null) return;
    final moves = board.moves[card.moveKey] ?? const <BoardMoveDto>[];
    if (moves.isEmpty) return;
    unawaited(HapticFeedback.selectionClick());
    // Each move with the category of the status it leads to (the board's own statuses), for its pill's colour.
    final categories = {for (final column in board.columns) for (final s in column.statuses) s.id: s.category};
    final move = await pickMove(context, [
      for (final m in moves)
        TicketMoveDto(transitionId: m.transitionId, name: m.name, toStatus: m.toStatus, toCategory: categories[m.toStatusId] ?? ''),
    ]);
    if (move == null || !mounted) return;
    setState(() => _moving = card.id);
    try {
      final answer = await services.api.post('$_path/Moves', MoveCardRequest(ticketId: card.id, transitionId: move.transitionId).toJson());
      if (!mounted) return;
      setState(() => data = BoardDto.fromJson(answer! as Map<String, dynamic>));
      showSnack(context, Tk.moved(move.toStatus), tone: Tone.success);
    } on ApiException catch (e) {
      unawaited(HapticFeedback.heavyImpact());
      if (mounted) showSnack(context, e.message, tone: Tone.danger);
      reloadSoon();
    } finally {
      if (mounted) setState(() => _moving = null);
    }
  }

  @override
  Widget build(BuildContext context) {
    final project = data?.project;
    return Scaffold(
      appBar: PushedBar(title: project?.name ?? widget.name ?? widget.code, subtitle: Tk.board),
      body: loaded(_board, cards: 3),
    );
  }

  Widget _board(BoardDto board) {
    final text = Theme.of(context).textTheme;
    final sprint = board.sprint;
    final canMove = board.project.may(TicketPermission.transition);
    return RefreshIndicator(
      onRefresh: () => reload(loud: true),
      child: CustomScrollView(
        physics: const AlwaysScrollableScrollPhysics(),
        slivers: [
          SliverToBoxAdapter(
            child: Padding(
              padding: const EdgeInsets.fromLTRB(BpmTokens.edge, BpmTokens.md, BpmTokens.edge, 0),
              child: Column(
                crossAxisAlignment: CrossAxisAlignment.start,
                children: [
                  if (sprint != null) ...[
                    Text(sprint.name, style: text.titleMedium),
                    Text(
                      Tk.sprintLine(sprint.goal, sprint.endDate.isEmpty ? '' : Format.day(DateTime.tryParse(sprint.endDate))),
                      style: text.bodySmall,
                    ),
                    if (sprint.isOverdue) const InfoLine(Tk.sprintOverdue, icon: Icons.schedule_rounded, tone: Tone.attention),
                  ],
                  if (board.unmappedCount > 0) InfoLine(Tk.unmapped(board.unmappedCount), icon: Icons.info_outline_rounded),
                  if (canMove) InfoLine(Tk.holdToMove, icon: Icons.touch_app_outlined),
                ],
              ),
            ),
          ),
          SliverFillRemaining(
            hasScrollBody: true,
            child: ListView(
              scrollDirection: Axis.horizontal,
              padding: const EdgeInsets.fromLTRB(BpmTokens.edge, BpmTokens.md, BpmTokens.edge, BpmTokens.lg),
              children: [
                for (final column in board.columns)
                  Padding(
                    padding: const EdgeInsets.only(right: BpmTokens.md),
                    child: SizedBox(
                      width: _columnWidth,
                      child: _Column(
                        column: column,
                        moving: _moving,
                        onOpen: (card) => unawaited(_open(card.key)),
                        onHold: canMove ? (card) => unawaited(_offerMoves(board, card)) : null,
                      ),
                    ),
                  ),
              ],
            ),
          ),
        ],
      ),
    );
  }
}

/// One column: its name and how many cards, toned by its first status's category; its cards scroll inside it.
class _Column extends StatelessWidget {
  const _Column({required this.column, required this.moving, required this.onOpen, this.onHold});
  final BoardColumnDto column;
  final String? moving;
  final void Function(BoardCardDto card) onOpen;
  final void Function(BoardCardDto card)? onHold;

  @override
  Widget build(BuildContext context) {
    final text = Theme.of(context).textTheme;
    final tone = BpmTokens.tones[BpmTokens.toneOfTicketCategory(column.statuses.firstOrNull?.category ?? '')]!;
    return DecoratedBox(
      decoration: BoxDecoration(color: tone.fill, borderRadius: BorderRadius.circular(BpmTokens.radiusCard)),
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.stretch,
        children: [
          Padding(
            padding: const EdgeInsets.fromLTRB(BpmTokens.md, BpmTokens.md, BpmTokens.md, BpmTokens.sm),
            child: Semantics(
              header: true,
              child: Row(
                children: [
                  Expanded(child: Text(column.name.toUpperCase(), style: text.labelLarge?.copyWith(color: tone.ink))),
                  Text('${column.cards.length}', style: text.labelLarge?.copyWith(color: tone.ink)),
                ],
              ),
            ),
          ),
          Expanded(
            child: column.cards.isEmpty
                ? const EmptyState(Tk.emptyColumn)
                : ListView.separated(
                    padding: const EdgeInsets.fromLTRB(BpmTokens.sm, 0, BpmTokens.sm, BpmTokens.sm),
                    itemCount: column.cards.length,
                    separatorBuilder: (_, _) => const SizedBox(height: BpmTokens.sm),
                    itemBuilder: (_, i) {
                      final card = column.cards[i];
                      return _Card(
                        card: card,
                        busy: moving == card.id,
                        onTap: () => onOpen(card),
                        onLongPress: onHold == null ? null : () => onHold!(card),
                      );
                    },
                  ),
          ),
        ],
      ),
    );
  }
}

/// A card: its key and type, its title, its priority and points, who has it.
class _Card extends StatelessWidget {
  const _Card({required this.card, required this.busy, required this.onTap, this.onLongPress});
  final BoardCardDto card;
  final bool busy;
  final VoidCallback onTap;
  final VoidCallback? onLongPress;

  @override
  Widget build(BuildContext context) {
    final text = Theme.of(context).textTheme;
    final c = card;
    final points = c.storyPoints;
    return BpmCard(
      onTap: onTap,
      onLongPress: onLongPress,
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.start,
        children: [
          Row(
            children: [
              Expanded(child: Text([c.key, c.type].where((s) => s.isNotEmpty).join(' · '), style: text.labelMedium)),
              if (busy) const BpmSpinner(),
            ],
          ),
          const SizedBox(height: BpmTokens.xs),
          Text(c.title, maxLines: 3, overflow: TextOverflow.ellipsis, style: text.titleSmall),
          if (c.parentKey.isNotEmpty) Text('${c.parentKey} · ${c.parentTitle}', maxLines: 1, overflow: TextOverflow.ellipsis, style: text.bodySmall),
          const SizedBox(height: BpmTokens.sm),
          Row(
            children: [
              Expanded(
                child: Text(
                  [if (c.priority.isNotEmpty) c.priority, if (points != null) NumberFormat.decimalPattern().format(points)].join(' · '),
                  style: text.bodySmall,
                ),
              ),
              if (c.ownerName.isNotEmpty) PersonAvatar(name: c.ownerName, userId: c.ownerId, size: 24),
            ],
          ),
        ],
      ),
    );
  }
}
