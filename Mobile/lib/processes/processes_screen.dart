import 'dart:async';

import 'package:flutter/material.dart';

import '../api/models.g.dart';
import '../app_services.dart';
import '../l10n/strings.dart';
import '../ui/ui.dart';
import 'menu_items.dart';
import 'processes_strings.dart';
import 'search_screen.dart';

/// The Processes tab (EXPERIENCE.md §6; called Records from 2026-10-29, Processes again by user decision 2026-10-30;
/// starting is Home's Start new process, this is where one looks at what happened): the web menu's groups with what the person may open in them. A process
/// opens on its records, so its row says what it holds - "1 running · 11 completed" (GET api/Processes/Overview, the
/// process page's own counting); a report and a data list say what they are. The menu is GET api/Me, the same
/// everywhere; pull to refresh asks for both again. Search in the top bar finds a process by number or a field value.
class ProcessesScreen extends StatefulWidget {
  const ProcessesScreen({super.key});

  @override
  State<ProcessesScreen> createState() => _ProcessesScreenState();
}

class _ProcessesScreenState extends State<ProcessesScreen> {
  late AppServices _services;
  bool _started = false;
  bool _failed = false;

  /// Per process, its records' numbers (null until they come, or when they could not: the rows say their kind).
  Map<String, ProcessCountsDto>? _counts;

  @override
  void didChangeDependencies() {
    super.didChangeDependencies();
    if (_started) return;
    _started = true;
    _services = AppServices.of(context);
    // The menu is loaded at sign-in; when that failed, this tab asks again.
    unawaited(_services.me.me == null ? _load() : _loadCounts());
  }

  Future<void> _load() async {
    await Future.wait([_services.me.load(), _loadCounts()]);
    if (mounted) setState(() => _failed = _services.me.me == null);
  }

  Future<void> _loadCounts() async {
    try {
      final overview = ProcessesOverviewDto.fromJson(await _services.api.getObject('Processes/Overview'));
      if (mounted) setState(() => _counts = {for (final counts in overview.processes) counts.processId: counts});
    } on Exception {
      // The rows keep their kind; the next pull asks again.
    }
  }

  // What a row says under its name: a process its records, a report or a data list its kind.
  String _detailOf(MenuEntry entry) {
    final counts = _counts;
    if (entry.kind != MenuKind.process || counts == null) return entry.kindWord;
    final mine = counts[entry.id];
    return P.records(mine?.running ?? 0, mine?.completed ?? 0);
  }

  @override
  Widget build(BuildContext context) {
    return Scaffold(
      appBar: RootBar(
        title: S.processes,
        searchLabel: P.searchTitle,
        onSearch: () => Navigator.of(context).push(MaterialPageRoute<void>(builder: (_) => const SearchScreen())),
      ),
      body: ListenableBuilder(
        listenable: _services.me,
        builder: (context, _) {
          final me = _services.me.me;
          if (me == null) {
            if (!_failed) return const SkeletonList();
            return ErrorState(
              S.serverError,
              onRetry: () {
                setState(() => _failed = false);
                unawaited(_load());
              },
            );
          }
          final sections = MenuSection.of(me);
          // Without groups there is no header to keep the first card off the bar.
          final headless = sections.isNotEmpty && sections.first.header(sections).isEmpty;
          return RefreshIndicator(
            onRefresh: _load,
            child: ListView(
              physics: const AlwaysScrollableScrollPhysics(),
              padding: EdgeInsets.only(top: headless ? BpmTokens.lg : 0, bottom: BpmTokens.xl),
              children: [
                if (sections.isEmpty) const EmptyState(P.nothingHere),
                for (final section in sections) ...[
                  if (section.header(sections).isNotEmpty) ListHeader(section.header(sections)),
                  Padding(
                    padding: const EdgeInsets.symmetric(horizontal: BpmTokens.edge),
                    child: BpmGroup(
                      children: [
                        for (final entry in section.entries)
                          MenuRow(entry: entry, detail: _detailOf(entry), onTap: () => entry.open(_services.navigation)),
                      ],
                    ),
                  ),
                ],
              ],
            ),
          );
        },
      ),
    );
  }
}
