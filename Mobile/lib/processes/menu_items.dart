import 'package:flutter/material.dart';

import '../api/models.g.dart';
import '../shell/navigation.dart';
import '../ui/ui.dart';
import 'processes_strings.dart';

enum MenuKind { process, report, dataList }

/// One thing the menu opens (GET api/Me): a process, a report or a data list, and where it goes.
class MenuEntry {
  const MenuEntry(this.kind, this.id, this.name, {this.canStart = false});

  final MenuKind kind;
  final String id;
  final String name;
  final bool canStart;

  IconData get icon => switch (kind) {
    MenuKind.process => EntityIcons.process,
    MenuKind.report => EntityIcons.report,
    MenuKind.dataList => EntityIcons.dataList,
  };

  String get kindWord => switch (kind) {
    MenuKind.process => P.process,
    MenuKind.report => P.report,
    MenuKind.dataList => P.dataList,
  };

  /// As the web menu opens it (app-sidebar.ts): a process its page; a report the page that runs it when the person may
  /// start it (otherwise its process page - an administrator's view); a data list its list.
  void open(Navigation navigation) {
    switch (kind) {
      case MenuKind.process:
        navigation.openProcess(id, name: name);
      case MenuKind.report:
        if (canStart) {
          navigation.openStart(id, title: name);
        } else {
          navigation.openProcess(id, name: name);
        }
      case MenuKind.dataList:
        navigation.openDataList(id, title: name);
    }
  }
}

/// A menu group with what is in it, in the web menu's order: each group (MeDto.groups) with its processes, then its
/// lists; then what has no group (name ''). Empty groups are left out.
class MenuSection {
  const MenuSection(this.name, this.entries);

  final String name;
  final List<MenuEntry> entries;

  /// [startable]: only the processes the person can start - no reports, no lists (Start new process).
  static List<MenuSection> of(MeDto me, {bool startable = false}) {
    final known = {for (final group in me.groups) group.id};
    String? groupOf(String? id) => known.contains(id) ? id : null;
    List<MenuEntry> inGroup(String? groupId) => [
      for (final p in me.processes)
        if (groupOf(p.groupId) == groupId && (!startable || (p.canStart && !p.isReport)))
          MenuEntry(p.isReport ? MenuKind.report : MenuKind.process, p.id, p.name, canStart: p.canStart),
      if (!startable)
        for (final list in me.lists)
          if (groupOf(list.groupId) == groupId) MenuEntry(MenuKind.dataList, list.id, list.title),
    ];
    return [
      for (final group in me.groups) MenuSection(group.name, inGroup(group.id)),
      MenuSection('', inGroup(null)),
    ].where((s) => s.entries.isNotEmpty).toList();
  }

  /// The header above it: the group's name; the ungrouped ones say "Other" only when groups are above them.
  String header(List<MenuSection> all) => name.isNotEmpty ? name : (all.length > 1 ? P.other : '');
}

/// A menu row: the thing's square and its name (wraps to two lines); on the Processes tab [withKind] adds a line under
/// the name - [detail] (a process's records), else its kind - and a chevron (Start new process has neither: everything
/// in it is a process to start).
class MenuRow extends StatelessWidget {
  const MenuRow({super.key, required this.entry, required this.onTap, this.withKind = true, this.detail, this.inset = BpmTokens.md});

  final MenuEntry entry;
  final VoidCallback onTap;
  final bool withKind;
  final String? detail;

  /// From the edge of what holds it: a card's 12, a sheet's 16.
  final double inset;

  @override
  Widget build(BuildContext context) {
    final text = Theme.of(context).textTheme;
    return MergeSemantics(
      child: InkWell(
        onTap: onTap,
        child: ConstrainedBox(
          constraints: const BoxConstraints(minHeight: BpmTokens.touch + BpmTokens.sm),
          child: Padding(
            padding: EdgeInsets.symmetric(horizontal: inset, vertical: BpmTokens.sm),
            child: Row(
              children: [
                EntityAvatar(icon: entry.icon),
                const SizedBox(width: BpmTokens.md),
                Expanded(
                  child: Column(
                    crossAxisAlignment: CrossAxisAlignment.start,
                    children: [
                      Text(entry.name, maxLines: 2, overflow: TextOverflow.ellipsis, style: text.titleSmall),
                      if (withKind) Text(detail ?? entry.kindWord, style: text.bodySmall),
                    ],
                  ),
                ),
                if (withKind) const Icon(Icons.chevron_right_rounded, color: BpmTokens.textMuted),
              ],
            ),
          ),
        ),
      ),
    );
  }
}
