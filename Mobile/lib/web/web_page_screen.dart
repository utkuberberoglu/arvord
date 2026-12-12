import 'dart:async';

import 'package:file_picker/file_picker.dart';
import 'package:flutter/material.dart';
import 'package:flutter/services.dart';
import 'package:webview_flutter/webview_flutter.dart';
import 'package:webview_flutter_android/webview_flutter_android.dart';

import '../api/api_client.dart';
import '../api/file_share.dart';
import '../app_services.dart';
import '../development_certificate.dart';
import '../l10n/strings.dart';
import '../shell/navigation.dart';
import '../ui/ui.dart';
import 'bridge.dart';
import 'web_strings.dart';

/// A process page - a form (a task or a start), a report or a data list - in a WebView inside a native screen
/// (user decision 2026-10-28: only process pages are web). The native top bar and action bar are the app's; the page
/// gives its title and actions through the bridge, takes its access token from the app, and says how the action went.
class WebPageScreen extends StatefulWidget {
  const WebPageScreen({super.key, required this.page, this.title, this.subtitle, this.isDataList = false});

  final Uri page;
  final String? title;
  final String? subtitle;
  final bool isDataList;

  @override
  State<WebPageScreen> createState() => _WebPageScreenState();
}

enum _Load { loading, ready, failed, tooNew }

class _WebPageScreenState extends State<WebPageScreen> {
  late final WebViewController _web;
  late AppServices _services;
  _Load _load = _Load.loading;
  String? _title;
  List<({String id, String name})> _actions = [];
  String? _tapped;
  bool _busy = false;
  bool _started = false;

  bool get _isStart => widget.page.queryParameters.containsKey('template');

  @override
  void didChangeDependencies() {
    super.didChangeDependencies();
    if (_started) return;
    _started = true;
    _services = AppServices.of(context);
    _web = WebViewController()
      ..setJavaScriptMode(JavaScriptMode.unrestricted)
      ..setBackgroundColor(BpmTokens.surface)
      ..addJavaScriptChannel(Bridge.channel, onMessageReceived: (message) => unawaited(_receive(message.message)))
      ..setNavigationDelegate(
        NavigationDelegate(
          onNavigationRequest: _allow,
          onPageFinished: (_) {
            if (mounted && _load == _Load.loading) setState(() => _load = _Load.ready);
          },
          onWebResourceError: (error) {
            if (error.isForMainFrame ?? true) setState(() => _load = _Load.failed);
          },
          onHttpError: (error) {
            if (error.request?.uri == widget.page) setState(() => _load = _Load.failed);
          },
          onSslAuthError: DevelopmentCertificate.answer,
        ),
      )
      ..setOnJavaScriptAlertDialog((request) => _alert(request.message))
      ..setOnJavaScriptConfirmDialog((request) => _confirm(request.message));
    unawaited(_web.getUserAgent().then((agent) => _web.setUserAgent('${agent ?? ''} Arvord-App')));
    final platform = _web.platform;
    if (platform is AndroidWebViewController) {
      unawaited(platform.setOnShowFileSelector(_chooseFiles));
    }
    unawaited(_web.loadRequest(widget.page));
  }

  // The page itself stays here; any other address is the app's to open (the page hands its links over already).
  NavigationDecision _allow(NavigationRequest request) {
    final address = Uri.parse(request.url);
    if (address == widget.page || (!request.isMainFrame)) return NavigationDecision.navigate;
    if (_services.company.owns(address) && (address.path == '/task.html' || address.path == '/data.html') && _load == _Load.loading) {
      return NavigationDecision.navigate;
    }
    unawaited(_services.navigation.openUrl(address));
    return NavigationDecision.prevent;
  }

  Future<void> _receive(String text) async {
    final message = Bridge.read(text);
    if (message == null || !mounted) return;
    // Only the company's own page gets anything back.
    final current = await _web.currentUrl();
    if (current == null || !_services.company.owns(Uri.parse(current))) return;
    if (message.version != Bridge.version) {
      setState(() => _load = _Load.tooNew);
      return;
    }
    switch (message.type) {
      case 'token':
        final token = await _services.session.tokenForPage();
        await _send({'type': 'token', 'accessToken': token?.token, 'userId': token?.userId, 'expiresIn': token?.expiresIn ?? 0});
      case 'page':
        setState(() => _title = message.text('title'));
      case 'actions':
        final list = (message.data['actions'] as List? ?? const [])
            .whereType<Map<String, dynamic>>()
            .map((a) => (id: '${a['id']}', name: '${a['name']}'))
            .toList();
        setState(() => _actions = list);
      case 'busy':
        setState(() => _busy = message.flag('busy'));
      case 'started':
        _done(started: true, instanceId: message.text('instanceId'), status: message.text('status'));
      case 'acted':
        _done(started: false, instanceId: message.text('instanceId'), status: message.text('status'));
      case 'failed':
        await HapticFeedback.heavyImpact();
        if (message.flag('conflict') && mounted) await _conflict(message.text('message'));
      case 'download':
        await _download(message);
      case 'open':
        await _services.navigation.openUrl(Uri.parse(message.text('url')));
      case 'signedOut':
        // The page lost its session: one refresh; when that fails the session has ended and the app signs in again.
        if (await _services.session.refresh()) await _web.reload();
    }
  }

  Future<void> _send(Map<String, Object?> message) => _web.runJavaScript(Bridge.toPage(message));

  void _act(String id) {
    _tapped = _actions.where((a) => a.id == id).firstOrNull?.name;
    unawaited(_send({'type': 'act', 'id': id}));
  }

  void _done({required bool started, required String instanceId, required String status}) {
    unawaited(HapticFeedback.mediumImpact());
    Navigator.of(context).pushReplacement(
      MaterialPageRoute(
        builder: (_) => _DoneScreen(
          headline: started ? W.started(_title ?? widget.title ?? '') : W.sent(_tapped ?? ''),
          line: status == 'Completed' ? W.completed : W.running,
          instanceId: instanceId,
        ),
      ),
    );
  }

  Future<void> _conflict(String message) async {
    await showModalBottomSheet<void>(
      context: context,
      builder: (sheet) => SafeArea(
        child: Padding(
          padding: const EdgeInsets.fromLTRB(BpmTokens.edge, 0, BpmTokens.edge, BpmTokens.edge),
          child: Column(
            mainAxisSize: MainAxisSize.min,
            crossAxisAlignment: CrossAxisAlignment.stretch,
            children: [
              Text(W.someoneElse, style: Theme.of(sheet).textTheme.headlineSmall),
              const SizedBox(height: BpmTokens.sm),
              Text(message, style: Theme.of(sheet).textTheme.bodyMedium),
              const SizedBox(height: BpmTokens.lg),
              FilledButton(onPressed: () => Navigator.of(sheet).pop(), child: const Text(S.close)),
            ],
          ),
        ),
      ),
    );
    if (mounted) Navigator.of(context).pop();
  }

  // A report's file or anything the page downloads: fetched with the app's token, then the phone's share sheet.
  Future<void> _download(BridgeMessage message) async {
    showSnack(context, W.preparing);
    try {
      final path = Uri.parse(message.text('path'));
      await shareDownload(
        _services.api,
        _services.company.serverUrl.replace(path: path.path, query: path.query),
        method: message.text('method').isEmpty ? 'GET' : message.text('method'),
        body: message.data['body'],
      );
      if (mounted) ScaffoldMessenger.of(context).hideCurrentSnackBar();
    } on ApiException catch (e) {
      if (mounted) showSnack(context, e.isOffline ? W.fileFailed : e.message, tone: Tone.danger);
    }
  }

  // Android: a file input asks the app (iOS shows its own camera / photos / files menu).
  Future<List<String>> _chooseFiles(FileSelectorParams params) async {
    final picked = params.mode == FileSelectorMode.openMultiple ? await FilePicker.pickFiles() : [?await FilePicker.pickFile()];
    return picked.where((f) => f.path != null).map((f) => Uri.file(f.path!).toString()).toList();
  }

  Future<void> _alert(String message) async {
    await showDialog<void>(
      context: context,
      builder: (dialog) => AlertDialog(
        content: Text(message),
        actions: [FilledButton(onPressed: () => Navigator.of(dialog).pop(), child: const Text('OK'))],
      ),
    );
  }

  Future<bool> _confirm(String message) async =>
      await showDialog<bool>(
        context: context,
        builder: (dialog) => AlertDialog(
          content: Text(message),
          actions: [
            OutlinedButton(onPressed: () => Navigator.of(dialog).pop(false), child: const Text(S.cancel)),
            FilledButton(onPressed: () => Navigator.of(dialog).pop(true), child: const Text('OK')),
          ],
        ),
      ) ??
      false;

  @override
  Widget build(BuildContext context) {
    final title = _title ?? widget.title ?? '';
    return PopScope(
      canPop: false,
      onPopInvokedWithResult: (didPop, _) async {
        if (didPop) return;
        if (await _web.canGoBack()) {
          await _web.goBack();
        } else if (context.mounted) {
          Navigator.of(context).pop();
        }
      },
      child: Scaffold(
        appBar: PushedBar(
          title: title,
          subtitle: widget.subtitle ?? (_isStart ? W.newProcess : null),
          actions: [
            if (widget.isDataList) IconButton(tooltip: W.refresh, onPressed: () => _web.reload(), icon: const Icon(Icons.refresh_rounded)),
          ],
        ),
        body: switch (_load) {
          _Load.failed => ErrorState(
            S.couldNotOpen,
            onRetry: () {
              setState(() => _load = _Load.loading);
              unawaited(_web.loadRequest(widget.page));
            },
          ),
          _Load.tooNew => ErrorState(W.needsNewerApp, onRetry: () => _services.navigation.openUrl(widget.page)),
          _ => Stack(
            children: [
              WebViewWidget(controller: _web),
              if (_load == _Load.loading) const ColoredBox(color: BpmTokens.surface, child: SkeletonList(cards: 3)),
            ],
          ),
        },
        bottomNavigationBar: _load == _Load.ready && _actions.isNotEmpty
            ? ActionBar(
                actions: [
                  for (var i = 0; i < _actions.length; i++)
                    BarAction(_actions[i].name, () => _act(_actions[i].id), primary: i == 0, busy: _busy && _tapped == _actions[i].name),
                ],
              )
            : null,
      ),
    );
  }
}

/// After an action or a start: what happened, and where to go next.
class _DoneScreen extends StatelessWidget {
  const _DoneScreen({required this.headline, required this.line, required this.instanceId});
  final String headline;
  final String line;
  final String instanceId;

  @override
  Widget build(BuildContext context) {
    final services = AppServices.of(context);
    final text = Theme.of(context).textTheme;
    final success = BpmTokens.tones[Tone.success]!;
    return Scaffold(
      appBar: const PushedBar(title: ''),
      body: Center(
        child: Padding(
          padding: const EdgeInsets.all(BpmTokens.xl),
          child: Column(
            mainAxisSize: MainAxisSize.min,
            children: [
              Container(
                width: 72,
                height: 72,
                decoration: BoxDecoration(color: success.fill, shape: BoxShape.circle),
                child: Icon(Icons.check_rounded, size: 40, color: success.ink),
              ),
              const SizedBox(height: BpmTokens.lg),
              Text(headline, textAlign: TextAlign.center, style: text.headlineMedium),
              const SizedBox(height: BpmTokens.sm),
              Text(line, textAlign: TextAlign.center, style: text.bodyMedium),
            ],
          ),
        ),
      ),
      bottomNavigationBar: ActionBar(
        actions: [
          BarAction(W.viewFlow, () {
            Navigator.of(context).pop();
            services.navigation.openFlow(instanceId: instanceId);
          }),
          BarAction(W.backHome, () {
            Navigator.of(context).popUntil((route) => route.isFirst);
            services.navigation.tab.value = AppTab.home;
          }, primary: true),
        ],
      ),
    );
  }
}
