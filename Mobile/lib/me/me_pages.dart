import 'dart:async';

import 'package:flutter/material.dart';

import '../api/api_client.dart';
import '../api/models.g.dart';
import '../app_services.dart';
import '../ui/ui.dart';
import 'delegations_page.dart';
import 'me_strings.dart';
import 'password_page.dart';
import 'two_step_page.dart';

/// Me's rows that open the person's own pages (EXPERIENCE.md §13): My delegations, Change password, Two-step sign-in.
/// Each page opens inside Me's own navigator, so closing Me closes it too.
List<Widget> mePageRows(BuildContext context) => const [
  _PageRow(icon: Icons.event_repeat_rounded, title: M.myDelegations, page: DelegationsPage()),
];

/// The Profile's sign-in rows: the password, and two-step sign-in with its state.
List<Widget> signInRows(BuildContext context) => const [
  _PageRow(icon: Icons.key_rounded, title: M.changePassword, page: PasswordPage()),
  _TwoStepRow(),
];

class _PageRow extends StatelessWidget {
  const _PageRow({required this.icon, required this.title, required this.page});
  final IconData icon;
  final String title;
  final Widget page;

  @override
  Widget build(BuildContext context) => ListTile(
    leading: Icon(icon),
    title: Text(title),
    trailing: const Icon(Icons.chevron_right_rounded),
    onTap: () => Navigator.of(context).push(MaterialPageRoute<void>(builder: (_) => page)),
  );
}

/// Two-step sign-in with its state (On / Off, the server's), read again when the person comes back from its page.
class _TwoStepRow extends StatefulWidget {
  const _TwoStepRow();

  @override
  State<_TwoStepRow> createState() => _TwoStepRowState();
}

class _TwoStepRowState extends State<_TwoStepRow> {
  late AppServices _services;
  bool _started = false;
  bool? _on;

  @override
  void didChangeDependencies() {
    super.didChangeDependencies();
    if (_started) return;
    _started = true;
    _services = AppServices.of(context);
    unawaited(_load());
  }

  Future<void> _load() async {
    try {
      final state = TwoFactorStateDto.fromJson(await _services.api.getObject('Auth/TwoFactor'));
      if (mounted) setState(() => _on = state.isOn);
    } on ApiException {
      // the row stays without its state; the page says what is wrong
    }
  }

  Future<void> _open() async {
    await Navigator.of(context).push(MaterialPageRoute<void>(builder: (_) => const TwoStepPage()));
    if (mounted) unawaited(_load());
  }

  @override
  Widget build(BuildContext context) {
    return ListTile(
      leading: const Icon(Icons.shield_outlined),
      title: const Text(M.twoStep),
      trailing: Row(
        mainAxisSize: MainAxisSize.min,
        children: [
          if (_on != null) Text(_on! ? M.on : M.off, style: Theme.of(context).textTheme.bodySmall),
          const SizedBox(width: BpmTokens.xs),
          const Icon(Icons.chevron_right_rounded),
        ],
      ),
      onTap: _open,
    );
  }
}
