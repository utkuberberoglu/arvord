import 'dart:async';

import 'package:flutter/material.dart';
import 'package:flutter/services.dart';
import 'package:share_plus/share_plus.dart';
import 'package:url_launcher/url_launcher.dart';

import '../api/api_client.dart';
import '../api/models.g.dart';
import '../app_services.dart';
import '../l10n/strings.dart';
import '../ui/ui.dart';
import 'me_strings.dart';

/// Two-step sign-in (EXPERIENCE.md §13): off - what it is and Set it up; on - how many recovery codes are left, new
/// ones, and turning it off (both with the password). Turning it on or off ends every other session; this phone keeps
/// the new one it is given. Whether the codes and the password are right is the server's.
class TwoStepPage extends StatefulWidget {
  const TwoStepPage({super.key});

  @override
  State<TwoStepPage> createState() => _TwoStepPageState();
}

enum _Doing { nothing, setUp, codes, off }

class _TwoStepPageState extends State<TwoStepPage> {
  late AppServices _services;
  bool _started = false;
  TwoFactorStateDto? _state;
  String? _error;
  final _password = TextEditingController();
  _Doing _doing = _Doing.nothing;
  String? _problem;

  @override
  void didChangeDependencies() {
    super.didChangeDependencies();
    if (_started) return;
    _started = true;
    _services = AppServices.of(context);
    unawaited(_load());
  }

  @override
  void dispose() {
    _password.dispose();
    super.dispose();
  }

  Future<void> _load() async {
    try {
      final state = TwoFactorStateDto.fromJson(await _services.api.getObject('Auth/TwoFactor'));
      if (mounted) {
        setState(() {
          _state = state;
          _error = null;
          _problem = null;
        });
      }
    } on ApiException catch (e) {
      if (mounted) setState(() => _error = e.message);
    }
  }

  void _retry() {
    setState(() => _error = null);
    unawaited(_load());
  }

  /// One request of this page; its refusal is shown above the buttons.
  Future<Object?> _ask(_Doing doing, Future<Object?> Function() send) async {
    setState(() {
      _doing = doing;
      _problem = null;
    });
    try {
      return await send();
    } on ApiException catch (e) {
      if (mounted) setState(() => _problem = e.message);
      return null;
    } finally {
      if (mounted) setState(() => _doing = _Doing.nothing);
    }
  }

  Future<void> _setUp() async {
    final answer = await _ask(_Doing.setUp, () => _services.api.post('Auth/TwoFactor/Setup', const <String, Object?>{}));
    if (answer == null || !mounted) return;
    await Navigator.of(
      context,
    ).push<void>(MaterialPageRoute(builder: (_) => _SetUpPage(setup: TwoFactorSetupDto.fromJson(answer as Map<String, dynamic>))));
    if (mounted) unawaited(_load());
  }

  Future<void> _newCodes() async {
    final answer = await _ask(
      _Doing.codes,
      () => _services.api.post('Auth/TwoFactor/RecoveryCodes', ConfirmPasswordRequest(password: _password.text).toJson()),
    );
    if (answer == null || !mounted) return;
    _password.clear();
    await Navigator.of(context).push<void>(
      MaterialPageRoute(
        builder: (_) => _CodesPage(codes: RecoveryCodesDto.fromJson(answer as Map<String, dynamic>).codes, line: M.codesNew),
      ),
    );
    if (mounted) unawaited(_load());
  }

  Future<void> _turnOff() async {
    if (!await confirmStep(context, title: M.turnOffAsk, line: M.turnOffLine, action: M.turnOff) || !mounted) return;
    final answer = await _ask(
      _Doing.off,
      () => _services.api.post('Auth/TwoFactor/Disable', ConfirmPasswordRequest(password: _password.text).toJson()),
    );
    if (answer == null || !mounted) return;
    await _services.session.renewed(SignInDto.fromJson(answer as Map<String, dynamic>));
    _password.clear();
    if (!mounted) return;
    showSnack(context, M.turnedOff, tone: Tone.success);
    unawaited(_load());
  }

  @override
  Widget build(BuildContext context) {
    final state = _state;
    return Scaffold(
      backgroundColor: BpmTokens.surface,
      appBar: const PushedBar(title: M.twoStep),
      body: _error != null
          ? ErrorState(_error!, onRetry: _retry)
          : state == null
          ? const SkeletonList(cards: 2)
          : ListView(
              padding: const EdgeInsets.fromLTRB(BpmTokens.edge, BpmTokens.md, BpmTokens.edge, BpmTokens.xl),
              children: state.isOn ? _on(state) : _off(),
            ),
    );
  }

  List<Widget> _off() {
    final text = Theme.of(context).textTheme;
    return [
      const Align(
        alignment: Alignment.centerLeft,
        child: StatusPill(label: M.off, tone: Tone.neutral),
      ),
      const SizedBox(height: BpmTokens.md),
      Text(M.twoStepOffLead, style: text.bodyMedium),
      if (_problem != null) ErrorBanner(_problem!),
      const SizedBox(height: BpmTokens.xl),
      FilledButton(
        onPressed: _doing == _Doing.nothing ? _setUp : null,
        child: _doing == _Doing.setUp ? const BpmSpinner(light: true) : const Text(M.setUp),
      ),
    ];
  }

  List<Widget> _on(TwoFactorStateDto state) {
    final text = Theme.of(context).textTheme;
    final idle = _doing == _Doing.nothing;
    return [
      const Align(
        alignment: Alignment.centerLeft,
        child: StatusPill(label: M.on, tone: Tone.success),
      ),
      const SizedBox(height: BpmTokens.md),
      Text(M.twoStepOn(state.recoveryCodesLeft), style: text.bodyMedium),
      const SizedBox(height: BpmTokens.xs),
      Text(M.changeNeedsPassword, style: text.bodySmall),
      const FieldLabel(M.yourPassword),
      PasswordField(controller: _password, enabled: idle, autofillHints: const [AutofillHints.password]),
      if (_problem != null) ErrorBanner(_problem!),
      const SizedBox(height: BpmTokens.xl),
      OutlinedButton(
        onPressed: idle ? _newCodes : null,
        child: _doing == _Doing.codes ? const BpmSpinner() : const Text(M.newRecoveryCodes),
      ),
      const SizedBox(height: BpmTokens.md),
      OutlinedButton(
        onPressed: idle ? _turnOff : null,
        style: OutlinedButton.styleFrom(
          foregroundColor: BpmTokens.errorInk,
          side: const BorderSide(color: BpmTokens.error),
        ),
        child: _doing == _Doing.off ? const BpmSpinner() : const Text(M.turnOff),
      ),
    ];
  }
}

/// Setting it up on this phone: Open in authenticator (the otpauth:// link adds the account to the app here) or the key
/// to type, then the code the app shows and the password. The QR image the web shows is left out: scanning one's own
/// screen is not possible, and another device can take the key.
class _SetUpPage extends StatefulWidget {
  const _SetUpPage({required this.setup});
  final TwoFactorSetupDto setup;

  @override
  State<_SetUpPage> createState() => _SetUpPageState();
}

class _SetUpPageState extends State<_SetUpPage> {
  final _code = TextEditingController();
  final _password = TextEditingController();
  bool _busy = false;
  String? _problem;

  @override
  void dispose() {
    _code.dispose();
    _password.dispose();
    super.dispose();
  }

  // The key in groups of four, as people type it.
  String get _groupedKey => [
    for (var i = 0; i < widget.setup.key.length; i += 4) widget.setup.key.substring(i, (i + 4).clamp(0, widget.setup.key.length)),
  ].join(' ');

  Future<void> _openApp() async {
    final link = Uri.tryParse(widget.setup.appLink);
    var opened = false;
    try {
      opened = link != null && await launchUrl(link, mode: LaunchMode.externalApplication);
    } on PlatformException {
      opened = false;
    }
    if (!opened && mounted) showSnack(context, M.noAuthenticator, tone: Tone.attention);
  }

  void _copyKey() {
    unawaited(Clipboard.setData(ClipboardData(text: widget.setup.key)));
    showSnack(context, S.copied, tone: Tone.success);
  }

  Future<void> _turnOn() async {
    final services = AppServices.of(context);
    setState(() {
      _busy = true;
      _problem = null;
    });
    try {
      final answer = RecoveryCodesDto.fromJson(
        (await services.api.post(
              'Auth/TwoFactor/Enable',
              EnableTwoFactorRequest(key: widget.setup.key, code: _code.text.trim(), password: _password.text).toJson(),
            ))!
            as Map<String, dynamic>,
      );
      final session = answer.session;
      if (session != null) await services.session.renewed(session);
      if (!mounted) return;
      await Navigator.of(context).pushReplacement(
        MaterialPageRoute<void>(
          builder: (_) => _CodesPage(codes: answer.codes, line: M.codesTurnedOn),
        ),
      );
    } on ApiException catch (e) {
      await HapticFeedback.heavyImpact();
      if (mounted) setState(() => _problem = e.message);
    } finally {
      if (mounted) setState(() => _busy = false);
    }
  }

  @override
  Widget build(BuildContext context) {
    final text = Theme.of(context).textTheme;
    return Scaffold(
      backgroundColor: BpmTokens.surface,
      appBar: const PushedBar(title: M.setUpTitle),
      body: ListView(
        padding: const EdgeInsets.fromLTRB(BpmTokens.edge, BpmTokens.md, BpmTokens.edge, BpmTokens.xl),
        children: [
          Text(M.stepApp, style: text.titleMedium),
          const SizedBox(height: BpmTokens.xs),
          Text(M.stepAppLine, style: text.bodyMedium),
          const SizedBox(height: BpmTokens.md),
          FilledButton.icon(
            onPressed: _busy ? null : _openApp,
            icon: const Icon(Icons.open_in_new_rounded),
            label: const Text(M.openInAuthenticator),
          ),
          const SizedBox(height: BpmTokens.lg),
          Text(M.orTypeKey, style: text.bodySmall),
          const SizedBox(height: BpmTokens.xs),
          Row(
            children: [
              Expanded(child: SelectableText(_groupedKey, style: text.titleMedium)),
              IconButton(tooltip: M.copyKey, onPressed: _copyKey, icon: const Icon(Icons.copy_rounded)),
            ],
          ),
          const SizedBox(height: BpmTokens.xl),
          Text(M.stepCode, style: text.titleMedium),
          AutofillGroup(
            child: Column(
              crossAxisAlignment: CrossAxisAlignment.stretch,
              children: [
                const FieldLabel(M.codeFromApp),
                TextField(
                  controller: _code,
                  enabled: !_busy,
                  keyboardType: TextInputType.number,
                  autofillHints: const [AutofillHints.oneTimeCode],
                  textInputAction: TextInputAction.next,
                  inputFormatters: [FilteringTextInputFormatter.digitsOnly, LengthLimitingTextInputFormatter(6)],
                  style: text.headlineLarge,
                ),
                const FieldLabel(M.yourPassword),
                PasswordField(controller: _password, enabled: !_busy, last: true, onSubmitted: _turnOn),
              ],
            ),
          ),
          if (_problem != null) ErrorBanner(_problem!),
        ],
      ),
      bottomNavigationBar: ActionBar(actions: [BarAction(M.turnOn, _busy ? null : _turnOn, primary: true, busy: _busy)]),
    );
  }
}

/// The recovery codes, shown once: copy or share them; Done comes when the person says they saved them, and leaving
/// before that asks first.
class _CodesPage extends StatefulWidget {
  const _CodesPage({required this.codes, required this.line});
  final List<String> codes;
  final String line;

  @override
  State<_CodesPage> createState() => _CodesPageState();
}

class _CodesPageState extends State<_CodesPage> {
  bool _saved = false;

  String get _all => widget.codes.join('\n');

  void _copy() {
    unawaited(Clipboard.setData(ClipboardData(text: _all)));
    showSnack(context, S.copied, tone: Tone.success);
  }

  Future<void> _share(BuildContext button) async {
    final box = button.findRenderObject() as RenderBox?;
    await SharePlus.instance.share(
      ShareParams(
        text: _all,
        subject: M.codesTitle,
        // An iPad shows the share sheet from the button.
        sharePositionOrigin: box == null ? null : box.localToGlobal(Offset.zero) & box.size,
      ),
    );
  }

  Future<void> _leave() async {
    final leave = await confirmStep(context, title: M.leaveCodesAsk, line: M.leaveCodesLine, action: M.leave, keep: M.stay);
    if (leave && mounted) Navigator.of(context).pop();
  }

  @override
  Widget build(BuildContext context) {
    final text = Theme.of(context).textTheme;
    final codes = widget.codes;
    return PopScope(
      canPop: _saved,
      onPopInvokedWithResult: (didPop, _) {
        if (!didPop) unawaited(_leave());
      },
      child: Scaffold(
        backgroundColor: BpmTokens.surface,
        appBar: const PushedBar(title: M.codesTitle),
        body: ListView(
          padding: const EdgeInsets.fromLTRB(BpmTokens.edge, BpmTokens.md, BpmTokens.edge, BpmTokens.xl),
          children: [
            Text(widget.line, style: text.bodyMedium),
            const SizedBox(height: BpmTokens.lg),
            BpmCard(
              padding: const EdgeInsets.all(BpmTokens.lg),
              child: Column(
                children: [
                  for (var i = 0; i < codes.length; i += 2)
                    Padding(
                      padding: const EdgeInsets.symmetric(vertical: BpmTokens.xs),
                      child: Row(
                        children: [
                          Expanded(child: SelectableText(codes[i], style: text.titleMedium)),
                          Expanded(child: i + 1 < codes.length ? SelectableText(codes[i + 1], style: text.titleMedium) : const SizedBox()),
                        ],
                      ),
                    ),
                ],
              ),
            ),
            const SizedBox(height: BpmTokens.md),
            Text(M.codesOnce, style: text.bodySmall),
            const SizedBox(height: BpmTokens.lg),
            Row(
              children: [
                Expanded(
                  child: OutlinedButton.icon(onPressed: _copy, icon: const Icon(Icons.copy_rounded), label: const Text(M.copyAll)),
                ),
                const SizedBox(width: BpmTokens.md),
                Expanded(
                  child: Builder(
                    builder: (button) => OutlinedButton.icon(
                      onPressed: () => unawaited(_share(button)),
                      icon: const Icon(Icons.ios_share_rounded),
                      label: const Text(M.share),
                    ),
                  ),
                ),
              ],
            ),
            const SizedBox(height: BpmTokens.md),
            CheckboxListTile(
              value: _saved,
              onChanged: (saved) => setState(() => _saved = saved ?? false),
              title: const Text(M.savedCodes),
              controlAffinity: ListTileControlAffinity.leading,
              contentPadding: EdgeInsets.zero,
            ),
          ],
        ),
        bottomNavigationBar: ActionBar(actions: [BarAction(S.done, _saved ? () => Navigator.of(context).pop() : null, primary: true)]),
      ),
    );
  }
}
