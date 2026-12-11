import 'package:flutter/material.dart';

import '../app_services.dart';
import '../processes/menu_items.dart';
import '../processes/processes_strings.dart';
import '../ui/ui.dart';
import 'home_strings.dart';

/// Start new process (EXPERIENCE.md §5): a tall sheet with the processes the person can start right now - the menu's
/// own list (GET api/Me), so reports and data lists are not here - grouped by menu group, narrowed as they type. A row
/// opens the start form.
Future<void> showStartSheet(BuildContext context) => showModalBottomSheet<void>(
  context: context,
  isScrollControlled: true,
  useSafeArea: true,
  builder: (_) => const FractionallySizedBox(heightFactor: 0.9, child: _StartSheet()),
);

class _StartSheet extends StatefulWidget {
  const _StartSheet();

  @override
  State<_StartSheet> createState() => _StartSheetState();
}

class _StartSheetState extends State<_StartSheet> {
  String _words = '';

  bool _matches(MenuEntry entry) {
    final name = entry.name.toLowerCase();
    return _words.toLowerCase().split(RegExp(r'\s+')).where((w) => w.isNotEmpty).every(name.contains);
  }

  @override
  Widget build(BuildContext context) {
    final services = AppServices.of(context);
    final me = services.me.me;
    final all = me == null ? const <MenuSection>[] : MenuSection.of(me, startable: true);
    final sections = [
      for (final section in all) MenuSection(section.header(all), section.entries.where(_matches).toList()),
    ].where((s) => s.entries.isNotEmpty).toList();
    return Padding(
      padding: EdgeInsets.only(bottom: MediaQuery.viewInsetsOf(context).bottom),
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.stretch,
        children: [
          Padding(
            padding: const EdgeInsets.symmetric(horizontal: BpmTokens.edge),
            child: Text(H.startNew, style: Theme.of(context).textTheme.headlineSmall),
          ),
          Padding(
            padding: const EdgeInsets.fromLTRB(BpmTokens.edge, BpmTokens.sm, BpmTokens.edge, BpmTokens.xs),
            child: SearchField(hint: P.findProcess, onChanged: (words) => setState(() => _words = words.trim())),
          ),
          Expanded(
            child: ListView(
              padding: const EdgeInsets.only(bottom: BpmTokens.xl),
              children: [
                if (sections.isEmpty) EmptyState(_words.isEmpty ? P.nothingHere : P.noMatch(_words)),
                for (final section in sections) ...[
                  if (section.name.isNotEmpty) ListHeader(section.name),
                  for (final entry in section.entries)
                    MenuRow(
                      entry: entry,
                      withKind: false,
                      inset: BpmTokens.edge,
                      onTap: () {
                        Navigator.of(context).pop();
                        services.navigation.openStart(entry.id, title: entry.name);
                      },
                    ),
                ],
              ],
            ),
          ),
        ],
      ),
    );
  }
}
