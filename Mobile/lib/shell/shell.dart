import 'dart:async';

import 'package:flutter/material.dart';
import 'package:flutter/services.dart';

import '../app_services.dart';
import '../chat/chat_hub.dart';
import '../chat/chat_list_screen.dart';
import '../home/home_screen.dart';
import '../l10n/strings.dart';
import '../processes/processes_screen.dart';
import '../tickets/projects_screen.dart';
import '../tickets/tickets_strings.dart';
import '../ui/ui.dart';
import 'navigation.dart';

/// The signed-in app: the tabs Home · Processes · Projects · Chat, each with its own stack; tapping the selected tab again goes back to
/// its root. From 600 dp the tabs are a rail on the left. Notifications are under the avatar at the top right (user
/// decision 2026-10-29); the only number on a tab is Chat's new messages (Badges); a push while the app is in front shows
/// as a banner.
class Shell extends StatefulWidget {
  const Shell({super.key});

  @override
  State<Shell> createState() => _ShellState();
}

class _ShellState extends State<Shell> {
  late AppServices _services;
  StreamSubscription<Map<String, String>>? _taps;
  StreamSubscription<Map<String, String>>? _inFront;
  bool _wired = false;

  @override
  void didChangeDependencies() {
    super.didChangeDependencies();
    if (_wired) return;
    _wired = true;
    _services = AppServices.of(context);
    _taps = _services.push.taps.listen((data) => unawaited(_services.navigation.openPush(data, _services.api)));
    _inFront = _services.push.inFront.listen(_banner);
    // Opening Chat takes its number away.
    _services.navigation.tab.addListener(_tabChanged);
    _tabChanged();
    // The notification that opened the app: once the tabs are drawn.
    final opened = _services.push.takePendingTap();
    if (opened != null) {
      WidgetsBinding.instance.addPostFrameCallback((_) => unawaited(_services.navigation.openPush(opened, _services.api)));
    }
  }

  void _tabChanged() => _services.badges.chatOpen(_services.navigation.tab.value == AppTab.chat);

  @override
  void dispose() {
    _services.navigation.tab.removeListener(_tabChanged);
    unawaited(_taps?.cancel());
    unawaited(_inFront?.cancel());
    super.dispose();
  }

  // A push while the app is open: its text in a light banner; a tap opens it.
  Future<void> _banner(Map<String, String> data) async {
    _services.badges.refreshSoon();
    // The conversation is open on Chat: the message is already there.
    if (data['kind'] == 'message' &&
        _services.navigation.tab.value == AppTab.chat &&
        data['channelId'] == ChatHub.of(context).onScreen.value) {
      return;
    }
    try {
      final text = await _services.api.getObject('Me/PushText', {'kind': data['kind'], 'id': data['id']});
      if (!mounted || text['isOpen'] == false) return;
      showSnack(
        context,
        '${text['title']}: ${text['body']}',
        action: 'Open',
        onAction: () => unawaited(_services.navigation.openPush(data, _services.api)),
      );
    } catch (_) {
      // nothing to show
    }
  }

  @override
  Widget build(BuildContext context) {
    final navigation = _services.navigation;
    return ListenableBuilder(
      listenable: Listenable.merge([_services.badges, navigation.tab]),
      builder: (context, _) {
        const tabs = AppTab.values;
        final current = navigation.tab.value;
        final wide = MediaQuery.sizeOf(context).width >= BpmTokens.twoPaneWidth;

        final stacks = IndexedStack(
          index: tabs.indexOf(current),
          children: [for (final tab in tabs) _TabStack(navigatorKey: navigation.tabKeys[tab]!, root: _root(tab))],
        );
        void select(int index) {
          final tab = tabs[index];
          if (tab == current) {
            navigation.tabKeys[tab]!.currentState?.popUntil((route) => route.isFirst);
          } else {
            navigation.tab.value = tab;
          }
        }

        final destinations = [
          for (final tab in tabs)
            (icon: _icon(tab), selected: _iconSelected(tab), color: _color(tab), label: _label(tab), count: tab == AppTab.chat ? _services.badges.chatNew : 0),
        ];
        return PopScope(
          // Android back: the open tab's stack first (its screen may keep it: a web page goes back in its own history);
          // at the tab's root the app goes to the background as usual.
          canPop: false,
          onPopInvokedWithResult: (didPop, _) async {
            if (didPop) return;
            final stack = navigation.tabKeys[current]!.currentState;
            if (stack != null && stack.canPop()) {
              await stack.maybePop();
            } else {
              await SystemNavigator.pop();
            }
          },
          child: wide
              ? Scaffold(
                  body: Row(
                    children: [
                      NavigationRail(
                        selectedIndex: tabs.indexOf(current),
                        onDestinationSelected: select,
                        labelType: NavigationRailLabelType.all,
                        destinations: [
                          for (final d in destinations)
                            NavigationRailDestination(
                              icon: _withBadge(Icon(d.icon, color: d.color), d.count),
                              selectedIcon: _withBadge(Icon(d.selected, color: d.color), d.count),
                              label: Text(d.label),
                            ),
                        ],
                      ),
                      const VerticalDivider(width: 1),
                      Expanded(child: stacks),
                    ],
                  ),
                )
              : Scaffold(
                  body: stacks,
                  bottomNavigationBar: Frosted(
                    top: false,
                    child: NavigationBar(
                      backgroundColor: Colors.transparent,
                      selectedIndex: tabs.indexOf(current),
                      onDestinationSelected: select,
                      destinations: [
                        for (final d in destinations)
                          NavigationDestination(
                            icon: _withBadge(Icon(d.icon, color: d.color), d.count),
                            selectedIcon: _withBadge(Icon(d.selected, color: d.color), d.count),
                            label: d.label,
                          ),
                      ],
                    ),
                  ),
                ),
        );
      },
    );
  }

  Widget _root(AppTab tab) => switch (tab) {
    AppTab.home => const HomeScreen(),
    AppTab.processes => const ProcessesScreen(),
    AppTab.projects => const ProjectsScreen(),
    AppTab.chat => const ChatListScreen(),
  };

  static IconData _icon(AppTab tab) => switch (tab) {
    AppTab.home => Icons.home_outlined,
    AppTab.processes => Icons.folder_outlined,
    AppTab.projects => Icons.view_kanban_outlined,
    AppTab.chat => Icons.chat_bubble_outline_rounded,
  };

  // Each tab's icon in a colour of its own, as the web menu's (the redesign of 2026-10-29); the chosen tab is the one on
  // the light brand pill with its word bold.
  static Color _color(AppTab tab) => switch (tab) {
    AppTab.home => BpmTokens.tabHome,
    AppTab.processes => BpmTokens.tabProcesses,
    AppTab.projects => BpmTokens.tabProjects,
    AppTab.chat => BpmTokens.tabChat,
  };

  static IconData _iconSelected(AppTab tab) => switch (tab) {
    AppTab.home => Icons.home_rounded,
    AppTab.processes => Icons.folder_rounded,
    AppTab.projects => Icons.view_kanban_rounded,
    AppTab.chat => Icons.chat_bubble_rounded,
  };

  static String _label(AppTab tab) => switch (tab) {
    AppTab.home => S.home,
    AppTab.processes => S.processes,
    AppTab.projects => Tk.projects,
    AppTab.chat => S.chat,
  };

  static Widget _withBadge(Widget icon, int count) =>
      count <= 0 ? icon : Badge(label: Text(count > 99 ? '99+' : '$count'), backgroundColor: BpmTokens.error, child: icon);
}

/// One tab's own stack of screens.
class _TabStack extends StatelessWidget {
  const _TabStack({required this.navigatorKey, required this.root});
  final GlobalKey<NavigatorState> navigatorKey;
  final Widget root;

  @override
  Widget build(BuildContext context) => Navigator(
    key: navigatorKey,
    onGenerateRoute: (_) => MaterialPageRoute(builder: (_) => root),
  );
}
