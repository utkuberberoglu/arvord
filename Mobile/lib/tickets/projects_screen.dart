import 'package:flutter/material.dart';

import '../api/models.g.dart';
import '../processes/search_screen.dart';
import '../processes/processes_strings.dart';
import '../ui/ui.dart';
import 'tickets_strings.dart';

/// The Projects tab (user decision 2026-10-30: Home · Processes · Projects · Chat): the projects open to the person (GET
/// api/Projects - the web's Projects page), each with its open tickets and how many are theirs; a row opens the
/// project's tickets. Making a project, its settings and the backlog stay on the web.
class ProjectsScreen extends StatefulWidget {
  const ProjectsScreen({super.key});

  @override
  State<ProjectsScreen> createState() => _ProjectsScreenState();
}

class _ProjectsScreenState extends State<ProjectsScreen> with ScreenData<ProjectsScreen, ProjectsDto> {
  @override
  Future<ProjectsDto> fetch() async => ProjectsDto.fromJson(await services.api.getObject('Projects'));

  @override
  Widget build(BuildContext context) {
    return Scaffold(
      appBar: RootBar(
        title: Tk.projects,
        searchLabel: P.searchTitle,
        onSearch: () => Navigator.of(context).push(MaterialPageRoute<void>(builder: (_) => const SearchScreen())),
      ),
      body: loaded(_list),
    );
  }

  Widget _list(ProjectsDto projects) {
    return RefreshIndicator(
      onRefresh: () => reload(loud: true),
      child: ListView(
        physics: const AlwaysScrollableScrollPhysics(),
        padding: const EdgeInsets.fromLTRB(BpmTokens.edge, BpmTokens.lg, BpmTokens.edge, BpmTokens.xl),
        children: [
          if (projects.projects.isEmpty)
            const EmptyState(Tk.noProjects)
          else
            BpmGroup(
              children: [
                for (final p in projects.projects)
                  ProcessRow(
                    icon: EntityIcons.project,
                    title: p.name,
                    meta: [p.code, p.isScrum ? Tk.scrum : Tk.kanban, if (p.leadName.isNotEmpty) Tk.ledBy(p.leadName)].join(' · '),
                    lines: [
                      InfoLine(Tk.projectCounts(p.openCount, p.mineCount)),
                      if (p.categoryName.isNotEmpty) InfoLine(p.categoryName),
                    ],
                    onTap: () async {
                      await services.navigation.openProject(p.code, name: p.name);
                      reloadSoon();
                    },
                  ),
              ],
            ),
        ],
      ),
    );
  }
}
