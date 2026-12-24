import 'dart:async';

import 'package:flutter/material.dart';

import '../api/models.g.dart';
import '../realtime/realtime.dart';
import '../ui/ui.dart';
import 'ticket_parts.dart';
import 'ticket_sheets.dart';
import 'ticket_permissions.dart';
import 'tickets_strings.dart';

/// A project's tickets (the web's Tickets list, GET api/Projects/{code}/Tickets): words or a key, Mine, Hide done
/// (on at first: the phone shows the work still open), a status, a type, a label - filtered, sorted and cut by the
/// server, which also says how many match. A row opens the ticket; the board is in the top bar; New ticket is the button
/// bottom right for someone who may work in the project.
class ProjectScreen extends StatefulWidget {
  const ProjectScreen({super.key, required this.code, this.name});
  final String code;
  final String? name;

  @override
  State<ProjectScreen> createState() => _ProjectScreenState();
}

class _ProjectScreenState extends State<ProjectScreen> with ScreenData<ProjectScreen, TicketListDto> {
  String _words = '';
  bool _mine = false;
  bool _hideDone = true;
  String? _status;
  String? _type;
  String? _label;
  int? _take;

  String get _path => 'Projects/${Uri.encodeComponent(widget.code)}';

  // Someone else's change on this project ("ticket.changed" { projectId, ticketId }) is fetched too.
  @override
  List<String> get news => const ['ticket.changed'];

  @override
  bool hears(News news) => news.id('projectId')?.toLowerCase() == data?.project?.id.toLowerCase();

  @override
  Future<TicketListDto> fetch() async => TicketListDto.fromJson(
    await services.api.getObject('$_path/Tickets', {
      'q': _words.isEmpty ? null : _words,
      'owner': _mine ? services.session.userId : null,
      'hideDone': _hideDone ? 'true' : null,
      'status': _status,
      'type': _type,
      'label': _label,
      'take': _take?.toString(),
    }),
  );

  void _filter(VoidCallback change) {
    setState(change);
    unawaited(reload(loud: true));
  }

  Future<void> _choose(String title, String any, List<TicketOptionDto> options, String? current, void Function(String?) set) async {
    final chosen = await pickOption(
      context,
      title: title,
      selected: current,
      options: [
        (id: null, label: any, detail: '', person: false),
        for (final o in options) (id: o.id, label: o.name, detail: '', person: false),
      ],
    );
    if (chosen != null && chosen.id != current) _filter(() => set(chosen.id));
  }

  Future<void> _open(String key) async {
    await services.navigation.openTicket(key);
    reloadSoon();
  }

  Future<void> _create() async {
    final key = await services.navigation.openNewTicket(widget.code);
    if (key == null) return;
    reloadSoon();
    await _open(key);
  }

  // A filter with choices: its name, or the one chosen; a tap offers them with "any" first.
  Widget _choicePill(String title, String any, List<TicketOptionDto> options, String? current, void Function(String?) set) {
    return Padding(
      padding: const EdgeInsets.only(left: BpmTokens.sm),
      child: FilterPill(
        label: current == null ? title : options.where((o) => o.id == current).firstOrNull?.name ?? title,
        selected: current != null,
        trailing: const Icon(Icons.expand_more_rounded, size: BpmTokens.lg, color: BpmTokens.textBody),
        onTap: () => unawaited(_choose(title, any, options, current, set)),
      ),
    );
  }

  @override
  Widget build(BuildContext context) {
    final list = data;
    final project = list?.project;
    return Scaffold(
      appBar: PushedBar(
        title: project?.name ?? widget.name ?? widget.code,
        subtitle: project?.code ?? widget.code,
        actions: [
          IconButton(
            tooltip: Tk.board,
            icon: const Icon(EntityIcons.project),
            onPressed: () => services.navigation.openBoard(project?.code ?? widget.code, name: project?.name ?? widget.name),
          ),
        ],
      ),
      body: Column(
        crossAxisAlignment: CrossAxisAlignment.stretch,
        children: [
          Padding(
            padding: const EdgeInsets.fromLTRB(BpmTokens.edge, BpmTokens.sm, BpmTokens.edge, 0),
            child: SearchField(
              hint: Tk.searchTickets,
              onSubmitted: (text) => _filter(() => _words = text.trim()),
              onChanged: (text) {
                if (text.trim().isEmpty && _words.isNotEmpty) _filter(() => _words = '');
              },
            ),
          ),
          SizedBox(
            height: BpmTokens.touch + BpmTokens.md,
            child: ListView(
              scrollDirection: Axis.horizontal,
              padding: const EdgeInsets.symmetric(horizontal: BpmTokens.edge, vertical: BpmTokens.sm),
              children: [
                FilterPill(label: Tk.mine, selected: _mine, onTap: () => _filter(() => _mine = !_mine)),
                const SizedBox(width: BpmTokens.sm),
                FilterPill(label: Tk.hideDone, selected: _hideDone, onTap: () => _filter(() => _hideDone = !_hideDone)),
                if (list != null) ...[
                  _choicePill(
                    Tk.status,
                    Tk.anyStatus,
                    [for (final s in list.statuses) TicketOptionDto(id: s.id, name: s.name)],
                    _status,
                    (id) => _status = id,
                  ),
                  if (list.types.length > 1)
                    _choicePill(
                      Tk.type,
                      Tk.anyType,
                      [for (final t in list.types) TicketOptionDto(id: t.id, name: t.name)],
                      _type,
                      (id) => _type = id,
                    ),
                  if (list.labels.isNotEmpty) _choicePill(Tk.labels, Tk.anyLabel, list.labels, _label, (id) => _label = id),
                ],
              ],
            ),
          ),
          Expanded(child: loaded(_rows)),
        ],
      ),
      floatingActionButton: project.may(TicketPermission.create)
          ? BpmFab(icon: Icons.add_rounded, label: Tk.newTicket, onPressed: () => unawaited(_create()))
          : null,
    );
  }

  Widget _rows(TicketListDto list) {
    final text = Theme.of(context).textTheme;
    final more = list.takes.where((n) => n > list.take).firstOrNull;
    return RefreshIndicator(
      onRefresh: () => reload(loud: true),
      child: ListView(
        physics: const AlwaysScrollableScrollPhysics(),
        // Room for the button over the last row.
        padding: const EdgeInsets.fromLTRB(BpmTokens.edge, BpmTokens.sm, BpmTokens.edge, BpmTokens.touch + BpmTokens.xxl + BpmTokens.lg),
        children: [
          if (list.rows.isEmpty)
            const EmptyState(Tk.noTickets)
          else ...[
            if (list.total > list.rows.length)
              Padding(
                padding: const EdgeInsets.only(bottom: BpmTokens.sm),
                child: Text(Tk.showing(list.rows.length, list.total), style: text.labelMedium),
              ),
            BpmGroup(
              children: [
                for (final r in list.rows)
                  TicketRow(
                    ticketKey: r.key,
                    title: r.title,
                    status: r.status,
                    category: r.category,
                    meta: [
                      if (r.ownerName.isNotEmpty) r.ownerName,
                      if (r.priority.isNotEmpty) r.priority,
                      if (r.dueDate.isNotEmpty) Format.day(DateTime.tryParse(r.dueDate)),
                    ].join(' · '),
                    onTap: () => unawaited(_open(r.key)),
                  ),
              ],
            ),
            if (list.total > list.rows.length && more != null)
              Padding(
                padding: const EdgeInsets.only(top: BpmTokens.md),
                child: OutlinedButton(onPressed: () => _filter(() => _take = more), child: const Text(Tk.showMore)),
              ),
          ],
        ],
      ),
    );
  }
}
