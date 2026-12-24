import 'package:flutter/material.dart';

import '../../l10n/strings.dart';
import '../bpm_tokens.dart';
import 'basics.dart';

/// The icons things are drawn with in their squares (DESIGN.md "Shapes"): a process, a report, a data list, the
/// Timer, a channel, a private channel, a meeting, a project, a ticket.
class EntityIcons {
  EntityIcons._();

  static const process = Icons.account_tree_rounded;
  static const report = Icons.bar_chart_rounded;
  static const dataList = Icons.table_chart_rounded;
  static const timer = Icons.schedule_rounded;
  static const channel = Icons.tag_rounded;
  static const privateChannel = Icons.lock_outline_rounded;
  static const meeting = Icons.videocam_rounded;
  static const project = Icons.view_kanban_rounded;
  static const ticket = Icons.task_alt_rounded;
}

/// A process in a list (DESIGN.md "Process row"): its square on the left (left out on a process's own page), the title
/// wrapping to two lines with the status pill top right, a metadata line and maybe more lines under it. The whole row
/// is one tap target and reads as one node.
class ProcessRow extends StatelessWidget {
  const ProcessRow({
    super.key,
    required this.title,
    this.pill,
    this.meta = '',
    this.lines = const [],
    this.icon = EntityIcons.process,
    this.onTap,
    this.onLongPress,
  });

  final String title;
  final Widget? pill;
  final String meta;
  final List<Widget> lines;

  /// Null: no square.
  final IconData? icon;
  final VoidCallback? onTap;
  final VoidCallback? onLongPress;

  @override
  Widget build(BuildContext context) {
    final text = Theme.of(context).textTheme;
    return MergeSemantics(
      child: InkWell(
        onTap: onTap,
        onLongPress: onLongPress,
        child: Padding(
          padding: const EdgeInsets.all(BpmTokens.md),
          child: Row(
            crossAxisAlignment: CrossAxisAlignment.start,
            children: [
              if (icon != null) ...[EntityAvatar(icon: icon!), const SizedBox(width: BpmTokens.md)],
              Expanded(
                child: Column(
                  crossAxisAlignment: CrossAxisAlignment.start,
                  children: [
                    Row(
                      crossAxisAlignment: CrossAxisAlignment.start,
                      children: [
                        Expanded(
                          child: Text(title, maxLines: 2, overflow: TextOverflow.ellipsis, style: text.titleSmall),
                        ),
                        if (pill != null) ...[const SizedBox(width: BpmTokens.sm), pill!],
                      ],
                    ),
                    if (meta.isNotEmpty) Text(meta, style: text.bodySmall),
                    for (final line in lines)
                      Padding(
                        padding: const EdgeInsets.only(top: BpmTokens.xs),
                        child: line,
                      ),
                  ],
                ),
              ),
            ],
          ),
        ),
      ),
    );
  }
}

/// A line under a title (DESIGN.md "Timeline" lines): an optional 16 px icon and a sentence, muted, in the body colour
/// or in a tone's ink (a timer in attention, a problem in danger).
class InfoLine extends StatelessWidget {
  const InfoLine(this.text, {super.key, this.icon, this.leading, this.tone, this.muted = true}) : span = null;

  /// A line with bold parts.
  const InfoLine.rich(InlineSpan this.span, {super.key, this.icon, this.leading, this.tone, this.muted = false}) : text = '';

  final String text;
  final InlineSpan? span;
  final IconData? icon;

  /// Something drawn before the text instead of the icon (a 20 px avatar).
  final Widget? leading;
  final Tone? tone;
  final bool muted;

  @override
  Widget build(BuildContext context) {
    final color = tone != null
        ? BpmTokens.tones[tone]!.ink
        : muted
        ? BpmTokens.textMuted
        : BpmTokens.textBody;
    final style = Theme.of(context).textTheme.bodySmall?.copyWith(color: color);
    return Row(
      crossAxisAlignment: CrossAxisAlignment.start,
      children: [
        if (leading != null) ...[leading!, const SizedBox(width: BpmTokens.sm)],
        if (icon != null && leading == null) ...[Icon(icon, size: BpmTokens.lg, color: color), const SizedBox(width: BpmTokens.xs)],
        Expanded(
          child: span == null ? Text(text, style: style) : Text.rich(span!, style: style),
        ),
      ],
    );
  }
}

/// The search field (DESIGN.md "Text field", search variant): a filled box with the search icon and no border, and a
/// clear button while it has text; its icons keep it at the 48 a finger needs.
class SearchField extends StatefulWidget {
  const SearchField({super.key, required this.hint, this.onChanged, this.onSubmitted, this.autofocus = false});

  final String hint;
  final ValueChanged<String>? onChanged;
  final ValueChanged<String>? onSubmitted;
  final bool autofocus;

  @override
  State<SearchField> createState() => _SearchFieldState();
}

class _SearchFieldState extends State<SearchField> {
  final _text = TextEditingController();

  @override
  void dispose() {
    _text.dispose();
    super.dispose();
  }

  @override
  Widget build(BuildContext context) {
    final edge = OutlineInputBorder(borderRadius: BorderRadius.circular(BpmTokens.radiusCard), borderSide: BorderSide.none);
    return TextField(
      controller: _text,
      autofocus: widget.autofocus,
      textInputAction: TextInputAction.search,
      onChanged: (value) {
        setState(() {});
        widget.onChanged?.call(value);
      },
      onSubmitted: widget.onSubmitted,
      decoration: InputDecoration(
        hintText: widget.hint,
        isDense: true,
        filled: true,
        fillColor: BpmTokens.fill,
        contentPadding: const EdgeInsets.symmetric(vertical: BpmTokens.sm),
        prefixIcon: const Icon(Icons.search_rounded, color: BpmTokens.textMuted),
        suffixIcon: _text.text.isEmpty
            ? null
            : IconButton(
                tooltip: S.clear,
                icon: const Icon(Icons.close_rounded),
                onPressed: () {
                  _text.clear();
                  setState(() {});
                  widget.onChanged?.call('');
                },
              ),
        border: edge,
        enabledBorder: edge,
        focusedBorder: edge,
      ),
    );
  }
}

/// A segmented chip (DESIGN.md "Segmented chips"): 32 high in a 48 target, white with a contour, or brand-tinted with
/// a brand edge when selected; a count after the label; an icon before or after it.
class FilterPill extends StatelessWidget {
  const FilterPill({
    super.key,
    required this.label,
    this.count,
    this.selected = false,
    this.onTap,
    this.leading,
    this.trailing,
    this.semanticsLabel,
  });

  final String label;
  final int? count;
  final bool selected;
  final VoidCallback? onTap;
  final IconData? leading;
  final Widget? trailing;
  final String? semanticsLabel;

  @override
  Widget build(BuildContext context) {
    final text = Theme.of(context).textTheme;
    final ink = selected ? BpmTokens.link : BpmTokens.textBody;
    final radius = BorderRadius.circular(BpmTokens.xxl);
    return Semantics(
      button: true,
      selected: selected,
      label: semanticsLabel ?? (count == null ? label : '$label, $count'),
      excludeSemantics: true,
      onTap: onTap,
      child: SizedBox(
        height: BpmTokens.touch,
        child: Center(
          child: Material(
            color: selected ? BpmTokens.linkSoft : BpmTokens.surface,
            shape: RoundedRectangleBorder(
              borderRadius: radius,
              side: BorderSide(color: selected ? BpmTokens.link : BpmTokens.contour),
            ),
            child: InkWell(
              borderRadius: radius,
              onTap: onTap,
              child: SizedBox(
                height: BpmTokens.xxl,
                child: Padding(
                  padding: const EdgeInsets.symmetric(horizontal: BpmTokens.md),
                  child: Row(
                    mainAxisSize: MainAxisSize.min,
                    children: [
                      if (leading != null) ...[Icon(leading, size: BpmTokens.lg, color: ink), const SizedBox(width: BpmTokens.xs)],
                      Text(label, softWrap: false, style: text.labelLarge?.copyWith(color: ink)),
                      if (count != null) ...[
                        const SizedBox(width: BpmTokens.xs),
                        Text(
                          '$count',
                          softWrap: false,
                          style: text.labelMedium?.copyWith(color: selected ? BpmTokens.link : BpmTokens.textMuted),
                        ),
                      ],
                      if (trailing != null) ...[const SizedBox(width: BpmTokens.xs), trailing!],
                    ],
                  ),
                ),
              ),
            ),
          ),
        ),
      ),
    );
  }
}

/// A button inside a card or a timeline item (DESIGN.md "Buttons", Compact): 36 to the eye, 48 to the finger; the
/// primary one only when the person can act.
class CompactButton extends StatelessWidget {
  const CompactButton({super.key, required this.label, required this.onPressed, this.icon, this.primary = false});

  final String label;
  final VoidCallback? onPressed;
  final IconData? icon;
  final bool primary;

  @override
  Widget build(BuildContext context) {
    final style = ButtonStyle(
      minimumSize: const WidgetStatePropertyAll(Size(0, BpmTokens.compactHeight)),
      padding: const WidgetStatePropertyAll(EdgeInsets.symmetric(horizontal: BpmTokens.md)),
      tapTargetSize: MaterialTapTargetSize.padded,
      iconSize: const WidgetStatePropertyAll(BpmTokens.lg),
    );
    final text = Text(label, maxLines: 1, overflow: TextOverflow.ellipsis);
    if (primary) {
      return icon == null
          ? FilledButton(style: style, onPressed: onPressed, child: text)
          : FilledButton.icon(style: style, onPressed: onPressed, icon: Icon(icon), label: text);
    }
    return icon == null
        ? OutlinedButton(style: style, onPressed: onPressed, child: text)
        : OutlinedButton.icon(style: style, onPressed: onPressed, icon: Icon(icon), label: text);
  }
}

/// The extended floating button (DESIGN.md "Extended FAB"): brand, 48 high, an icon and its label; only the icon while
/// the list goes down ([wide] false). Start new process on Home, New message in Chat - nowhere else.
class BpmFab extends StatelessWidget {
  const BpmFab({super.key, required this.icon, required this.label, required this.onPressed, this.wide = true});
  final IconData icon;
  final String label;
  final VoidCallback onPressed;
  final bool wide;

  @override
  Widget build(BuildContext context) {
    final tokens = BpmTokens.of(context);
    final radius = BorderRadius.circular(BpmTokens.touch / 2); // a pill, as every button
    return Semantics(
      button: true,
      label: label,
      onTap: onPressed,
      excludeSemantics: true,
      child: DecoratedBox(
        decoration: BoxDecoration(borderRadius: radius, boxShadow: BpmTokens.fabShadow(tokens.brand)),
        child: Material(
          color: tokens.brand,
          borderRadius: radius,
          clipBehavior: Clip.antiAlias,
          child: InkWell(
            onTap: onPressed,
            child: SizedBox(
              height: BpmTokens.touch,
              child: AnimatedSize(
                duration: MediaQuery.disableAnimationsOf(context) ? Duration.zero : const Duration(milliseconds: 200),
                child: Padding(
                  padding: EdgeInsets.symmetric(horizontal: wide ? BpmTokens.lg : BpmTokens.md),
                  child: Row(
                    mainAxisSize: MainAxisSize.min,
                    children: [
                      Icon(icon, color: Colors.white),
                      if (wide) ...[
                        const SizedBox(width: BpmTokens.sm),
                        Text(label, style: Theme.of(context).textTheme.labelLarge?.copyWith(color: Colors.white)),
                      ],
                    ],
                  ),
                ),
              ),
            ),
          ),
        ),
      ),
    );
  }
}
