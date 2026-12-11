import 'package:flutter/material.dart';
import 'package:flutter/services.dart';

import '../api/models.g.dart';
import '../l10n/strings.dart';
import '../ui/ui.dart';
import 'chat_strings.dart';

/// One thing to do to a message - a row of its long-press sheet and, the same, an action for a screen reader.
class MessageAction {
  const MessageAction(this.label, this.icon, this.run, {this.destructive = false});
  final String label;
  final IconData icon;
  final VoidCallback run;
  final bool destructive;
}

/// What can be done to a message, as the backend allows it: Reply in thread (a main flow), Copy text, Pin / Unpin (who can
/// write in the conversation), Edit and Delete (CanEdit: the person's own, still changeable). In an archived
/// conversation that is Copy text alone. The sheet and the screen reader read this one list.
class MessageMenu {
  const MessageMenu({
    required this.canWrite,
    this.canPin = true,
    this.onReply,
    required this.onPin,
    required this.onEdit,
    required this.onDelete,
  });

  final bool canWrite;

  /// A meeting's chat does not pin.
  final bool canPin;

  /// Null: no threads here (a thread itself, a meeting's chat).
  final ValueChanged<ChatMessageDto>? onReply;
  final ValueChanged<ChatMessageDto> onPin;
  final ValueChanged<ChatMessageDto> onEdit;
  final ValueChanged<ChatMessageDto> onDelete;

  List<MessageAction> of(BuildContext context, ChatMessageDto message) {
    if (message.isDeleted) return const [];
    final own = message.canEdit && canWrite;
    return [
      if (canWrite && onReply != null && message.parentId == null)
        MessageAction(C.replyInThread, Icons.forum_outlined, () => onReply!(message)),
      if (message.body.isNotEmpty) MessageAction(C.copyText, Icons.content_copy_rounded, () => _copy(context, message)),
      if (canWrite && canPin)
        MessageAction(
          message.isPinned ? C.unpin : C.pin,
          message.isPinned ? Icons.push_pin_rounded : Icons.push_pin_outlined,
          () => onPin(message),
        ),
      if (own && message.meeting == null) MessageAction(C.edit, Icons.edit_outlined, () => onEdit(message)),
      if (own) MessageAction(C.delete, Icons.delete_outline_rounded, () => onDelete(message), destructive: true),
    ];
  }

  static void _copy(BuildContext context, ChatMessageDto message) {
    Clipboard.setData(ClipboardData(text: Mentions.plain(message.body, message.mentions)));
    if (context.mounted) showSnack(context, S.copied, tone: Tone.success);
  }
}

/// A message's long-press sheet (EXPERIENCE.md §9): who wrote it and when, the reactions offered in one row (the
/// person's own marked; a tap gives or takes one back), then the actions.
Future<void> showMessageSheet(
  BuildContext context, {
  required ChatMessageDto message,
  required List<MessageAction> actions,
  required List<String> reactions,
  ValueChanged<String>? onReact,
}) {
  final mine = {
    for (final r in message.reactions)
      if (r.mine) r.emoji,
  };
  return showModalBottomSheet<void>(
    context: context,
    builder: (sheet) {
      final text = Theme.of(sheet).textTheme;
      void then(VoidCallback run) {
        Navigator.of(sheet).pop();
        run();
      }

      return SafeArea(
        child: Column(
          mainAxisSize: MainAxisSize.min,
          crossAxisAlignment: CrossAxisAlignment.stretch,
          children: [
            Padding(
              padding: const EdgeInsets.fromLTRB(BpmTokens.edge, 0, BpmTokens.edge, BpmTokens.sm),
              child: Text('${message.authorName} · ${Format.dateTime(message.createdAt)}', style: text.bodySmall),
            ),
            if (onReact != null && reactions.isNotEmpty)
              Padding(
                padding: const EdgeInsets.symmetric(horizontal: BpmTokens.md),
                child: Row(
                  children: [
                    for (final emoji in reactions)
                      Expanded(
                        child: _EmojiChoice(
                          emoji: emoji,
                          mine: mine.contains(emoji),
                          onTap: () => then(() {
                            HapticFeedback.selectionClick();
                            onReact(emoji);
                          }),
                        ),
                      ),
                  ],
                ),
              ),
            if (actions.isNotEmpty && onReact != null && reactions.isNotEmpty) const Divider(),
            for (final action in actions)
              ListTile(
                leading: Icon(action.icon, color: action.destructive ? BpmTokens.errorInk : BpmTokens.textMuted),
                title: Text(
                  action.label,
                  style: action.destructive ? text.titleSmall?.copyWith(color: BpmTokens.errorInk) : text.titleSmall,
                ),
                onTap: () => then(action.run),
              ),
          ],
        ),
      );
    },
  );
}

class _EmojiChoice extends StatelessWidget {
  const _EmojiChoice({required this.emoji, required this.mine, required this.onTap});
  final String emoji;
  final bool mine;
  final VoidCallback onTap;

  @override
  Widget build(BuildContext context) {
    return Semantics(
      button: true,
      selected: mine,
      label: C.reactWith(emoji),
      onTap: onTap,
      excludeSemantics: true,
      child: InkResponse(
        onTap: onTap,
        child: SizedBox(
          height: BpmTokens.touch,
          child: Center(
            child: DecoratedBox(
              decoration: BoxDecoration(color: mine ? BpmTokens.linkSoft : null, shape: BoxShape.circle),
              child: Padding(
                padding: const EdgeInsets.all(BpmTokens.sm),
                child: Text(emoji, style: Theme.of(context).textTheme.titleLarge),
              ),
            ),
          ),
        ),
      ),
    );
  }
}

/// "Delete this message? It cannot be undone." - true: delete it.
Future<bool> confirmDelete(BuildContext context) async =>
    await showDialog<bool>(
      context: context,
      builder: (dialog) => AlertDialog(
        title: const Text(C.deleteTitle),
        content: const Text(C.deleteAsk),
        actions: [
          OutlinedButton(onPressed: () => Navigator.of(dialog).pop(false), child: const Text(S.cancel)),
          FilledButton(
            style: FilledButton.styleFrom(backgroundColor: BpmTokens.error),
            onPressed: () => Navigator.of(dialog).pop(true),
            child: const Text(C.delete),
          ),
        ],
      ),
    ) ??
    false;
