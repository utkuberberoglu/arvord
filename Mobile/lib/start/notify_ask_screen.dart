import 'package:flutter/material.dart';

import '../app_services.dart';
import '../l10n/strings.dart';
import '../ui/ui.dart';

/// Asked once, after the first sign-in (EXPERIENCE.md §4): what notifications bring, then the phone's own question.
/// Whatever the answer, Home opens; Me → Notifications is the way back later.
class NotifyAskScreen extends StatelessWidget {
  const NotifyAskScreen({super.key, required this.onDone});
  final Future<void> Function() onDone;

  @override
  Widget build(BuildContext context) {
    final services = AppServices.of(context);
    final text = Theme.of(context).textTheme;
    final tokens = BpmTokens.of(context);
    final hasProjects = services.me.me?.projects.isNotEmpty ?? false;
    Widget line(IconData icon, String label) => Padding(
      padding: const EdgeInsets.symmetric(vertical: BpmTokens.sm),
      child: Row(
        children: [
          Icon(icon, color: tokens.brand, size: 20),
          const SizedBox(width: BpmTokens.md),
          Expanded(child: Text(label, style: text.bodyLarge)),
        ],
      ),
    );
    return Scaffold(
      backgroundColor: BpmTokens.surface,
      body: SafeArea(
        child: Padding(
          padding: const EdgeInsets.all(BpmTokens.xl),
          child: Column(
            crossAxisAlignment: CrossAxisAlignment.stretch,
            children: [
              const Spacer(),
              Center(
                child: Container(
                  width: 72,
                  height: 72,
                  decoration: BoxDecoration(color: tokens.brandTint10, shape: BoxShape.circle),
                  child: Icon(Icons.notifications_active_rounded, color: tokens.brand, size: 36),
                ),
              ),
              const SizedBox(height: BpmTokens.xl),
              Text(S.notifyTitle, textAlign: TextAlign.center, style: text.headlineMedium),
              const SizedBox(height: BpmTokens.lg),
              line(Icons.task_alt_rounded, S.notifyTasks),
              line(Icons.chat_bubble_outline_rounded, S.notifyMessages),
              if (hasProjects) line(Icons.confirmation_number_outlined, S.notifyTickets),
              const Spacer(),
              FilledButton(
                onPressed: () async {
                  if (await services.push.askPermission()) await services.push.register();
                  await onDone();
                },
                child: const Text(S.notifyTurnOn),
              ),
              TextButton(onPressed: onDone, child: const Text(S.notNow)),
            ],
          ),
        ),
      ),
    );
  }
}
