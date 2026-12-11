import 'dart:async';

import 'package:flutter/material.dart';
import 'package:local_auth/local_auth.dart';
import 'package:package_info_plus/package_info_plus.dart';
import 'package:url_launcher/url_launcher.dart';

import '../api/api_client.dart';
import '../app_services.dart';
import '../l10n/strings.dart';
import '../notifications/notifications_strings.dart';
import '../prefs.dart';
import '../ui/ui.dart';
import 'me_pages.dart';
import 'me_strings.dart';
import 'profile_page.dart';

/// Me (EXPERIENCE.md §13): the avatar top right opens it as a tall sheet (a centred dialog from 600 dp) with its own
/// pages inside; closing it returns where the person was.
Future<void> showMe(BuildContext context) {
  final wide = MediaQuery.sizeOf(context).width >= BpmTokens.twoPaneWidth;
  final content = Navigator(onGenerateRoute: (_) => MaterialPageRoute(builder: (_) => const MeHome()));
  if (wide) {
    return showDialog<void>(
      context: context,
      builder: (_) => Dialog(
        child: ConstrainedBox(constraints: const BoxConstraints(maxWidth: 480, maxHeight: 720), child: content),
      ),
    );
  }
  return showModalBottomSheet<void>(
    context: context,
    isScrollControlled: true,
    useSafeArea: true,
    builder: (_) => FractionallySizedBox(heightFactor: 0.9, child: content),
  );
}

/// Closes Me (its own pages are a navigator inside the sheet: the sheet is the route of the one around it).
void closeMe(BuildContext context) => Navigator.of(context).context.findAncestorStateOfType<NavigatorState>()?.pop();

/// Me's first page: who, the status, the person's own things, this phone's settings, signing out, about.
class MeHome extends StatelessWidget {
  const MeHome({super.key});

  @override
  Widget build(BuildContext context) {
    final services = AppServices.of(context);
    final text = Theme.of(context).textTheme;
    return Scaffold(
      backgroundColor: BpmTokens.surface,
      body: ListenableBuilder(
        listenable: Listenable.merge([services.me, services.badges]),
        builder: (context, _) {
          final me = services.me.me;
          final status = me == null || me.availability.isEmpty ? 'Available' : me.availability;
          return ListView(
            padding: const EdgeInsets.only(bottom: BpmTokens.xl),
            children: [
              // Who they are - the way to their Profile (user decision 2026-10-29).
              InkWell(
                onTap: () => Navigator.of(context).push(MaterialPageRoute<void>(builder: (_) => const ProfilePage())),
                child: Padding(
                  padding: const EdgeInsets.all(BpmTokens.edge),
                  child: Row(
                    children: [
                      PersonAvatar(name: me?.name ?? '', userId: me?.userId, size: 56, presence: status),
                      const SizedBox(width: BpmTokens.lg),
                      Expanded(
                        child: Column(
                          crossAxisAlignment: CrossAxisAlignment.start,
                          children: [
                            Text(me?.name ?? '', style: text.headlineMedium),
                            Text(me?.email ?? '', style: text.bodySmall),
                            if ((me?.positionName ?? '').isNotEmpty)
                              Text([me!.positionName, me.departmentName].where((t) => t.isNotEmpty).join(' · '), style: text.bodySmall),
                            if (me?.isAdmin ?? false) ...[
                              const SizedBox(height: BpmTokens.xs),
                              const ToneChip(label: M.administrator, tone: Tone.info),
                            ],
                            const SizedBox(height: BpmTokens.xs),
                            Text(M.profileSettings, style: text.labelLarge?.copyWith(color: BpmTokens.link)),
                          ],
                        ),
                      ),
                      const Icon(Icons.chevron_right_rounded),
                    ],
                  ),
                ),
              ),
              // Notifications (user decision 2026-10-29): under the avatar, not a tab - the first thing here.
              ListTile(
                leading: const Icon(Icons.notifications_none_rounded),
                title: const Text(S.notifications),
                subtitle: Text(N.summary(services.badges.badge.tasks, services.badges.badge.notifications)),
                trailing: Row(
                  mainAxisSize: MainAxisSize.min,
                  children: [
                    CountBadge(count: services.badges.alerts),
                    const SizedBox(width: BpmTokens.xs),
                    const Icon(Icons.chevron_right_rounded),
                  ],
                ),
                onTap: () {
                  closeMe(context);
                  services.navigation.openNotifications();
                },
              ),
              const ListHeader(M.status),
              Padding(
                padding: const EdgeInsets.symmetric(horizontal: BpmTokens.edge),
                child: _StatusChoice(current: status),
              ),
              const ListHeader(M.yours),
              ...mePageRows(context),
              const ListHeader(M.thisPhone),
              const _NotificationsRow(),
              const _LockRow(),
              const ListHeader(M.signOutHeader),
              ListTile(
                title: Text(M.signOut, style: text.titleSmall?.copyWith(color: BpmTokens.errorInk)),
                onTap: () => _signOut(context, everywhere: false),
              ),
              ListTile(
                title: Text(M.signOutEverywhere, style: text.titleSmall?.copyWith(color: BpmTokens.errorInk)),
                subtitle: const Text(M.signOutEverywhereLine),
                onTap: () => _signOut(context, everywhere: true),
              ),
              const ListHeader(M.about),
              ListTile(
                title: const Text(M.aboutApp),
                trailing: const Icon(Icons.chevron_right_rounded),
                onTap: () => Navigator.of(context).push(MaterialPageRoute(builder: (_) => const _About())),
              ),
            ],
          );
        },
      ),
    );
  }

  Future<void> _signOut(BuildContext context, {required bool everywhere}) async {
    final services = AppServices.of(context);
    final sure = await confirmStep(
      context,
      title: everywhere ? M.signOutEverywhere : M.signOut,
      line: everywhere ? M.signOutEverywhereAsk : M.signOutAsk,
      action: everywhere ? M.signOutEverywhere : M.signOut,
    );
    if (sure != true || !context.mounted) return;
    Navigator.of(context, rootNavigator: true).popUntil((route) => route.isFirst);
    await services.session.signOut(everywhere: everywhere);
  }
}

/// Available / Busy / Away: what the others see (Offline needs no choice: it is not being connected).
class _StatusChoice extends StatefulWidget {
  const _StatusChoice({required this.current});
  final String current;

  @override
  State<_StatusChoice> createState() => _StatusChoiceState();
}

class _StatusChoiceState extends State<_StatusChoice> {
  bool _saving = false;

  @override
  Widget build(BuildContext context) {
    final services = AppServices.of(context);
    return SegmentedButton<String>(
      showSelectedIcon: false,
      segments: [
        for (final status in const ['Available', 'Busy', 'Away'])
          ButtonSegment(
            value: status,
            label: Row(
              mainAxisSize: MainAxisSize.min,
              children: [
                PresenceDot(status: status, size: 10),
                const SizedBox(width: BpmTokens.sm),
                Text(S.presence(status)),
              ],
            ),
          ),
      ],
      selected: {widget.current},
      onSelectionChanged: _saving
          ? null
          : (chosen) async {
              setState(() => _saving = true);
              try {
                await services.me.setAvailability(chosen.first);
              } on ApiException catch (e) {
                if (context.mounted) showSnack(context, e.message, tone: Tone.danger);
              } finally {
                if (mounted) setState(() => _saving = false);
              }
            },
    );
  }
}

/// Whether this phone gets notifications, the way to turn them on, and a test push.
class _NotificationsRow extends StatefulWidget {
  const _NotificationsRow();

  @override
  State<_NotificationsRow> createState() => _NotificationsRowState();
}

class _NotificationsRowState extends State<_NotificationsRow> {
  bool? _allowed;

  @override
  void didChangeDependencies() {
    super.didChangeDependencies();
    unawaited(
      AppServices.of(context).push.isAllowed().then((allowed) {
        if (mounted) setState(() => _allowed = allowed);
      }),
    );
  }

  @override
  Widget build(BuildContext context) {
    final services = AppServices.of(context);
    if (!services.push.isAvailable) {
      return const ListTile(title: Text(M.notifications), subtitle: Text(M.notificationsUnavailable));
    }
    return Column(
      children: [
        ListTile(
          title: const Text(M.notifications),
          subtitle: Text(_allowed == true ? M.notificationsOn : M.notificationsOffLine),
          trailing: _allowed == true
              ? null
              : TextButton(
                  onPressed: () async {
                    final ok = await services.push.askPermission();
                    if (ok) await services.push.register();
                    if (mounted) setState(() => _allowed = ok);
                    if (!ok && context.mounted) showSnack(context, S.notificationsOff, tone: Tone.attention);
                  },
                  child: const Text(M.turnOn),
                ),
        ),
        if (_allowed == true)
          ListTile(
            title: const Text(M.sendTest),
            onTap: () async {
              try {
                await services.api.post('Me/Devices/Test');
                if (context.mounted) showSnack(context, M.testSent, tone: Tone.success);
              } on ApiException catch (e) {
                if (context.mounted) showSnack(context, e.message, tone: Tone.danger);
              }
            },
          ),
      ],
    );
  }
}

/// The biometric lock (the person's choice): on a cold start and after a minute away.
class _LockRow extends StatefulWidget {
  const _LockRow();

  @override
  State<_LockRow> createState() => _LockRowState();
}

class _LockRowState extends State<_LockRow> {
  bool? _canLock;

  @override
  void initState() {
    super.initState();
    unawaited(
      LocalAuthentication().isDeviceSupported().then((ok) {
        if (mounted) setState(() => _canLock = ok);
      }),
    );
  }

  @override
  Widget build(BuildContext context) {
    final prefs = AppServices.of(context).prefs;
    if (_canLock != true) return const SizedBox.shrink();
    return SwitchListTile(
      title: const Text(M.lock),
      subtitle: const Text(M.lockLine),
      value: prefs.flag(Prefs.biometricLock),
      onChanged: (on) async {
        if (on) {
          final ok = await LocalAuthentication().authenticate(localizedReason: M.lockConfirm);
          if (!ok) return;
        }
        await prefs.set(Prefs.biometricLock, on);
        if (mounted) setState(() {});
      },
    );
  }
}

class _About extends StatelessWidget {
  const _About();

  @override
  Widget build(BuildContext context) {
    final services = AppServices.of(context);
    return Scaffold(
      backgroundColor: BpmTokens.surface,
      appBar: const PushedBar(title: M.aboutApp),
      body: FutureBuilder<PackageInfo>(
        future: PackageInfo.fromPlatform(),
        builder: (context, info) => ListView(
          children: [
            ListTile(title: const Text(M.server), subtitle: Text(services.company.serverUrl.host)),
            ListTile(title: const Text(M.version), subtitle: Text(info.hasData ? '${info.data!.version} (${info.data!.buildNumber})' : '')),
            ListTile(
              title: const Text(M.licenses),
              trailing: const Icon(Icons.chevron_right_rounded),
              onTap: () => showLicensePage(context: context, applicationName: services.company.name),
            ),
            if (services.company.privacyPolicyUrl != null)
              ListTile(
                title: const Text(M.privacy),
                trailing: const Icon(Icons.open_in_new_rounded),
                onTap: () => launchUrl(Uri.parse(services.company.privacyPolicyUrl!), mode: LaunchMode.externalApplication),
              ),
          ],
        ),
      ),
    );
  }
}
