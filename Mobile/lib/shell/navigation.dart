import 'package:flutter/material.dart';
import 'package:url_launcher/url_launcher.dart';
import 'package:webview_flutter/webview_flutter.dart';

import '../api/api_client.dart';
import '../chat/conversation_screen.dart';
import '../company.dart';
import '../flow/flow_screen.dart';
import '../meetings/meeting_screen.dart';
import '../notifications/notifications_screen.dart';
import '../processes/process_screen.dart';
import '../tickets/board_screen.dart';
import '../tickets/project_screen.dart';
import '../tickets/ticket_create_screen.dart';
import '../tickets/ticket_screen.dart';
import '../web/web_page_screen.dart';

/// The tabs, in order.
enum AppTab { home, processes, projects, chat }

/// Where things open - the one place for it: a tapped push, a link inside a web page, a row on a screen. Each tab has
/// its own stack; a meeting opens over everything. A link to the company's own pages opens the matching native screen
/// (the flow, a conversation, a ticket, a project's tickets or board, a meeting) or a process page in a new web screen;
/// anything else goes to the phone's browser. What opens a screen is done when the person leaves it.
class Navigation {
  Navigation(this.company);

  final Company company;
  final rootKey = GlobalKey<NavigatorState>();
  final tabKeys = {for (final tab in AppTab.values) tab: GlobalKey<NavigatorState>()};
  final tab = ValueNotifier<AppTab>(AppTab.home);

  Future<T?> push<T>(Widget screen, {AppTab? onTab}) {
    if (onTab != null) tab.value = onTab;
    final navigator = tabKeys[tab.value]!.currentState ?? rootKey.currentState!;
    return navigator.push<T>(MaterialPageRoute(builder: (_) => screen));
  }

  /// Over the tabs (a meeting, the image viewer): the root navigator.
  Future<T?> pushOver<T>(Widget screen) => rootKey.currentState!.push<T>(MaterialPageRoute(fullscreenDialog: true, builder: (_) => screen));

  void openTask(String stepId, {AppTab? onTab}) =>
      push<void>(WebPageScreen(page: company.page('task.html?step=${Uri.encodeQueryComponent(stepId)}')), onTab: onTab);

  /// A process's start form, or a report (the same page; the server says which); with [ticketKey], the process starts
  /// from that ticket. Done when the page is left.
  Future<void> openStart(String templateId, {String? title, String? ticketKey}) => push<void>(
    WebPageScreen(
      page: company.page(
        'task.html?template=${Uri.encodeQueryComponent(templateId)}'
        '${ticketKey == null ? '' : '&ticket=${Uri.encodeQueryComponent(ticketKey)}'}',
      ),
      title: title,
    ),
  );

  void openDataList(String listId, {String? title}) =>
      push<void>(WebPageScreen(page: company.page('data.html?list=${Uri.encodeQueryComponent(listId)}'), title: title, isDataList: true));

  void openFlow({String? instanceId, int? number, AppTab? onTab}) => push<void>(
    FlowScreen(instanceId: instanceId, number: number),
    onTab: onTab,
  );

  void openProcess(String templateId, {String? name}) => push<void>(ProcessScreen(templateId: templateId, name: name));

  void openConversation(String channelId, {int? around, String? messageId, String? threadId}) => push<void>(
    ConversationScreen(channelId: channelId, around: around, messageId: messageId, threadId: threadId),
    onTab: AppTab.chat,
  );

  Future<void> openTicket(String ticketKey, {String? commentId, AppTab? onTab}) => push<void>(
    TicketScreen(ticketKey: ticketKey, commentId: commentId),
    onTab: onTab,
  );

  /// A project's tickets (its code, current or former).
  Future<void> openProject(String code, {String? name}) => push<void>(ProjectScreen(code: code, name: name));

  Future<void> openBoard(String code, {String? name}) => push<void>(BoardScreen(code: code, name: name));

  /// A new ticket in a project; its key once created (null: left without one).
  Future<String?> openNewTicket(String code) => push<String>(TicketCreateScreen(code: code));

  void openMeeting(String meetingId) => pushOver<void>(MeetingScreen(meetingId: meetingId));

  /// Notifications (user decision 2026-10-29: from Me, under the avatar - not a tab): on the tab in front.
  void openNotifications() => push<void>(const NotificationsScreen());

  /// A tapped push notification (its data as the server's PushNotes wrote it).
  Future<void> openPush(Map<String, String> data, ApiClient api) async {
    switch (data['kind']) {
      case 'message':
        if (data['channelId'] != null) openConversation(data['channelId']!, messageId: data['messageId']);
      case 'task':
        if (data['stepId'] != null) openTask(data['stepId']!, onTab: AppTab.home);
      case 'ticket':
        try {
          final notice = await api.getObject('Notifications/Ticket/${data['ticketId']}');
          openTicket(notice['ticketKey'] as String, commentId: notice['commentId'] as String?, onTab: AppTab.home);
        } on ApiException {
          openNotifications();
        }
    }
  }

  /// A link: one of the company's pages as its native screen, otherwise the browser.
  Future<void> openUrl(Uri url) async {
    if (!company.owns(url)) {
      await launchUrl(url, mode: LaunchMode.externalApplication);
      return;
    }
    final q = url.queryParameters;
    switch (url.path) {
      case '/task.html':
      case '/data.html':
        push<void>(WebPageScreen(page: url, isDataList: url.path == '/data.html'));
      case '/instance.html':
        openFlow(instanceId: q['id'], number: int.tryParse(q['no'] ?? ''));
      case '/process.html' when q['id'] != null:
        openProcess(q['id']!);
      case '/chat.html' when q['channel'] != null:
        openConversation(q['channel']!, around: int.tryParse(q['around'] ?? ''), threadId: q['thread']);
      case '/ticket.html' when q['key'] != null:
        await openTicket(q['key']!, commentId: url.fragment.startsWith('comment-') ? url.fragment.substring(8) : null);
      case '/projects.html':
        tab.value = AppTab.projects;
      case '/tickets.html' when q['project'] != null:
        await openProject(q['project']!);
      case '/board.html' when q['project'] != null:
        await openBoard(q['project']!);
      case '/meeting.html' when q['id'] != null:
        openMeeting(q['id']!);
      default:
        // Pages the app does not have (designers, administration): the web app in the browser.
        await launchUrl(url, mode: LaunchMode.externalApplication);
    }
  }

  /// After signing out: every tab back to its root, the web pages' cookies and storage gone.
  Future<void> forgetPages() async {
    for (final key in tabKeys.values) {
      key.currentState?.popUntil((route) => route.isFirst);
    }
    tab.value = AppTab.home;
    await WebViewCookieManager().clearCookies();
  }
}
