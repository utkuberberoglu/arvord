import 'package:flutter/material.dart';

import '../api/api_client.dart';
import '../api/models.g.dart';
import '../app_services.dart';
import '../l10n/strings.dart';
import '../ui/ui.dart';
import 'me_strings.dart';

/// Change password (EXPERIENCE.md §13): the current one, the new one twice. The rules of a password are the server's
/// and its refusal is shown as it words it. Every other session ends; this phone keeps the new one it is given.
class PasswordPage extends StatefulWidget {
  const PasswordPage({super.key});

  @override
  State<PasswordPage> createState() => _PasswordPageState();
}

class _PasswordPageState extends State<PasswordPage> {
  final _current = TextEditingController();
  final _next = TextEditingController();
  final _again = TextEditingController();
  bool _busy = false;
  String? _error;

  @override
  void dispose() {
    _current.dispose();
    _next.dispose();
    _again.dispose();
    super.dispose();
  }

  Future<void> _save() async {
    // The repeat is only the person's own check that they typed what they meant.
    if (_next.text != _again.text) {
      setState(() => _error = M.passwordsDiffer);
      return;
    }
    final services = AppServices.of(context);
    setState(() {
      _busy = true;
      _error = null;
    });
    try {
      final answer = await services.api.put(
        'Auth/Password',
        ChangePasswordRequest(currentPassword: _current.text, newPassword: _next.text).toJson(),
      );
      await services.session.renewed(SignInDto.fromJson(answer! as Map<String, dynamic>));
      if (!mounted) return;
      showSnack(context, M.passwordChanged, tone: Tone.success);
      Navigator.of(context).pop();
    } on ApiException catch (e) {
      if (mounted) setState(() => _error = e.message);
    } finally {
      if (mounted) setState(() => _busy = false);
    }
  }

  @override
  Widget build(BuildContext context) {
    return Scaffold(
      backgroundColor: BpmTokens.surface,
      appBar: const PushedBar(title: M.changePassword),
      body: AutofillGroup(
        child: ListView(
          padding: const EdgeInsets.fromLTRB(BpmTokens.edge, BpmTokens.sm, BpmTokens.edge, BpmTokens.xl),
          children: [
            Text(M.passwordLead, style: Theme.of(context).textTheme.bodySmall),
            const FieldLabel(M.currentPassword),
            PasswordField(controller: _current, enabled: !_busy),
            const FieldLabel(M.newPassword),
            PasswordField(controller: _next, enabled: !_busy, autofillHints: const [AutofillHints.newPassword]),
            const FieldLabel(M.repeatPassword),
            PasswordField(
              controller: _again,
              enabled: !_busy,
              autofillHints: const [AutofillHints.newPassword],
              last: true,
              onSubmitted: _save,
            ),
            if (_error != null) ErrorBanner(_error!),
          ],
        ),
      ),
      bottomNavigationBar: ActionBar(actions: [BarAction(S.save, _busy ? null : _save, primary: true, busy: _busy)]),
    );
  }
}
