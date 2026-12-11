import 'package:flutter/material.dart';

import '../../app_services.dart';
import '../../l10n/strings.dart';
import '../bpm_tokens.dart';

/// L1: a white card on the canvas with a hairline and a micro shadow (DESIGN.md "Elevation") - never M3 elevation.
class BpmCard extends StatelessWidget {
  const BpmCard({
    super.key,
    required this.child,
    this.padding = const EdgeInsets.all(BpmTokens.md),
    this.onTap,
    this.onLongPress,
    this.color,
    this.border,
  });

  final Widget child;
  final EdgeInsetsGeometry padding;
  final VoidCallback? onTap;
  final VoidCallback? onLongPress;
  final Color? color;
  final Color? border;

  @override
  Widget build(BuildContext context) {
    final radius = BorderRadius.circular(BpmTokens.radiusCard);
    return DecoratedBox(
      decoration: BoxDecoration(
        color: color ?? BpmTokens.surface,
        borderRadius: radius,
        border: Border.all(color: border ?? BpmTokens.hairline),
        boxShadow: BpmTokens.cardShadow,
      ),
      child: Material(
        type: MaterialType.transparency,
        child: InkWell(
          borderRadius: radius,
          onTap: onTap,
          onLongPress: onLongPress,
          child: Padding(padding: padding, child: child),
        ),
      ),
    );
  }
}

/// A white group of rows with hairlines between them (lists inside a card).
class BpmGroup extends StatelessWidget {
  const BpmGroup({super.key, required this.children});
  final List<Widget> children;

  @override
  Widget build(BuildContext context) {
    final rows = <Widget>[];
    for (var i = 0; i < children.length; i++) {
      if (i > 0) rows.add(const Divider(indent: BpmTokens.lg));
      rows.add(children[i]);
    }
    return BpmCard(
      padding: EdgeInsets.zero,
      child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: rows),
    );
  }
}

/// A status as a pill: a dot and a word, in one of the five tones (DESIGN.md "Status pill").
class StatusPill extends StatelessWidget {
  const StatusPill({super.key, required this.label, required this.tone});

  /// A process's status word as the server sends it.
  factory StatusPill.status(String status) => StatusPill(label: S.status(status), tone: BpmTokens.toneOfStatus(status));

  final String label;
  final Tone tone;

  @override
  Widget build(BuildContext context) {
    final colors = BpmTokens.tones[tone]!;
    return Semantics(
      label: 'Status: $label',
      excludeSemantics: true,
      // The web's pill: a dot and the word as it is written (not capitals), on its state's tint.
      child: Container(
        height: 22,
        padding: const EdgeInsets.symmetric(horizontal: 10),
        decoration: BoxDecoration(color: colors.fill, borderRadius: BorderRadius.circular(999)),
        child: Row(
          mainAxisSize: MainAxisSize.min,
          children: [
            Container(
              width: 6,
              height: 6,
              decoration: BoxDecoration(color: colors.dot, shape: BoxShape.circle),
            ),
            const SizedBox(width: 6),
            Text(label, softWrap: false, style: BpmTokens.of(context).pill.copyWith(color: colors.ink)),
          ],
        ),
      ),
    );
  }
}

/// A small tone chip with an icon (a timer, "Again", a kind): 22 high, one line.
class ToneChip extends StatelessWidget {
  const ToneChip({super.key, required this.label, this.icon, this.tone = Tone.neutral});
  final String label;
  final IconData? icon;
  final Tone tone;

  @override
  Widget build(BuildContext context) {
    final colors = BpmTokens.tones[tone]!;
    return Container(
      height: 22,
      padding: const EdgeInsets.symmetric(horizontal: 8),
      decoration: BoxDecoration(color: colors.fill, borderRadius: BorderRadius.circular(999)),
      child: Row(
        mainAxisSize: MainAxisSize.min,
        children: [
          if (icon != null) ...[Icon(icon, size: 14, color: colors.ink), const SizedBox(width: 4)],
          Flexible(
            child: Text(
              label,
              maxLines: 1,
              overflow: TextOverflow.ellipsis,
              softWrap: false,
              style: Theme.of(context).textTheme.labelSmall?.copyWith(color: colors.ink),
            ),
          ),
        ],
      ),
    );
  }
}

/// A count on a tab, a row or an icon: red, white text, "99+" at most; a dot when there is no number to say.
class CountBadge extends StatelessWidget {
  const CountBadge({super.key, this.count = 0, this.dot = false, this.color});
  final int count;
  final bool dot;
  final Color? color;

  @override
  Widget build(BuildContext context) {
    if (count <= 0 && !dot) return const SizedBox.shrink();
    final fill = color ?? BpmTokens.error;
    if (count <= 0) {
      return Container(
        width: 10,
        height: 10,
        decoration: BoxDecoration(
          color: fill,
          shape: BoxShape.circle,
          border: Border.all(color: Colors.white, width: 2),
        ),
      );
    }
    return Container(
      constraints: const BoxConstraints(minWidth: 18),
      height: 18,
      padding: const EdgeInsets.symmetric(horizontal: 5),
      alignment: Alignment.center,
      decoration: BoxDecoration(
        color: fill,
        borderRadius: BorderRadius.circular(999),
        border: Border.all(color: Colors.white, width: 2),
      ),
      child: Text(
        count > 99 ? '99+' : '$count',
        style: Theme.of(context).textTheme.labelSmall?.copyWith(color: Colors.white, fontWeight: FontWeight.w700, height: 1),
      ),
    );
  }
}

/// A person: a circle with their picture (user decision 2026-10-29: everyone's list, PeoplePhotos) or, without one, their
/// initials, with their presence dot when it is known.
class PersonAvatar extends StatelessWidget {
  const PersonAvatar({super.key, required this.name, this.userId, this.size = 32, this.presence});
  final String name;

  /// Who: their picture comes by it (null or unknown: their initials).
  final String? userId;
  final double size;

  /// Available, Busy, Away, Offline - or null: no dot.
  final String? presence;

  static String initialsOf(String name) {
    final parts = name.trim().split(RegExp(r'\s+')).where((p) => p.isNotEmpty).toList();
    if (parts.isEmpty) return '?';
    final first = parts.first.characters.first;
    final last = parts.length > 1 ? parts.last.characters.first : '';
    return (first + last).toUpperCase();
  }

  @override
  Widget build(BuildContext context) {
    final text = size >= 40 ? Theme.of(context).textTheme.titleSmall : Theme.of(context).textTheme.labelMedium;
    final dot = size >= 56
        ? 14.0
        : size >= 32
        ? 10.0
        : 8.0;
    // Their initials in their own colour, the same as on the web (by their id, or their name without one).
    final tone = BpmTokens.avatarToneOf(userId ?? name);
    final initials = Container(
      width: size,
      height: size,
      alignment: Alignment.center,
      decoration: BoxDecoration(color: tone.fill, shape: BoxShape.circle),
      child: Text(
        initialsOf(name),
        style: text?.copyWith(color: tone.ink, fontSize: size * 0.38),
      ),
    );
    final photos = AppServices.of(context).photos;
    return SizedBox(
      width: size,
      height: size,
      child: Stack(
        clipBehavior: Clip.none,
        children: [
          ListenableBuilder(
            listenable: photos,
            builder: (context, _) {
              final picture = photos.of(userId);
              if (picture == null) return initials;
              return ClipOval(
                child: Image.network(
                  picture.toString(),
                  width: size,
                  height: size,
                  fit: BoxFit.cover,
                  cacheWidth: (size * MediaQuery.devicePixelRatioOf(context)).round(),
                  // Until it comes, and if it cannot: the initials.
                  frameBuilder: (context, child, frame, _) => frame == null ? initials : child,
                  errorBuilder: (context, error, stack) => initials,
                ),
              );
            },
          ),
          if (presence != null)
            Positioned(
              right: -1,
              bottom: -1,
              child: PresenceDot(status: presence!, size: dot),
            ),
        ],
      ),
    );
  }
}

/// Presence as a dot (DESIGN.md "People"): green available, red with a bar busy, amber away, a hollow ring offline.
class PresenceDot extends StatelessWidget {
  const PresenceDot({super.key, required this.status, this.size = 10});
  final String status;
  final double size;

  @override
  Widget build(BuildContext context) {
    const colors = BpmTokens.presence;
    final fill = switch (status) {
      'Available' => colors.available,
      'Busy' => colors.busy,
      'Away' => colors.away,
      _ => Colors.white,
    };
    return Semantics(
      label: S.presence(status),
      child: Container(
        width: size,
        height: size,
        decoration: BoxDecoration(
          color: fill,
          shape: BoxShape.circle,
          border: Border.all(color: status == 'Offline' || fill == Colors.white ? colors.offlineRing : Colors.white, width: 1.5),
        ),
        child: status == 'Busy'
            ? Center(
                child: Container(width: size * 0.5, height: 1.5, color: Colors.white),
              )
            : null,
      ),
    );
  }
}

/// A thing (process, report, data list, channel, Timer, meeting): a rounded square with an icon.
class EntityAvatar extends StatelessWidget {
  const EntityAvatar({super.key, required this.icon, this.size = 40, this.neutral = false});
  final IconData icon;
  final double size;
  final bool neutral;

  @override
  Widget build(BuildContext context) {
    return Container(
      width: size,
      height: size,
      decoration: BoxDecoration(
        color: neutral ? BpmTokens.fill : BpmTokens.linkSoft,
        borderRadius: BorderRadius.circular(size <= 24 ? BpmTokens.radiusControl : BpmTokens.radiusCard),
      ),
      child: Icon(icon, size: size * 0.5, color: neutral ? BpmTokens.textBody : BpmTokens.link),
    );
  }
}

/// A list's eyebrow header (11 px uppercase, muted), with an optional action on the right.
class ListHeader extends StatelessWidget {
  const ListHeader(this.title, {super.key, this.action, this.onAction, this.trailing});
  final String title;
  final String? action;
  final VoidCallback? onAction;
  final Widget? trailing;

  @override
  Widget build(BuildContext context) {
    return Padding(
      padding: const EdgeInsets.fromLTRB(BpmTokens.edge, 20, BpmTokens.sm, BpmTokens.sm),
      child: Row(
        children: [
          Expanded(
            child: Semantics(header: true, child: Text(title.toUpperCase(), style: BpmTokens.of(context).section)),
          ),
          ?trailing,
          if (action != null) TextButton(onPressed: onAction, child: Text(action!)),
        ],
      ),
    );
  }
}

/// One sentence where a list has nothing (no illustrations), with an optional button.
class EmptyState extends StatelessWidget {
  const EmptyState(this.text, {super.key, this.action, this.onAction});
  final String text;
  final String? action;
  final VoidCallback? onAction;

  @override
  Widget build(BuildContext context) {
    return Padding(
      padding: const EdgeInsets.symmetric(horizontal: BpmTokens.edge, vertical: BpmTokens.xl),
      child: Column(
        mainAxisSize: MainAxisSize.min,
        children: [
          Text(
            text,
            textAlign: TextAlign.center,
            style: Theme.of(context).textTheme.bodyMedium?.copyWith(color: BpmTokens.textMuted),
          ),
          if (action != null) ...[const SizedBox(height: BpmTokens.md), OutlinedButton(onPressed: onAction, child: Text(action!))],
        ],
      ),
    );
  }
}

/// Busy, in a button's place or beside a row (DESIGN.md "Buttons": an 18 px spinner in the label's colour).
/// [light]: on a primary (brand) button.
class BpmSpinner extends StatelessWidget {
  const BpmSpinner({super.key, this.light = false});
  final bool light;

  @override
  Widget build(BuildContext context) =>
      SizedBox(width: 18, height: 18, child: CircularProgressIndicator(strokeWidth: 2, color: light ? Colors.white : BpmTokens.textStrong));
}

/// A failed load: the server's words and Try again.
class ErrorState extends StatelessWidget {
  const ErrorState(this.message, {super.key, this.onRetry});
  final String message;
  final VoidCallback? onRetry;

  @override
  Widget build(BuildContext context) {
    return Center(
      child: Padding(
        padding: const EdgeInsets.all(BpmTokens.xl),
        child: Column(
          mainAxisSize: MainAxisSize.min,
          children: [
            const Icon(Icons.error_outline_rounded, color: BpmTokens.error, size: 32),
            const SizedBox(height: BpmTokens.md),
            Text(message, textAlign: TextAlign.center, style: Theme.of(context).textTheme.bodyMedium),
            if (onRetry != null) ...[
              const SizedBox(height: BpmTokens.lg),
              OutlinedButton(onPressed: onRetry, child: const Text(S.tryAgain)),
            ],
          ],
        ),
      ),
    );
  }
}

/// A skeleton block (#E2E8F0), shown only when loading takes longer than 300 ms (SkeletonGate).
class SkeletonBox extends StatelessWidget {
  const SkeletonBox({super.key, this.width, this.height = 10});
  final double? width;
  final double height;

  @override
  Widget build(BuildContext context) => Container(
    width: width,
    height: height,
    decoration: BoxDecoration(color: BpmTokens.hairline, borderRadius: BorderRadius.circular(BpmTokens.radiusControl)),
  );
}

/// Skeleton cards for a list while it loads.
class SkeletonList extends StatefulWidget {
  const SkeletonList({super.key, this.cards = 4});
  final int cards;

  @override
  State<SkeletonList> createState() => _SkeletonListState();
}

class _SkeletonListState extends State<SkeletonList> {
  bool _shown = false;

  @override
  void initState() {
    super.initState();
    Future<void>.delayed(const Duration(milliseconds: 300), () {
      if (mounted) setState(() => _shown = true);
    });
  }

  @override
  Widget build(BuildContext context) {
    if (!_shown) return const SizedBox.shrink();
    return Semantics(
      label: 'Loading',
      child: ListView.separated(
        physics: const NeverScrollableScrollPhysics(),
        padding: const EdgeInsets.all(BpmTokens.edge),
        itemCount: widget.cards,
        separatorBuilder: (_, _) => const SizedBox(height: BpmTokens.md),
        itemBuilder: (_, _) => const BpmCard(
          child: Column(
            crossAxisAlignment: CrossAxisAlignment.start,
            children: [
              SkeletonBox(width: 120),
              SizedBox(height: BpmTokens.md),
              SkeletonBox(width: 220, height: 14),
              SizedBox(height: BpmTokens.md),
              SkeletonBox(width: 160),
            ],
          ),
        ),
      ),
    );
  }
}

/// Under the top bar: offline, reconnecting, or a server problem - one sentence and Try again.
class ConnectionStrip extends StatelessWidget {
  const ConnectionStrip(this.text, {super.key, this.onRetry, this.danger = false});
  final String text;
  final VoidCallback? onRetry;
  final bool danger;

  @override
  Widget build(BuildContext context) {
    final colors = BpmTokens.tones[danger ? Tone.danger : Tone.attention]!;
    return Container(
      constraints: const BoxConstraints(minHeight: 36),
      color: colors.fill,
      padding: const EdgeInsets.symmetric(horizontal: BpmTokens.edge),
      child: Row(
        children: [
          Expanded(
            child: Text(text, style: Theme.of(context).textTheme.bodySmall?.copyWith(color: colors.ink)),
          ),
          if (onRetry != null)
            TextButton(
              onPressed: onRetry,
              child: Text(S.tryAgain, style: Theme.of(context).textTheme.labelMedium?.copyWith(color: colors.ink)),
            ),
        ],
      ),
    );
  }
}

/// L2: a bar over the content (nearly opaque white) with a hairline toward the content.
class Frosted extends StatelessWidget {
  const Frosted({super.key, required this.child, this.top = true});
  final Widget child;

  /// The keyline is under the bar (a top bar) or above it (a bottom bar).
  final bool top;

  // No blur behind it (performance review, 2026-10-29): a blur is drawn again on every frame the content under it moves,
  // the heaviest thing while a list scrolls. A nearly opaque white with its keyline looks the same.
  @override
  Widget build(BuildContext context) {
    return DecoratedBox(
      decoration: BoxDecoration(
        color: BpmTokens.surface.withValues(alpha: 0.97),
        border: top
            ? const Border(bottom: BorderSide(color: BpmTokens.hairline))
            : const Border(top: BorderSide(color: BpmTokens.hairline)),
      ),
      child: child,
    );
  }
}
