import 'package:flutter/material.dart';

import '../l10n/strings.dart';
import '../ui/ui.dart';
import 'chat_look.dart';

/// A conversation as the screens name it in text: "#hr-team" for a public channel; a private channel and a direct
/// message by their name (the avatar beside it says which).
String channelLabel(String kind, String name) => kind == 'Public' ? '#$name' : name;

/// A conversation's avatar (DESIGN.md "Shapes": people round, things square): the person with their status for a
/// conversation of two, the assistant's picture for its conversation, people for a group, "#" for a channel, a lock for a
/// private one.
class ConversationAvatar extends StatelessWidget {
  const ConversationAvatar({
    super.key,
    required this.kind,
    required this.name,
    this.personId,
    this.presence,
    this.size = ChatLook.rowAvatar,
  });
  final String kind;
  final String name;

  /// The other person of a conversation of two (ChatChannelItemDto.personId).
  final String? personId;
  final String? presence;
  final double size;

  @override
  Widget build(BuildContext context) => switch (kind) {
    'Direct' when personId != null => PersonAvatar(name: name, userId: personId, size: size, presence: presence),
    'Direct' => EntityAvatar(icon: Icons.group_outlined, size: size, neutral: true),
    'Assistant' => PersonAvatar(name: name, userId: personId, size: size, presence: presence),
    'Private' => EntityAvatar(icon: EntityIcons.privateChannel, size: size, neutral: true),
    _ => EntityAvatar(icon: EntityIcons.channel, size: size, neutral: true),
  };
}

/// A conversation's count (DESIGN.md "Chat"): unread in the brand, "@3" - unread messages that mention the reader - in
/// red; white on the fill, with the badge's white ring.
class ChatCount extends StatelessWidget {
  const ChatCount(this.text, {super.key, this.mention = false});
  final String text;
  final bool mention;

  @override
  Widget build(BuildContext context) => Container(
    constraints: const BoxConstraints(minWidth: ChatLook.count),
    height: ChatLook.count,
    padding: const EdgeInsets.symmetric(horizontal: BpmTokens.xs + BpmTokens.xs / 2),
    alignment: Alignment.center,
    decoration: ShapeDecoration(color: mention ? BpmTokens.error : BpmTokens.navy, shape: const StadiumBorder()),
    child: Text(
      text,
      softWrap: false,
      style: Theme.of(context).textTheme.labelSmall?.copyWith(color: BpmTokens.surface, fontWeight: FontWeight.w700, height: 1),
    ),
  );
}

/// The search field (DESIGN.md "Text field" search variant): on the fill, no border, the search icon inside.
class ChatSearchField extends StatelessWidget {
  const ChatSearchField({super.key, required this.controller, required this.hint, this.onSubmitted, this.autofocus = false, this.focus});
  final TextEditingController controller;
  final String hint;
  final ValueChanged<String>? onSubmitted;
  final bool autofocus;
  final FocusNode? focus;

  @override
  Widget build(BuildContext context) {
    final none = OutlineInputBorder(borderRadius: BorderRadius.circular(BpmTokens.radiusCard), borderSide: BorderSide.none);
    return TextField(
      controller: controller,
      focusNode: focus,
      autofocus: autofocus,
      textInputAction: TextInputAction.search,
      onSubmitted: onSubmitted,
      decoration: InputDecoration(
        hintText: hint,
        filled: true,
        fillColor: BpmTokens.fill,
        prefixIcon: const Icon(Icons.search_rounded, color: BpmTokens.textMuted),
        suffixIcon: ListenableBuilder(
          listenable: controller,
          builder: (context, _) => controller.text.isEmpty
              ? const SizedBox.shrink()
              : IconButton(tooltip: S.close, onPressed: controller.clear, icon: const Icon(Icons.close_rounded)),
        ),
        border: none,
        enabledBorder: none,
        focusedBorder: none,
      ),
    );
  }
}

/// A floating pill over a feed (EXPERIENCE.md §9): "↓ 12 new messages", "↓ Jump to latest".
class FeedPill extends StatelessWidget {
  const FeedPill(this.label, {super.key, required this.onTap});
  final String label;
  final VoidCallback onTap;

  @override
  Widget build(BuildContext context) {
    final pill = DecoratedBox(
      decoration: const ShapeDecoration(
        color: BpmTokens.surface,
        shape: StadiumBorder(side: BorderSide(color: BpmTokens.contour)),
        shadows: BpmTokens.overlayShadow,
      ),
      child: SizedBox(
        height: ChatLook.pill,
        child: Padding(
          padding: const EdgeInsets.symmetric(horizontal: BpmTokens.md),
          child: Row(
            mainAxisSize: MainAxisSize.min,
            children: [
              Icon(Icons.arrow_downward_rounded, size: 16, color: BpmTokens.link),
              const SizedBox(width: BpmTokens.xs),
              Text(label, softWrap: false, style: Theme.of(context).textTheme.labelMedium?.copyWith(color: BpmTokens.link)),
            ],
          ),
        ),
      ),
    );
    return Semantics(
      button: true,
      label: label,
      onTap: onTap,
      excludeSemantics: true,
      child: GestureDetector(
        behavior: HitTestBehavior.opaque,
        onTap: onTap,
        child: SizedBox(
          height: BpmTokens.touch,
          child: Center(child: pill),
        ),
      ),
    );
  }
}

/// "Ayse Kaya is typing…" over the composer (DESIGN.md "Typing line"): three dots that breathe (still with reduce motion).
class TypingLine extends StatefulWidget {
  const TypingLine({super.key, required this.text});

  /// Null: nobody is typing (the line takes no room).
  final String? text;

  @override
  State<TypingLine> createState() => _TypingLineState();
}

class _TypingLineState extends State<TypingLine> with SingleTickerProviderStateMixin {
  late final _beat = AnimationController(vsync: this, duration: const Duration(milliseconds: 1200));

  @override
  void dispose() {
    _beat.dispose();
    super.dispose();
  }

  @override
  Widget build(BuildContext context) {
    final text = widget.text;
    final still = MediaQuery.disableAnimationsOf(context);
    if (text == null || still) {
      _beat.stop();
    } else if (!_beat.isAnimating) {
      _beat.repeat();
    }
    return AnimatedSize(
      duration: const Duration(milliseconds: 150),
      child: text == null
          ? const SizedBox(width: double.infinity)
          : Semantics(
              liveRegion: true,
              label: text,
              excludeSemantics: true,
              child: SizedBox(
                height: ChatLook.typingHeight,
                child: Padding(
                  padding: const EdgeInsets.symmetric(horizontal: BpmTokens.edgeThread),
                  child: Row(
                    children: [
                      for (var i = 0; i < 3; i++)
                        Padding(
                          padding: const EdgeInsets.only(right: BpmTokens.xs / 2),
                          child: FadeTransition(
                            opacity: still ? const AlwaysStoppedAnimation(1) : _dot(i),
                            child: const SizedBox.square(
                              dimension: BpmTokens.xs,
                              child: DecoratedBox(
                                decoration: BoxDecoration(color: BpmTokens.textMuted, shape: BoxShape.circle),
                              ),
                            ),
                          ),
                        ),
                      const SizedBox(width: BpmTokens.xs),
                      Expanded(
                        child: Text(text, maxLines: 1, overflow: TextOverflow.ellipsis, style: Theme.of(context).textTheme.bodySmall),
                      ),
                    ],
                  ),
                ),
              ),
            ),
    );
  }

  Animation<double> _dot(int i) => TweenSequence<double>([
    TweenSequenceItem(tween: Tween(begin: 0.3, end: 1), weight: 1),
    TweenSequenceItem(tween: Tween(begin: 1, end: 0.3), weight: 1),
  ]).animate(CurvedAnimation(parent: _beat, curve: Interval(i * 0.2, 0.6 + i * 0.2)));
}

/// A chat list's folding section header (DESIGN.md "List header", collapsible): the eyebrow, a chevron that turns, and
/// an optional action at the right.
class SectionHeader extends StatelessWidget {
  const SectionHeader({
    super.key,
    required this.title,
    required this.folded,
    required this.onToggle,
    this.trailing,
    this.foldLabel,
    this.unfoldLabel,
  });
  final String title;
  final bool folded;
  final VoidCallback onToggle;
  final Widget? trailing;
  final String? foldLabel;
  final String? unfoldLabel;

  @override
  Widget build(BuildContext context) => Padding(
    padding: const EdgeInsets.fromLTRB(BpmTokens.sm, BpmTokens.md, BpmTokens.sm, 0),
    child: Row(
      children: [
        Expanded(
          child: Semantics(
            button: true,
            header: true,
            expanded: !folded,
            label: folded ? unfoldLabel ?? title : foldLabel ?? title,
            onTap: onToggle,
            excludeSemantics: true,
            child: InkWell(
              onTap: onToggle,
              borderRadius: BorderRadius.circular(BpmTokens.radiusControl),
              child: ConstrainedBox(
                constraints: const BoxConstraints(minHeight: BpmTokens.touch),
                child: Row(
                  children: [
                    AnimatedRotation(
                      turns: folded ? -0.25 : 0,
                      duration: const Duration(milliseconds: 150),
                      child: const Icon(Icons.expand_more_rounded, size: 20, color: BpmTokens.textMuted),
                    ),
                    const SizedBox(width: BpmTokens.xs),
                    Text(title.toUpperCase(), style: BpmTokens.of(context).section),
                  ],
                ),
              ),
            ),
          ),
        ),
        ?trailing,
      ],
    ),
  );
}
