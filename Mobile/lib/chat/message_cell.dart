import 'package:flutter/material.dart';
import 'package:flutter/semantics.dart';
import 'package:flutter/services.dart';

import '../api/models.g.dart';
import '../app_services.dart';
import '../l10n/strings.dart';
import '../ui/ui.dart';
import 'chat_hub.dart';
import 'chat_look.dart';
import 'chat_strings.dart';
import 'message_files.dart';
import 'message_sheet.dart';
import 'person_sheet.dart';

/// One message, flat and full width like the web (DESIGN.md "Message cell" - no bubbles): the writer's initials, name
/// and time over a run of their messages (the rest of the run only the text), "Pinned", the text or the meeting's card,
/// the attachments, the reactions and "N replies". A message that mentions the reader sits on the mentioning tint with
/// an attention edge; one opened from a search or a push glows for a moment. It only draws: what a long press, a
/// reaction or the replies do is the caller's - which makes it the one cell for a conversation, a thread, a list of
/// hits and a meeting's chat.
class MessageCell extends StatelessWidget {
  const MessageCell({
    super.key,
    required this.message,
    this.startsGroup = true,
    this.highlighted = false,
    this.onLongPress,
    this.onReact,
    this.onAddReaction,
    this.onReplies,
    this.freshLinks,
    this.actions = const [],
    this.found = const [],
    this.footer,
  });

  final ChatMessageDto message;

  /// The first of a run by one writer: their initials, name and time are drawn.
  final bool startsGroup;
  final bool highlighted;
  final VoidCallback? onLongPress;

  /// Gives or takes back a reaction (null: the reader cannot react here).
  final ValueChanged<String>? onReact;
  final VoidCallback? onAddReaction;

  /// Opens the thread (null: no "N replies" link - a thread itself, a hit).
  final VoidCallback? onReplies;
  final FreshLinks? freshLinks;

  /// The long press's actions, offered to a screen reader too.
  final List<MessageAction> actions;

  /// The words a search found, bold.
  final List<String> found;

  /// Under the message: "Sending…", "Not sent · Retry".
  final Widget? footer;

  @override
  Widget build(BuildContext context) {
    final me = ChatHub.of(context).userId;
    final text = Theme.of(context).textTheme;
    final mentionsMe = !message.isDeleted && message.authorId != me && message.mentions.any((p) => p.id == me);
    final meeting = message.meeting;
    final content = <Widget>[
      if (startsGroup) _Heading(name: message.authorName, at: message.createdAt),
      if (message.isPinned && !message.isDeleted) const _PinnedMark(),
      if (message.isDeleted)
        Text(
          C.deleted,
          style: text.bodyMedium?.copyWith(fontStyle: FontStyle.italic, color: BpmTokens.textMuted),
        )
      else if (meeting != null)
        Padding(
          padding: const EdgeInsets.only(top: BpmTokens.xs),
          child: MeetingCard(meeting: meeting, startedBy: message.authorName, startedAt: message.createdAt),
        )
      else if (message.body.isNotEmpty)
        MentionText(
          message.body,
          mentions: message.mentions,
          suffix: message.isEdited ? S.edited : null,
          found: found,
          onMention: (personId, name) => showPersonSheet(context, personId: personId, name: name),
        ),
      if (!message.isDeleted && message.files.isNotEmpty) MessageFiles(message: message, freshLinks: freshLinks),
      if (!message.isDeleted && message.reactions.isNotEmpty)
        ReactionRow(reactions: message.reactions, onReact: onReact, onAdd: onAddReaction),
      if (onReplies != null && message.replyCount > 0)
        RepliesLink(count: message.replyCount, lastAt: message.lastReplyAt, onTap: onReplies!),
      ?footer,
    ];
    final edge = mentionsMe ? BpmTokens.edgeThread - ChatLook.mentionEdge : BpmTokens.edgeThread;
    final cell = Padding(
      padding: EdgeInsets.fromLTRB(edge, startsGroup ? BpmTokens.sm : 0, BpmTokens.edgeThread, BpmTokens.xs),
      child: Row(
        crossAxisAlignment: CrossAxisAlignment.start,
        children: [
          SizedBox(
            width: ChatLook.messageAvatar,
            child: startsGroup ? PersonAvatar(name: message.authorName, userId: message.authorId, size: ChatLook.messageAvatar) : null,
          ),
          const SizedBox(width: BpmTokens.sm),
          Expanded(
            child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: content),
          ),
        ],
      ),
    );
    // One node a screen reader reads as the message, with the long press's actions; what can be tapped inside stays its own.
    return Semantics(
      container: true,
      customSemanticsActions: {for (final action in actions) CustomSemanticsAction(label: action.label): action.run},
      // The ink goes over the tint, so a long press shows on a message that mentions the reader too.
      child: _Backdrop(
        mentionsMe: mentionsMe,
        highlighted: highlighted,
        child: Material(
          type: MaterialType.transparency,
          child: InkWell(
            onLongPress: onLongPress == null
                ? null
                : () {
                    HapticFeedback.selectionClick();
                    onLongPress!();
                  },
            child: cell,
          ),
        ),
      ),
    );
  }
}

/// The cell's ground: the mentioning tint and edge, and the glow of a message opened at (attention fading out).
class _Backdrop extends StatelessWidget {
  const _Backdrop({required this.mentionsMe, required this.highlighted, required this.child});
  final bool mentionsMe;
  final bool highlighted;
  final Widget child;

  static const _glowFor = Duration(seconds: 2);

  @override
  Widget build(BuildContext context) {
    final base = mentionsMe ? BpmTokens.mentioningRow : BpmTokens.mentioningRow.withValues(alpha: 0);
    final edge = mentionsMe
        ? const Border(
            left: BorderSide(color: BpmTokens.attention, width: ChatLook.mentionEdge),
          )
        : null;
    if (!highlighted) {
      return DecoratedBox(
        decoration: BoxDecoration(color: mentionsMe ? base : null, border: edge),
        child: child,
      );
    }
    return TweenAnimationBuilder<double>(
      tween: Tween(begin: 1, end: 0),
      duration: _glowFor,
      child: child,
      builder: (context, glow, child) => DecoratedBox(
        decoration: BoxDecoration(color: Color.lerp(base, BpmTokens.attentionBg, glow), border: edge),
        child: child,
      ),
    );
  }
}

class _Heading extends StatelessWidget {
  const _Heading({required this.name, required this.at});
  final String name;
  final DateTime at;

  @override
  Widget build(BuildContext context) {
    final text = Theme.of(context).textTheme;
    return Row(
      crossAxisAlignment: CrossAxisAlignment.baseline,
      textBaseline: TextBaseline.alphabetic,
      children: [
        Flexible(
          child: Text(name, maxLines: 1, overflow: TextOverflow.ellipsis, style: text.titleSmall),
        ),
        const SizedBox(width: BpmTokens.sm),
        Text(Format.time(at), softWrap: false, style: text.labelMedium),
      ],
    );
  }
}

class _PinnedMark extends StatelessWidget {
  const _PinnedMark();

  @override
  Widget build(BuildContext context) => Row(
    children: [
      const Icon(Icons.push_pin_outlined, size: 16, color: BpmTokens.textMuted),
      const SizedBox(width: BpmTokens.xs),
      Text(C.pinned, style: Theme.of(context).textTheme.labelMedium),
    ],
  );
}

/// A message's reactions (DESIGN.md "Reaction pill"): one pill per emoji with its count - the reader's own on the brand
/// tint with a brand edge -, a tap gives or takes it back, a long press says who; "+" adds another.
class ReactionRow extends StatelessWidget {
  const ReactionRow({super.key, required this.reactions, this.onReact, this.onAdd});
  final List<ChatReactionDto> reactions;
  final ValueChanged<String>? onReact;
  final VoidCallback? onAdd;

  @override
  Widget build(BuildContext context) => Wrap(
    spacing: BpmTokens.xs,
    children: [
      for (final reaction in reactions)
        _Pill(
          label: C.reaction(reaction.emoji, reaction.count, mine: reaction.mine),
          hint: onReact == null ? null : C.reactionHint(mine: reaction.mine),
          who: reaction.names.join(', '),
          mine: reaction.mine,
          onTap: onReact == null ? null : () => onReact!(reaction.emoji),
          child: _PillText(emoji: reaction.emoji, count: reaction.count, mine: reaction.mine),
        ),
      if (onAdd != null)
        _Pill(
          label: C.addReaction,
          mine: false,
          onTap: onAdd,
          child: const Icon(Icons.add_reaction_outlined, size: 16, color: BpmTokens.textMuted),
        ),
    ],
  );
}

class _PillText extends StatelessWidget {
  const _PillText({required this.emoji, required this.count, required this.mine});
  final String emoji;
  final int count;
  final bool mine;

  @override
  Widget build(BuildContext context) {
    final text = Theme.of(context).textTheme;
    return Row(
      mainAxisSize: MainAxisSize.min,
      children: [
        Text(emoji, style: text.bodyMedium),
        const SizedBox(width: BpmTokens.xs),
        Text(
          '$count',
          style: text.labelSmall?.copyWith(fontWeight: FontWeight.w700, color: mine ? BpmTokens.link : BpmTokens.textBody),
        ),
      ],
    );
  }
}

/// A pill 28 high in a 48 high place (DESIGN.md: small to the eye, 48 to the finger).
class _Pill extends StatelessWidget {
  const _Pill({required this.label, required this.mine, required this.child, this.hint, this.who, this.onTap});
  final String label;
  final String? hint;
  final String? who;
  final bool mine;
  final VoidCallback? onTap;
  final Widget child;

  @override
  Widget build(BuildContext context) {
    final shape = StadiumBorder(side: BorderSide(color: mine ? BpmTokens.link : BpmTokens.fill.withValues(alpha: 0)));
    final pill = SizedBox(
      height: BpmTokens.touch,
      child: Center(
        child: Material(
          color: mine ? BpmTokens.linkSoft : BpmTokens.fill,
          shape: shape,
          child: InkWell(
            customBorder: shape,
            onTap: onTap,
            child: SizedBox(
              height: ChatLook.reactionHeight,
              child: Padding(
                padding: const EdgeInsets.symmetric(horizontal: BpmTokens.sm),
                child: Center(widthFactor: 1, child: child),
              ),
            ),
          ),
        ),
      ),
    );
    return Semantics(
      container: true,
      button: true,
      label: label,
      hint: hint,
      onTap: onTap,
      excludeSemantics: true,
      child: who == null || who!.isEmpty ? pill : Tooltip(message: who!, child: pill),
    );
  }
}

/// "2 replies · Last reply 10:42" under a message of the main flow: opens its thread.
class RepliesLink extends StatelessWidget {
  const RepliesLink({super.key, required this.count, required this.lastAt, required this.onTap});
  final int count;
  final DateTime? lastAt;
  final VoidCallback onTap;

  @override
  Widget build(BuildContext context) {
    final text = Theme.of(context).textTheme;
    return Semantics(
      container: true,
      button: true,
      onTap: onTap,
      child: InkWell(
        onTap: onTap,
        borderRadius: BorderRadius.circular(BpmTokens.radiusControl),
        child: ConstrainedBox(
          constraints: const BoxConstraints(minHeight: BpmTokens.touch),
          child: Row(
            mainAxisSize: MainAxisSize.min,
            children: [
              Text(C.replies(count), style: text.labelMedium?.copyWith(color: BpmTokens.link)),
              if (lastAt != null) ...[
                const SizedBox(width: BpmTokens.sm),
                Flexible(
                  child: Text(C.lastReply(Format.when(lastAt)), maxLines: 1, overflow: TextOverflow.ellipsis, style: text.labelMedium),
                ),
              ],
            ],
          ),
        ),
      ),
    );
  }
}

/// A meeting's card (DESIGN.md "Meeting card"): while it is on, who started it and how long ago, who is in it, and Join
/// (the meeting screen: prejoin); once over, how long it was and how many came - no button.
class MeetingCard extends StatelessWidget {
  const MeetingCard({super.key, required this.meeting, required this.startedBy, required this.startedAt});
  final ChatMeetingDto meeting;
  final String startedBy;
  final DateTime startedAt;

  @override
  Widget build(BuildContext context) {
    final text = Theme.of(context).textTheme;
    final ended = meeting.isEnded;
    final detail = ended
        ? C.endedLine(Format.duration(Duration(minutes: meeting.minutes ?? 1)), meeting.attended)
        : C.startedBy(startedBy, Format.duration(DateTime.now().toUtc().difference(startedAt.toUtc())));
    return ConstrainedBox(
      constraints: const BoxConstraints(maxWidth: ChatLook.cardWidth),
      child: BpmCard(
        color: ended ? BpmTokens.surface : BpmTokens.linkTint6,
        child: Column(
          crossAxisAlignment: CrossAxisAlignment.stretch,
          children: [
            Row(
              children: [
                EntityAvatar(icon: EntityIcons.meeting, size: ChatLook.rowAvatar, neutral: ended),
                const SizedBox(width: BpmTokens.md),
                Expanded(
                  child: Column(
                    crossAxisAlignment: CrossAxisAlignment.start,
                    children: [
                      Text(ended ? C.meetingEnded : C.meeting, style: text.titleSmall),
                      Text(detail, style: text.bodySmall),
                    ],
                  ),
                ),
              ],
            ),
            if (!ended) ...[
              const SizedBox(height: BpmTokens.md),
              Row(
                children: [
                  Expanded(child: Faces(people: meeting.people)),
                  FilledButton(
                    style: ChatLook.compact,
                    onPressed: () => AppServices.of(context).navigation.openMeeting(meeting.id),
                    child: const Text(C.join),
                  ),
                ],
              ),
            ],
          ],
        ),
      ),
    );
  }
}

/// Up to four people's initials, overlapping, then "+N" - who is in a meeting.
class Faces extends StatelessWidget {
  const Faces({super.key, required this.people});
  final List<PersonOptionDto> people;

  static const _most = 4;

  @override
  Widget build(BuildContext context) {
    final text = Theme.of(context).textTheme;
    if (people.isEmpty) return Text(C.nobodyInside, style: text.bodySmall);
    final shown = people.take(_most).toList();
    final more = people.length - shown.length;
    const size = ChatLook.smallAvatar;
    const step = size * 0.75;
    Widget ringed(Widget face) => DecoratedBox(
      decoration: BoxDecoration(
        shape: BoxShape.circle,
        border: Border.all(color: BpmTokens.surface, width: 2),
      ),
      child: face,
    );
    final count = shown.length + (more > 0 ? 1 : 0);
    return Semantics(
      label: C.inside(people.map((p) => p.name).toList()),
      excludeSemantics: true,
      child: Align(
        alignment: Alignment.centerLeft,
        child: SizedBox(
          width: step * (count - 1) + size + 4,
          height: size + 4,
          child: Stack(
            children: [
              for (var i = 0; i < shown.length; i++)
                Positioned(
                  left: step * i,
                  child: ringed(PersonAvatar(name: shown[i].name, userId: shown[i].id, size: size)),
                ),
              if (more > 0)
                Positioned(
                  left: step * shown.length,
                  child: ringed(
                    Container(
                      width: size,
                      height: size,
                      alignment: Alignment.center,
                      decoration: const BoxDecoration(color: BpmTokens.fill, shape: BoxShape.circle),
                      child: Text('+$more', style: text.labelSmall?.copyWith(color: BpmTokens.textBody)),
                    ),
                  ),
                ),
            ],
          ),
        ),
      ),
    );
  }
}

/// A day's line across a conversation (DESIGN.md "Day separator"): "Today", "Yesterday", "Monday, 27 Oct".
class DaySeparator extends StatelessWidget {
  const DaySeparator(this.at, {super.key});
  final DateTime at;

  @override
  Widget build(BuildContext context) => Padding(
    padding: const EdgeInsets.symmetric(horizontal: BpmTokens.edgeThread, vertical: BpmTokens.md),
    child: Stack(
      alignment: Alignment.center,
      children: [
        const Divider(),
        DecoratedBox(
          decoration: const ShapeDecoration(
            color: BpmTokens.surface,
            shape: StadiumBorder(side: BorderSide(color: BpmTokens.hairline)),
          ),
          child: Padding(
            padding: const EdgeInsets.symmetric(horizontal: BpmTokens.md, vertical: BpmTokens.xs / 2),
            child: Text(Format.dayLine(at), style: Theme.of(context).textTheme.labelMedium),
          ),
        ),
      ],
    ),
  );
}

/// Where the messages not read yet begin (DESIGN.md "New-messages line"): a red line and "NEW".
class NewLine extends StatelessWidget {
  const NewLine({super.key});

  @override
  Widget build(BuildContext context) => Padding(
    padding: const EdgeInsets.symmetric(horizontal: BpmTokens.edgeThread, vertical: BpmTokens.sm),
    child: Row(
      children: [
        const Expanded(child: Divider(color: BpmTokens.error)),
        const SizedBox(width: BpmTokens.sm),
        Text(
          C.newLine.toUpperCase(),
          semanticsLabel: C.newLine,
          style: BpmTokens.of(context).pill.copyWith(color: BpmTokens.errorInk, fontWeight: FontWeight.w700),
        ),
      ],
    ),
  );
}
