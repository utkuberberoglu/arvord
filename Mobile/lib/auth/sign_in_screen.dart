import 'package:flutter/material.dart';
import 'package:flutter/services.dart';

import '../api/api_client.dart';
import '../app_services.dart';
import '../l10n/strings.dart';
import '../ui/ui.dart';

/// Sign in (EXPERIENCE.md §3): the work e-mail and password, then - when the person has it on - the two-step code or a
/// recovery code. The server's own words for every refusal (wrong, locked, stopped, no password yet). The app always
/// keeps the session (no "Keep me signed in").
class SignInScreen extends StatefulWidget {
  const SignInScreen({super.key, this.ended = false});

  /// The session ended (signed out everywhere, password changed elsewhere): said above the form.
  final bool ended;

  @override
  State<SignInScreen> createState() => _SignInScreenState();
}

class _SignInScreenState extends State<SignInScreen> {
  final _email = TextEditingController();
  final _password = TextEditingController();
  final _code = TextEditingController();
  final _passwordFocus = FocusNode();
  String? _ticket;
  bool _recovery = false;
  bool _busy = false;
  String? _error;

  @override
  void dispose() {
    _email.dispose();
    _password.dispose();
    _code.dispose();
    _passwordFocus.dispose();
    super.dispose();
  }

  Future<void> _signIn() async {
    setState(() {
      _busy = true;
      _error = null;
    });
    try {
      final step = await AppServices.of(context).session.signIn(_email.text.trim(), _password.text);
      if (step.needsCode && mounted) {
        setState(() {
          _ticket = step.codeTicket;
          _code.clear();
        });
      }
    } on ApiException catch (e) {
      await HapticFeedback.heavyImpact();
      _password.clear();
      _passwordFocus.requestFocus();
      setState(() => _error = e.message);
    } finally {
      if (mounted) setState(() => _busy = false);
    }
  }

  Future<void> _sendCode() async {
    setState(() {
      _busy = true;
      _error = null;
    });
    try {
      await AppServices.of(context).session.code(_ticket!, _code.text.trim());
    } on ApiException catch (e) {
      await HapticFeedback.heavyImpact();
      _code.clear();
      // A ticket that took too long goes back to the first step.
      setState(() {
        _error = e.message;
        if (e.status == 401) _ticket = null;
      });
    } finally {
      if (mounted) setState(() => _busy = false);
    }
  }

  @override
  Widget build(BuildContext context) {
    final company = AppServices.of(context).company;
    final text = Theme.of(context).textTheme;
    final twoStep = _ticket != null;
    return Scaffold(
      backgroundColor: BpmTokens.surface,
      body: SafeArea(
        child: Center(
          child: SingleChildScrollView(
            padding: const EdgeInsets.all(BpmTokens.xl),
            child: ConstrainedBox(
              constraints: const BoxConstraints(maxWidth: 420),
              child: AutofillGroup(
                child: Column(
                  crossAxisAlignment: CrossAxisAlignment.stretch,
                  children: [
                    if (twoStep)
                      Align(
                        alignment: Alignment.centerLeft,
                        child: IconButton(
                          tooltip: S.back,
                          onPressed: _busy ? null : () => setState(() => _ticket = null),
                          icon: const Icon(Icons.arrow_back_rounded),
                        ),
                      ),
                    Center(
                      child: ClipRRect(
                        borderRadius: BorderRadius.circular(BpmTokens.radiusCard),
                        child: Image.asset(
                          'assets/company/logo.png',
                          width: 56,
                          height: 56,
                          errorBuilder: (_, _, _) => const EntityAvatar(icon: Icons.account_tree_rounded, size: 56),
                        ),
                      ),
                    ),
                    const SizedBox(height: BpmTokens.lg),
                    Text(
                      twoStep ? S.twoStepTitle : company.name,
                      textAlign: TextAlign.center,
                      style: twoStep ? text.headlineMedium : text.displaySmall,
                    ),
                    const SizedBox(height: BpmTokens.sm),
                    Text(twoStep ? S.twoStepLead : S.signInLead, textAlign: TextAlign.center, style: text.bodyMedium),
                    const SizedBox(height: BpmTokens.xl),
                    if (widget.ended && !twoStep) ...[const ConnectionStrip(S.sessionEnded), const SizedBox(height: BpmTokens.lg)],
                    if (twoStep) ..._codeFields(text) else ..._passwordFields(),
                    if (_error != null) ErrorBanner(_error!),
                    const SizedBox(height: BpmTokens.lg),
                    FilledButton(
                      onPressed: _busy ? null : (twoStep ? _sendCode : _signIn),
                      child: _busy ? const BpmSpinner(light: true) : Text(twoStep ? S.verify : S.signIn),
                    ),
                    const SizedBox(height: BpmTokens.lg),
                    if (twoStep)
                      TextButton(
                        onPressed: _busy
                            ? null
                            : () => setState(() {
                                _recovery = !_recovery;
                                _code.clear();
                              }),
                        child: Text(_recovery ? S.useAuthenticator : S.useRecoveryCode),
                      )
                    else
                      Text(S.forgotPassword, textAlign: TextAlign.center, style: text.bodySmall),
                  ],
                ),
              ),
            ),
          ),
        ),
      ),
    );
  }

  List<Widget> _passwordFields() => [
    const FieldLabel(S.workEmail),
    TextField(
      controller: _email,
      enabled: !_busy,
      keyboardType: TextInputType.emailAddress,
      autocorrect: false,
      textInputAction: TextInputAction.next,
      autofillHints: const [AutofillHints.username, AutofillHints.email],
      onSubmitted: (_) => _passwordFocus.requestFocus(),
    ),
    const FieldLabel(S.password),
    PasswordField(controller: _password, focusNode: _passwordFocus, enabled: !_busy, last: true, onSubmitted: _signIn),
  ];

  List<Widget> _codeFields(TextTheme text) => [
    FieldLabel(_recovery ? S.recoveryCode : S.code),
    TextField(
      controller: _code,
      enabled: !_busy,
      autofocus: true,
      keyboardType: _recovery ? TextInputType.text : TextInputType.number,
      autofillHints: _recovery ? null : const [AutofillHints.oneTimeCode],
      textAlign: _recovery ? TextAlign.start : TextAlign.center,
      style: _recovery ? null : text.headlineLarge?.copyWith(letterSpacing: 6),
      inputFormatters: _recovery ? null : [FilteringTextInputFormatter.digitsOnly, LengthLimitingTextInputFormatter(6)],
      onChanged: (value) {
        if (!_recovery && value.length == 6 && !_busy) _sendCode();
      },
      onSubmitted: (_) => _sendCode(),
    ),
  ];
}
