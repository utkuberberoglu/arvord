import 'package:flutter/material.dart';

import '../../app_services.dart';
import '../../l10n/strings.dart';
import '../../me/me_sheet.dart';
import '../../notifications/notifications_strings.dart';
import '../bpm_tokens.dart';
import 'basics.dart';

/// A root screen's top bar (a tab): the company's name small and uppercase over the screen's title, then a contextual
/// search and the person's avatar with their status, which opens Me (DESIGN.md "Top bar").
class RootBar extends StatelessWidget implements PreferredSizeWidget {
  const RootBar({super.key, required this.title, this.onSearch, this.searchLabel});
  final String title;
  final VoidCallback? onSearch;
  final String? searchLabel;

  @override
  Size get preferredSize => const Size.fromHeight(60);

  @override
  Widget build(BuildContext context) {
    final services = AppServices.of(context);
    final text = Theme.of(context).textTheme;
    return _BarScale(
      child: Frosted(
        child: SafeArea(
          bottom: false,
          child: SizedBox(
            height: 60,
            child: Padding(
              padding: const EdgeInsets.only(left: BpmTokens.edge, right: BpmTokens.sm),
              child: Row(
                children: [
                  Expanded(
                    child: Column(
                      mainAxisAlignment: MainAxisAlignment.center,
                      crossAxisAlignment: CrossAxisAlignment.start,
                      children: [
                        Text(
                          services.company.name.toUpperCase(),
                          maxLines: 1,
                          overflow: TextOverflow.ellipsis,
                          style: BpmTokens.of(context).eyebrow,
                        ),
                        Text(title, maxLines: 1, overflow: TextOverflow.ellipsis, style: text.headlineLarge),
                      ],
                    ),
                  ),
                  if (onSearch != null)
                    IconButton(onPressed: onSearch, tooltip: searchLabel ?? S.search, icon: const Icon(Icons.search_rounded)),
                  const MeButton(),
                ],
              ),
            ),
          ),
        ),
      ),
    );
  }
}

/// The bars keep their height (a Scaffold gives them a fixed one), so their text grows with the system's text size only
/// so far; the screens' own text grows all the way.
class _BarScale extends StatelessWidget {
  const _BarScale({required this.child});
  final Widget child;

  @override
  Widget build(BuildContext context) => MediaQuery.withClampedTextScaling(maxScaleFactor: 1.15, child: child);
}

/// The avatar top right: the person and their status, and - in red on its corner - how many notifications wait (user
/// decision 2026-10-29: the tasks waiting and the ticket notifications not read; Notifications is under Me); opens Me.
class MeButton extends StatelessWidget {
  const MeButton({super.key});

  @override
  Widget build(BuildContext context) {
    final services = AppServices.of(context);
    return ListenableBuilder(
      listenable: Listenable.merge([services.me, services.badges]),
      builder: (context, _) {
        final me = services.me.me;
        final status = me == null || me.availability.isEmpty ? 'Available' : me.availability;
        final name = me?.name ?? '';
        final alerts = services.badges.alerts;
        return Semantics(
          button: true,
          label: [S.meButton(name, S.presence(status)), if (alerts > 0) N.alerts(alerts)].join(', '),
          excludeSemantics: true,
          onTap: () => showMe(context),
          child: InkResponse(
            onTap: () => showMe(context),
            radius: 24,
            child: SizedBox(
              width: BpmTokens.touch,
              height: BpmTokens.touch,
              child: Center(
                child: Stack(
                  clipBehavior: Clip.none,
                  children: [
                    PersonAvatar(name: name, userId: me?.userId, size: 32, presence: status),
                    if (alerts > 0)
                      Positioned(
                        right: -BpmTokens.sm,
                        top: -BpmTokens.xs,
                        child: CountBadge(count: alerts),
                      ),
                  ],
                ),
              ),
            ),
          ),
        );
      },
    );
  }
}

/// A pushed screen's top bar: back, maybe an avatar (a conversation's person or channel, DESIGN.md "Top bar"), a title
/// (two lines, or one over a subtitle), up to two actions.
class PushedBar extends StatelessWidget implements PreferredSizeWidget {
  const PushedBar({super.key, required this.title, this.subtitle, this.actions = const [], this.leading, this.avatar});
  final String title;
  final String? subtitle;
  final List<Widget> actions;
  final Widget? leading;
  final Widget? avatar;

  @override
  Size get preferredSize => const Size.fromHeight(64);

  @override
  Widget build(BuildContext context) {
    final text = Theme.of(context).textTheme;
    final hasSubtitle = subtitle != null && subtitle!.isNotEmpty;
    return _BarScale(
      child: Frosted(
        child: SafeArea(
          bottom: false,
          child: SizedBox(
            height: preferredSize.height,
            child: Row(
              children: [
                leading ?? (Navigator.of(context).canPop() ? const BackButton() : const SizedBox(width: BpmTokens.edge)),
                if (avatar != null) ...[avatar!, const SizedBox(width: BpmTokens.sm)],
                Expanded(
                  child: Padding(
                    padding: const EdgeInsets.symmetric(vertical: BpmTokens.xs),
                    child: Column(
                      mainAxisAlignment: MainAxisAlignment.center,
                      crossAxisAlignment: CrossAxisAlignment.start,
                      children: [
                        Text(title, maxLines: hasSubtitle ? 1 : 2, overflow: TextOverflow.ellipsis, style: text.titleLarge),
                        if (hasSubtitle) Text(subtitle!, maxLines: 1, overflow: TextOverflow.ellipsis, style: text.bodySmall),
                      ],
                    ),
                  ),
                ),
                ...actions,
                const SizedBox(width: BpmTokens.xs),
              ],
            ),
          ),
        ),
      ),
    );
  }
}

/// One action in the bottom action bar.
class BarAction {
  const BarAction(this.label, this.onPressed, {this.primary = false, this.reject = false, this.busy = false});
  final String label;
  final VoidCallback? onPressed;
  final bool primary;
  final bool reject;
  final bool busy;
}

/// The native action bar pinned under a form, a report or a ticket (DESIGN.md "Action bar"): one action full width, two
/// side by side with the primary on the right, three or more as the primary + "More" (a sheet with the rest). A note
/// above it says why there is nothing to do. It hides while the keyboard is up.
class ActionBar extends StatelessWidget {
  const ActionBar({super.key, this.actions = const [], this.note, this.noteTone = Tone.neutral, this.noteAction});
  final List<BarAction> actions;
  final String? note;
  final Tone noteTone;
  final Widget? noteAction;

  @override
  Widget build(BuildContext context) {
    if (MediaQuery.viewInsetsOf(context).bottom > 0 || (actions.isEmpty && note == null)) return const SizedBox.shrink();
    final anyBusy = actions.any((a) => a.busy);
    final primary = actions.where((a) => a.primary).firstOrNull ?? (actions.isEmpty ? null : actions.first);
    final others = actions.where((a) => a != primary).toList();
    Widget button(BarAction action) => _ActionButton(action: action, disabled: anyBusy && !action.busy);

    final row = <Widget>[];
    if (primary != null) {
      if (others.isEmpty) {
        row.add(Expanded(child: button(primary)));
      } else if (others.length == 1) {
        row
          ..add(Expanded(child: button(others.first)))
          ..add(const SizedBox(width: BpmTokens.md))
          ..add(Expanded(child: button(primary)));
      } else {
        row
          ..add(
            Expanded(
              child: OutlinedButton(onPressed: anyBusy ? null : () => _showMore(context, others), child: const Text(S.more)),
            ),
          )
          ..add(const SizedBox(width: BpmTokens.md))
          ..add(Expanded(flex: 2, child: button(primary)));
      }
    }
    final colors = BpmTokens.tones[noteTone]!;
    return Frosted(
      top: false,
      child: SafeArea(
        top: false,
        child: Padding(
          padding: const EdgeInsets.fromLTRB(BpmTokens.edge, BpmTokens.md, BpmTokens.edge, BpmTokens.md),
          child: Column(
            mainAxisSize: MainAxisSize.min,
            crossAxisAlignment: CrossAxisAlignment.stretch,
            children: [
              if (note != null)
                Padding(
                  padding: EdgeInsets.only(bottom: row.isEmpty ? 0 : BpmTokens.sm),
                  child: Row(
                    children: [
                      Expanded(
                        child: Text(
                          note!,
                          style: Theme.of(
                            context,
                          ).textTheme.bodySmall?.copyWith(color: noteTone == Tone.neutral ? BpmTokens.textMuted : colors.ink),
                        ),
                      ),
                      ?noteAction,
                    ],
                  ),
                ),
              if (row.isNotEmpty) Row(children: row),
            ],
          ),
        ),
      ),
    );
  }

  void _showMore(BuildContext context, List<BarAction> rest) {
    showModalBottomSheet<void>(
      context: context,
      builder: (sheet) => SafeArea(
        child: Padding(
          padding: const EdgeInsets.fromLTRB(BpmTokens.edge, 0, BpmTokens.edge, BpmTokens.edge),
          child: Column(
            mainAxisSize: MainAxisSize.min,
            crossAxisAlignment: CrossAxisAlignment.stretch,
            children: [
              for (final action in rest)
                Padding(
                  padding: const EdgeInsets.only(bottom: BpmTokens.sm),
                  child: _ActionButton(
                    action: BarAction(action.label, () {
                      Navigator.of(sheet).pop();
                      action.onPressed?.call();
                    }, reject: action.reject),
                    disabled: false,
                  ),
                ),
            ],
          ),
        ),
      ),
    );
  }
}

class _ActionButton extends StatelessWidget {
  const _ActionButton({required this.action, required this.disabled});
  final BarAction action;
  final bool disabled;

  @override
  Widget build(BuildContext context) {
    final onPressed = disabled || action.busy ? null : action.onPressed;
    final label = action.busy ? BpmSpinner(light: action.primary) : Text(action.label, maxLines: 1, overflow: TextOverflow.ellipsis);
    if (action.primary) return FilledButton(onPressed: onPressed, child: label);
    if (action.reject) {
      return OutlinedButton(
        onPressed: onPressed,
        style: OutlinedButton.styleFrom(
          foregroundColor: BpmTokens.errorInk,
          side: const BorderSide(color: BpmTokens.error),
        ),
        child: label,
      );
    }
    return OutlinedButton(onPressed: onPressed, child: label);
  }
}

/// A snackbar - light, never dark (DESIGN.md): an icon in its tone, one sentence, maybe one action.
void showSnack(BuildContext context, String text, {Tone tone = Tone.info, String? action, VoidCallback? onAction}) {
  final colors = BpmTokens.tones[tone]!;
  final icon = switch (tone) {
    Tone.success => Icons.check_circle_rounded,
    Tone.danger => Icons.error_rounded,
    Tone.attention => Icons.warning_rounded,
    _ => Icons.info_rounded,
  };
  ScaffoldMessenger.of(context)
    ..hideCurrentSnackBar()
    ..showSnackBar(
      SnackBar(
        duration: Duration(seconds: action == null ? 4 : 7),
        content: Row(
          children: [
            Icon(icon, color: colors.ink, size: 20),
            const SizedBox(width: BpmTokens.md),
            Expanded(child: Text(text)),
          ],
        ),
        action: action == null ? null : SnackBarAction(label: action, onPressed: onAction ?? () {}),
      ),
    );
}
