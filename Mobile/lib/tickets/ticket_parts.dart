import 'dart:async';

import 'package:flutter/material.dart';
import 'package:flutter/semantics.dart';

import '../api/models.g.dart';
import '../l10n/strings.dart';
import '../ui/ui.dart';
import 'ticket_sheets.dart';
import 'tickets_strings.dart';

// The ticket screen's pieces: they draw what they are given; the screen (ticket_screen.dart) holds the ticket and
// sends the changes.

// DESIGN.md: a picture's thumbnail on a ticket.
const _thumb = Size(96, 72);

/// A ticket in a list (Home's My tickets, a project's tickets, search): its key and title, its status, a line under
/// them; one tap target, like a process row.
class TicketRow extends StatelessWidget {
  const TicketRow({
    super.key,
    required this.ticketKey,
    required this.title,
    required this.status,
    required this.category,
    this.meta = '',
    this.onTap,
  });

  final String ticketKey;
  final String title;
  final String status;
  final String category;
  final String meta;
  final VoidCallback? onTap;

  @override
  Widget build(BuildContext context) => ProcessRow(
    icon: EntityIcons.ticket,
    title: '$ticketKey · $title',
    pill: StatusPill(label: status, tone: BpmTokens.toneOfTicketCategory(category)),
    meta: meta,
    onTap: onTap,
  );
}

/// A section's content at the screen's edges.
class SectionPadding extends StatelessWidget {
  const SectionPadding({super.key, required this.child, this.top = 0});
  final Widget child;
  final double top;

  @override
  Widget build(BuildContext context) => Padding(padding: EdgeInsets.fromLTRB(BpmTokens.edge, top, BpmTokens.edge, 0), child: child);
}

/// The type and key, the title (a tap changes it for someone who may work), the status and the priority.
class TicketHeader extends StatelessWidget {
  const TicketHeader({super.key, required this.ticket, this.onEditTitle});
  final TicketDto ticket;
  final VoidCallback? onEditTitle;

  static IconData _iconOf(String kind) => switch (kind) {
    'Epic' => Icons.bolt_rounded,
    'SubTask' => Icons.subdirectory_arrow_right_rounded,
    _ => Icons.task_alt_rounded,
  };

  @override
  Widget build(BuildContext context) {
    final text = Theme.of(context).textTheme;
    final t = ticket;
    return Padding(
      padding: const EdgeInsets.fromLTRB(BpmTokens.edge, BpmTokens.lg, BpmTokens.edge, 0),
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.start,
        children: [
          Row(
            children: [
              Icon(_iconOf(t.kind), size: 16, color: BpmTokens.textMuted),
              const SizedBox(width: BpmTokens.xs),
              Flexible(child: Text([t.type, t.key].where((s) => s.isNotEmpty).join(' · '), style: text.labelMedium)),
            ],
          ),
          const SizedBox(height: BpmTokens.xs),
          Semantics(
            header: true,
            button: onEditTitle != null,
            hint: onEditTitle == null ? null : Tk.editTitle,
            child: InkWell(
              onTap: onEditTitle,
              borderRadius: BorderRadius.circular(BpmTokens.radiusControl),
              child: Text(t.title, style: text.headlineMedium),
            ),
          ),
          const SizedBox(height: BpmTokens.sm),
          Wrap(
            spacing: BpmTokens.md,
            runSpacing: BpmTokens.sm,
            crossAxisAlignment: WrapCrossAlignment.center,
            children: [
              StatusPill(label: t.status, tone: BpmTokens.toneOfTicketCategory(t.category)),
              if (t.priority.isNotEmpty)
                Row(
                  mainAxisSize: MainAxisSize.min,
                  children: [
                    const Icon(Icons.flag_outlined, size: 16, color: BpmTokens.textMuted),
                    const SizedBox(width: BpmTokens.xs),
                    Text(t.priority, style: text.labelLarge),
                  ],
                ),
            ],
          ),
        ],
      ),
    );
  }
}

/// A field: its label, its value and - when the person may change it, or it opens something - a chevron.
class FieldRow extends StatelessWidget {
  const FieldRow({super.key, required this.label, required this.value, this.lead, this.onTap, this.hint = Tk.change});
  final String label;
  final String value;
  final Widget? lead;
  final VoidCallback? onTap;
  final String hint;

  @override
  Widget build(BuildContext context) {
    final text = Theme.of(context).textTheme;
    return Semantics(
      button: onTap != null,
      label: '$label, $value',
      hint: onTap == null ? null : hint,
      excludeSemantics: true,
      onTap: onTap,
      child: InkWell(
        onTap: onTap,
        child: ConstrainedBox(
          constraints: const BoxConstraints(minHeight: BpmTokens.touch),
          child: Padding(
            padding: const EdgeInsets.fromLTRB(BpmTokens.lg, BpmTokens.sm, BpmTokens.sm, BpmTokens.sm),
            child: Row(
              children: [
                Expanded(flex: 2, child: Text(label, style: text.labelMedium)),
                Expanded(
                  flex: 5,
                  child: Row(
                    children: [
                      if (lead != null) ...[lead!, const SizedBox(width: BpmTokens.sm)],
                      Flexible(child: Text(value, style: text.bodyMedium)),
                    ],
                  ),
                ),
                if (onTap != null) const Icon(Icons.chevron_right_rounded, color: BpmTokens.textMuted),
              ],
            ),
          ),
        ),
      ),
    );
  }
}

/// A ticket under this one: its key and title, its type and assignee, its status.
class ChildRow extends StatelessWidget {
  const ChildRow({super.key, required this.ticket, required this.onTap});
  final TicketChildDto ticket;
  final VoidCallback onTap;

  @override
  Widget build(BuildContext context) {
    final text = Theme.of(context).textTheme;
    final c = ticket;
    final line = [c.type, c.ownerName].where((s) => s.isNotEmpty).join(' · ');
    return InkWell(
      onTap: onTap,
      child: ConstrainedBox(
        constraints: const BoxConstraints(minHeight: BpmTokens.touch),
        child: Padding(
          padding: const EdgeInsets.symmetric(horizontal: BpmTokens.md, vertical: BpmTokens.sm),
          child: Row(
            crossAxisAlignment: CrossAxisAlignment.start,
            children: [
              Expanded(
                child: Column(
                  crossAxisAlignment: CrossAxisAlignment.start,
                  children: [
                    Text('${c.key} · ${c.title}', maxLines: 2, overflow: TextOverflow.ellipsis, style: text.titleSmall),
                    if (line.isNotEmpty) Text(line, style: text.bodySmall),
                  ],
                ),
              ),
              const SizedBox(width: BpmTokens.sm),
              StatusPill(label: c.status, tone: BpmTokens.toneOfTicketCategory(c.category)),
            ],
          ),
        ),
      ),
    );
  }
}

/// A picture on the ticket: a thumbnail that opens it; its long press holds what may be done with it.
class PictureThumb extends StatelessWidget {
  const PictureThumb({super.key, required this.name, required this.address, required this.onOpen, this.actions = const []});
  final String name;
  final String address;
  final VoidCallback onOpen;
  final List<SheetAction> actions;

  @override
  Widget build(BuildContext context) {
    final radius = BorderRadius.circular(BpmTokens.radiusCard);
    final ratio = MediaQuery.devicePixelRatioOf(context);
    return Semantics(
      button: true,
      label: S.picture(name),
      customSemanticsActions: {for (final a in actions) CustomSemanticsAction(label: a.label): a.run},
      child: InkWell(
        onTap: onOpen,
        onLongPress: actions.isEmpty ? null : () => unawaited(showActions(context, actions)),
        borderRadius: radius,
        child: Container(
          width: _thumb.width,
          height: _thumb.height,
          foregroundDecoration: BoxDecoration(
            borderRadius: radius,
            border: Border.all(color: BpmTokens.hairline),
          ),
          child: ClipRRect(
            borderRadius: radius,
            child: Image.network(
              address,
              fit: BoxFit.cover,
              cacheWidth: (_thumb.width * ratio).round(),
              errorBuilder: (_, _, _) => const ColoredBox(
                color: BpmTokens.fill,
                child: Center(child: Icon(Icons.broken_image_outlined, color: BpmTokens.textMuted)),
              ),
            ),
          ),
        ),
      ),
    );
  }
}

/// The tile that adds pictures (camera or photos); a spinner while they go up.
class AddPictureTile extends StatelessWidget {
  const AddPictureTile({super.key, required this.busy, required this.onTap});
  final bool busy;
  final VoidCallback? onTap;

  @override
  Widget build(BuildContext context) {
    final radius = BorderRadius.circular(BpmTokens.radiusCard);
    return Semantics(
      button: true,
      label: Tk.addAttachment,
      excludeSemantics: true,
      onTap: onTap,
      child: Material(
        color: BpmTokens.surface,
        shape: RoundedRectangleBorder(
          borderRadius: radius,
          side: const BorderSide(color: BpmTokens.contour),
        ),
        child: InkWell(
          onTap: onTap,
          borderRadius: radius,
          child: SizedBox.fromSize(
            size: _thumb,
            child: Center(child: busy ? const BpmSpinner() : const Icon(Icons.add_a_photo_outlined, color: BpmTokens.textMuted)),
          ),
        ),
      ),
    );
  }
}

/// The ticket's files, as the pictures of its description and comments find them.
extension TicketRichFiles on TicketDto {
  List<RichFile> get richFiles => [for (final f in files) (id: f.id, name: f.name, url: f.url)];
}

/// A comment: who and when, its text (a document or plain text, with its mentions and the ticket's pictures),
/// "(edited)". The writer's long press holds Edit / Delete (also as screen reader actions). Lit up for a moment when the
/// screen was opened at it.
class CommentCell extends StatelessWidget {
  const CommentCell({
    super.key,
    required this.comment,
    required this.mentions,
    required this.highlighted,
    this.files = const [],
    this.actions = const [],
  });
  final TicketCommentDto comment;
  final List<PersonOptionDto> mentions;
  final List<RichFile> files;
  final bool highlighted;
  final List<SheetAction> actions;

  @override
  Widget build(BuildContext context) {
    final text = Theme.of(context).textTheme;
    final c = comment;
    final Widget cell = Padding(
      padding: const EdgeInsets.all(BpmTokens.md),
      child: Row(
        crossAxisAlignment: CrossAxisAlignment.start,
        children: [
          PersonAvatar(name: c.authorName, userId: c.authorId),
          const SizedBox(width: BpmTokens.md),
          Expanded(
            child: Column(
              crossAxisAlignment: CrossAxisAlignment.start,
              children: [
                Row(
                  children: [
                    Flexible(child: Text(c.authorName, style: text.titleSmall)),
                    const SizedBox(width: BpmTokens.sm),
                    Text(Format.when(c.createdAt), softWrap: false, style: text.labelMedium),
                  ],
                ),
                const SizedBox(height: BpmTokens.xs),
                RichTextView(c.body, mentions: mentions, files: files, suffix: c.updatedAt == null ? null : S.edited),
              ],
            ),
          ),
        ],
      ),
    );
    final pressable = actions.isEmpty ? cell : InkWell(onLongPress: () => unawaited(showActions(context, actions)), child: cell);
    return Semantics(
      customSemanticsActions: {for (final a in actions) CustomSemanticsAction(label: a.label): a.run},
      child: !highlighted
          ? pressable
          : TweenAnimationBuilder<double>(
              tween: Tween(begin: 1, end: 0),
              duration: const Duration(seconds: 2),
              builder: (_, glow, child) => ColoredBox(color: Color.lerp(BpmTokens.surface, BpmTokens.attentionBg, glow)!, child: child),
              child: pressable,
            ),
    );
  }
}

/// "Add a comment…": looks like the field it becomes - the composer, with the @ picker.
class AddCommentField extends StatelessWidget {
  const AddCommentField({super.key, required this.onTap});
  final VoidCallback onTap;

  @override
  Widget build(BuildContext context) {
    final radius = BorderRadius.circular(BpmTokens.radiusControl);
    return Semantics(
      button: true,
      label: Tk.addComment,
      excludeSemantics: true,
      onTap: onTap,
      child: Material(
        color: BpmTokens.surface,
        shape: RoundedRectangleBorder(
          borderRadius: radius,
          side: const BorderSide(color: BpmTokens.contour),
        ),
        child: InkWell(
          onTap: onTap,
          borderRadius: radius,
          child: Container(
            constraints: const BoxConstraints(minHeight: BpmTokens.touch),
            alignment: Alignment.centerLeft,
            padding: const EdgeInsets.symmetric(horizontal: BpmTokens.md),
            child: Text(Tk.addComment, style: Theme.of(context).textTheme.bodyLarge?.copyWith(color: BpmTokens.textMuted)),
          ),
        ),
      ),
    );
  }
}

/// "History · 12", folded at first; a tap opens it.
class HistoryHeader extends StatelessWidget {
  const HistoryHeader({super.key, required this.count, required this.open, required this.onTap});
  final int count;
  final bool open;
  final VoidCallback onTap;

  @override
  Widget build(BuildContext context) {
    return Padding(
      padding: const EdgeInsets.only(top: BpmTokens.md),
      child: Semantics(
        button: true,
        expanded: open,
        child: InkWell(
          onTap: onTap,
          child: ConstrainedBox(
            constraints: const BoxConstraints(minHeight: BpmTokens.touch),
            child: Padding(
              padding: const EdgeInsets.only(left: BpmTokens.edge, right: BpmTokens.md),
              child: Row(
                children: [
                  Expanded(child: Text(Tk.history(count).toUpperCase(), style: BpmTokens.of(context).section)),
                  AnimatedRotation(
                    turns: open ? 0.5 : 0,
                    duration: const Duration(milliseconds: 200),
                    child: const Icon(Icons.expand_more_rounded, color: BpmTokens.textMuted),
                  ),
                ],
              ),
            ),
          ),
        ),
      ),
    );
  }
}

/// One save in the history: "Gul Mudur changed Status: To do → In progress" (the values are the server's), and when.
class HistoryEntry extends StatelessWidget {
  const HistoryEntry(this.entry, {super.key});
  final TicketHistoryDto entry;

  @override
  Widget build(BuildContext context) {
    final text = Theme.of(context).textTheme;
    final who = TextSpan(text: entry.who, style: text.titleSmall);
    final lines = <List<InlineSpan>>[
      if (entry.opened)
        [who, const TextSpan(text: Tk.openedIt)]
      else
        for (final item in entry.items)
          item.textOnly
              ? [who, const TextSpan(text: Tk.changedThe), TextSpan(text: item.field, style: text.titleSmall)]
              : [
                  who,
                  const TextSpan(text: Tk.changed),
                  TextSpan(text: item.field, style: text.titleSmall),
                  TextSpan(text: Tk.fromTo(item.from, item.to)),
                ],
    ];
    return Padding(
      padding: const EdgeInsets.all(BpmTokens.md),
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.start,
        children: [
          for (final line in lines) Text.rich(TextSpan(style: text.bodyMedium, children: line)),
          const SizedBox(height: BpmTokens.xs),
          Text(Format.dateTime(entry.at), style: text.labelMedium),
        ],
      ),
    );
  }
}

/// A linked ticket: how it relates ("blocks", "is blocked by"), its key and title, its status; a tap opens it, the long
/// press holds Remove for someone who may work.
class LinkRow extends StatelessWidget {
  const LinkRow({super.key, required this.link, required this.onTap, this.actions = const []});
  final TicketLinkDto link;
  final VoidCallback onTap;
  final List<SheetAction> actions;

  @override
  Widget build(BuildContext context) {
    final text = Theme.of(context).textTheme;
    final l = link;
    return Semantics(
      customSemanticsActions: {for (final a in actions) CustomSemanticsAction(label: a.label): a.run},
      child: InkWell(
        onTap: onTap,
        onLongPress: actions.isEmpty ? null : () => unawaited(showActions(context, actions)),
        child: ConstrainedBox(
          constraints: const BoxConstraints(minHeight: BpmTokens.touch),
          child: Padding(
            padding: const EdgeInsets.symmetric(horizontal: BpmTokens.md, vertical: BpmTokens.sm),
            child: Row(
              crossAxisAlignment: CrossAxisAlignment.start,
              children: [
                Expanded(
                  child: Column(
                    crossAxisAlignment: CrossAxisAlignment.start,
                    children: [
                      Text(l.phrase, style: text.labelMedium),
                      Text('${l.key} · ${l.title}', maxLines: 2, overflow: TextOverflow.ellipsis, style: text.titleSmall),
                    ],
                  ),
                ),
                const SizedBox(width: BpmTokens.sm),
                StatusPill(label: l.status, tone: BpmTokens.toneOfTicketCategory(l.category)),
              ],
            ),
          ),
        ),
      ),
    );
  }
}

/// A process started from the ticket: its number and name, its status; a tap opens its flow.
class ProcessLinkRow extends StatelessWidget {
  const ProcessLinkRow({super.key, required this.process, required this.onTap});
  final TicketProcessDto process;
  final VoidCallback onTap;

  @override
  Widget build(BuildContext context) {
    final text = Theme.of(context).textTheme;
    return InkWell(
      onTap: onTap,
      child: ConstrainedBox(
        constraints: const BoxConstraints(minHeight: BpmTokens.touch),
        child: Padding(
          padding: const EdgeInsets.symmetric(horizontal: BpmTokens.md, vertical: BpmTokens.sm),
          child: Row(
            children: [
              Expanded(
                child: Column(
                  crossAxisAlignment: CrossAxisAlignment.start,
                  children: [
                    Text(process.name, maxLines: 2, overflow: TextOverflow.ellipsis, style: text.titleSmall),
                    Text(S.processNo(process.number), style: text.bodySmall),
                  ],
                ),
              ),
              const SizedBox(width: BpmTokens.sm),
              StatusPill.status(process.status),
            ],
          ),
        ),
      ),
    );
  }
}

/// The time logged against the estimate: a bar that turns red past it (none without either).
class TimeBar extends StatelessWidget {
  const TimeBar({super.key, required this.estimateMinutes, required this.spentMinutes, required this.label});
  final int estimateMinutes;
  final int spentMinutes;
  final String label;

  @override
  Widget build(BuildContext context) {
    final whole = [estimateMinutes, spentMinutes, 1].reduce((a, b) => a > b ? a : b);
    final over = estimateMinutes > 0 && spentMinutes > estimateMinutes;
    return Semantics(
      label: label,
      child: ClipRRect(
        borderRadius: BorderRadius.circular(BpmTokens.radiusControl),
        child: LinearProgressIndicator(
          value: spentMinutes / whole,
          minHeight: BpmTokens.sm,
          backgroundColor: BpmTokens.fill,
          color: over ? BpmTokens.error : BpmTokens.done,
        ),
      ),
    );
  }
}

/// Time someone logged: who, how long and on which day, the note; its long press holds Remove when they may.
class WorklogCell extends StatelessWidget {
  const WorklogCell({super.key, required this.worklog, this.actions = const []});
  final TicketWorklogDto worklog;
  final List<SheetAction> actions;

  @override
  Widget build(BuildContext context) {
    final text = Theme.of(context).textTheme;
    final w = worklog;
    final Widget cell = Padding(
      padding: const EdgeInsets.all(BpmTokens.md),
      child: Row(
        crossAxisAlignment: CrossAxisAlignment.start,
        children: [
          PersonAvatar(name: w.userName, userId: w.userId),
          const SizedBox(width: BpmTokens.md),
          Expanded(
            child: Column(
              crossAxisAlignment: CrossAxisAlignment.start,
              children: [
                Row(
                  children: [
                    Flexible(child: Text(Tk.loggedTime(w.userName, w.duration), style: text.titleSmall)),
                    const SizedBox(width: BpmTokens.sm),
                    Text(Format.day(w.startedAt), softWrap: false, style: text.labelMedium),
                  ],
                ),
                if (w.note.isNotEmpty) ...[const SizedBox(height: BpmTokens.xs), Text(w.note, style: text.bodyMedium)],
              ],
            ),
          ),
        ],
      ),
    );
    return Semantics(
      customSemanticsActions: {for (final a in actions) CustomSemanticsAction(label: a.label): a.run},
      child: actions.isEmpty ? cell : InkWell(onLongPress: () => unawaited(showActions(context, actions)), child: cell),
    );
  }
}
