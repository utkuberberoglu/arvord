import 'dart:async';

import 'package:flutter/material.dart';

import '../api/api_client.dart';
import '../api/models.g.dart';
import '../app_services.dart';
import '../l10n/strings.dart';
import '../tickets/ticket_parts.dart';
import '../ui/ui.dart';
import 'processes_strings.dart';

/// Search (EXPERIENCE.md §6, GET api/Search): a process number, a ticket key (ERP-12), or words found in the values of
/// submitted steps - the backend decides what matches and what the person may see. A number that finds its process
/// opens its flow straight away, a key its ticket; a hit shows the field the words were found in. From a process's page
/// the search stays inside that process.
class SearchScreen extends StatefulWidget {
  const SearchScreen({super.key, this.processId, this.processName});

  final String? processId;
  final String? processName;

  @override
  State<SearchScreen> createState() => _SearchScreenState();
}

class _SearchScreenState extends State<SearchScreen> {
  String _query = '';
  SearchResultDto? _result;
  List<SearchHitDto> _hits = const [];
  ApiException? _error;
  bool _busy = false;
  int _asked = 0;

  Future<void> _search(String text, {int page = 0}) async {
    final query = text.trim();
    if (query.isEmpty || (_busy && page > 0)) return;
    final services = AppServices.of(context);
    final ask = ++_asked;
    setState(() {
      _busy = true;
      if (page == 0) {
        _query = query;
        _error = null;
        _result = null;
        _hits = const [];
      }
    });
    try {
      final result = SearchResultDto.fromJson(
        await services.api.getObject('Search', {'q': query, 'process': widget.processId, 'page': '$page'}),
      );
      if (!mounted || ask != _asked) return;
      // Found by its number (a hit with no step behind it): the process itself, at once; by its key, the ticket.
      if (page == 0 && result.hits.length == 1 && result.hits.first.stepId == null) {
        services.navigation.openFlow(instanceId: result.hits.first.instanceId);
      } else if (page == 0 && result.tickets.length == 1) {
        unawaited(services.navigation.openTicket(result.tickets.first.key));
      }
      setState(() {
        _result = result;
        _hits = page == 0 ? result.hits : [..._hits, ...result.hits];
        _busy = false;
      });
    } on ApiException catch (e) {
      if (!mounted || ask != _asked) return;
      setState(() {
        _busy = false;
        if (page == 0) _error = e;
      });
      if (page > 0) showSnack(context, e.message, tone: Tone.danger);
    }
  }

  @override
  Widget build(BuildContext context) {
    return Scaffold(
      appBar: PushedBar(title: P.searchTitle, subtitle: widget.processName),
      body: Column(
        children: [
          Padding(
            padding: const EdgeInsets.fromLTRB(BpmTokens.edge, BpmTokens.sm, BpmTokens.edge, 0),
            child: SearchField(hint: P.searchHint, autofocus: true, onSubmitted: (text) => unawaited(_search(text))),
          ),
          Expanded(child: _results()),
        ],
      ),
    );
  }

  Widget _results() {
    final result = _result;
    if (_error != null) return ErrorState(_error!.message, onRetry: () => unawaited(_search(_query)));
    if (_busy && _hits.isEmpty) return const SkeletonList(cards: 3);
    if (result == null) return const EmptyState(P.searchLead);
    if (!result.available) return EmptyState(result.message);
    // A query the server read as a ticket key is answered with that ticket only.
    if (result.ticketKey.isNotEmpty) {
      if (result.tickets.isEmpty) return EmptyState(P.noTicket(result.ticketKey));
      return ListView(
        padding: const EdgeInsets.fromLTRB(BpmTokens.edge, BpmTokens.md, BpmTokens.edge, BpmTokens.xl),
        children: [
          BpmGroup(
            children: [
              for (final t in result.tickets)
                TicketRow(
                  ticketKey: t.key,
                  title: t.title,
                  status: t.status,
                  category: t.category,
                  meta: t.projectName,
                  onTap: () => AppServices.of(context).navigation.openTicket(t.key),
                ),
            ],
          ),
        ],
      );
    }
    if (_hits.isEmpty) return EmptyState(P.noMatch(_query));
    return ListView(
      padding: const EdgeInsets.fromLTRB(BpmTokens.edge, BpmTokens.md, BpmTokens.edge, BpmTokens.xl),
      children: [
        BpmGroup(children: [for (final hit in _hits) _HitRow(hit: hit)]),
        if (result.hasMore)
          Padding(
            padding: const EdgeInsets.only(top: BpmTokens.md),
            child: OutlinedButton(
              onPressed: _busy ? null : () => unawaited(_search(_query, page: result.page + 1)),
              child: const Text(P.showMore),
            ),
          ),
      ],
    );
  }
}

/// A hit: the process and its status, its number and the step whose values matched, the field the words are in.
class _HitRow extends StatelessWidget {
  const _HitRow({required this.hit});
  final SearchHitDto hit;

  @override
  Widget build(BuildContext context) {
    return ProcessRow(
      title: hit.workflowName,
      pill: StatusPill.status(hit.status),
      meta: [S.processNo(hit.requestNumber), if (hit.stepName.isNotEmpty) hit.stepName, Format.day(hit.at)].join(' · '),
      lines: [if (hit.fieldLabel.isNotEmpty) InfoLine(P.found(hit.fieldLabel, hit.fieldValue), muted: false)],
      onTap: () => AppServices.of(context).navigation.openFlow(instanceId: hit.instanceId),
    );
  }
}
