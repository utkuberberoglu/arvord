import 'package:flutter/material.dart';

import '../api/models.g.dart';
import '../l10n/strings.dart';
import '../ui/ui.dart';
import 'chat_look.dart';
import 'chat_parts.dart';
import 'chat_strings.dart';

/// A conversation in the list (DESIGN.md "Conversation row"): its avatar (a person with their status), the name - bold
/// when unread, faded when muted - with Busy / Away in words, when its last message came; under it that message ("You:
/// …" when it is the reader's); the unread count, or "@N" for the unread ones that mention the reader.
class ConversationRow extends StatelessWidget {
  const ConversationRow({super.key, required this.item, this.presence, required this.onTap, this.onLongPress});
  final ChatChannelItemDto item;
  final String? presence;
  final VoidCallback onTap;
  final VoidCallback? onLongPress;

  @override
  Widget build(BuildContext context) {
    final text = Theme.of(context).textTheme;
    final unread = item.unread > 0 && !item.isMuted;
    final word = presence == 'Busy' || presence == 'Away' ? presence : null;
    final last = item.lastText.isEmpty ? null : (item.lastIsMine ? C.mine(item.lastText) : item.lastText);
    final count = item.mentions > 0
        ? ChatCount('@${item.mentions}', mention: true)
        : unread
        ? ChatCount(item.unread > 99 ? '99+' : '${item.unread}')
        : null;
    return Semantics(
      button: true,
      label: C.rowLabel(item.name, status: word, unread: unread ? item.unread : 0, mentions: item.mentions, muted: item.isMuted),
      onTap: onTap,
      onLongPress: onLongPress,
      excludeSemantics: true,
      child: Material(
        type: MaterialType.transparency,
        child: InkWell(
          onTap: onTap,
          onLongPress: onLongPress,
          child: Opacity(
            opacity: item.isMuted ? 0.6 : 1,
            child: ConstrainedBox(
              constraints: const BoxConstraints(minHeight: BpmTokens.touch + BpmTokens.sm),
              child: Padding(
                padding: const EdgeInsets.symmetric(horizontal: BpmTokens.md, vertical: BpmTokens.sm),
                child: Row(
                  children: [
                    ConversationAvatar(kind: item.kind, name: item.name, personId: item.personId, presence: presence),
                    const SizedBox(width: BpmTokens.md),
                    Expanded(
                      child: Column(
                        crossAxisAlignment: CrossAxisAlignment.start,
                        mainAxisSize: MainAxisSize.min,
                        children: [
                          // The name gives way; the time never wraps (DESIGN.md "Typography").
                          Row(
                            children: [
                              Expanded(
                                child: Row(
                                  children: [
                                    Flexible(
                                      child: Text(
                                        item.name,
                                        maxLines: 1,
                                        overflow: TextOverflow.ellipsis,
                                        style: text.titleSmall?.copyWith(fontWeight: unread ? FontWeight.w700 : null),
                                      ),
                                    ),
                                    if (word != null) ...[
                                      const SizedBox(width: BpmTokens.xs),
                                      Text(
                                        S.presence(word),
                                        style: text.labelMedium?.copyWith(color: word == 'Away' ? BpmTokens.attentionInk : null),
                                      ),
                                    ],
                                  ],
                                ),
                              ),
                              if (item.lastAt != null) ...[
                                const SizedBox(width: BpmTokens.sm),
                                Text(
                                  Format.when(item.lastAt),
                                  softWrap: false,
                                  style: text.labelMedium?.copyWith(color: unread ? BpmTokens.link : null),
                                ),
                              ],
                            ],
                          ),
                          if (last != null) Text(last, maxLines: 1, overflow: TextOverflow.ellipsis, style: text.bodySmall),
                        ],
                      ),
                    ),
                    if (item.isMuted) ...[
                      const SizedBox(width: BpmTokens.sm),
                      const Icon(Icons.notifications_off_outlined, size: 16, color: BpmTokens.textMuted),
                    ],
                    if (count != null) ...[const SizedBox(width: BpmTokens.sm), count],
                  ],
                ),
              ),
            ),
          ),
        ),
      ),
    );
  }
}

/// Someone to open a conversation with (People, Jump to): their status, name (Busy / Away in words) and position; a
/// wheel while the conversation is being opened.
class PersonRow extends StatelessWidget {
  const PersonRow({super.key, required this.person, required this.presence, this.busy = false, this.onTap});
  final PersonOptionDto person;
  final String presence;
  final bool busy;
  final VoidCallback? onTap;

  @override
  Widget build(BuildContext context) {
    final text = Theme.of(context).textTheme;
    final word = presence == 'Busy' || presence == 'Away' ? presence : null;
    return Semantics(
      button: true,
      label: C.rowLabel(person.name, status: S.presence(presence)),
      onTap: onTap,
      excludeSemantics: true,
      child: Material(
        type: MaterialType.transparency,
        child: InkWell(
          onTap: onTap,
          child: ConstrainedBox(
            constraints: const BoxConstraints(minHeight: BpmTokens.touch + BpmTokens.sm),
            child: Padding(
              padding: const EdgeInsets.symmetric(horizontal: BpmTokens.md, vertical: BpmTokens.sm),
              child: Row(
                children: [
                  PersonAvatar(name: person.name, userId: person.id, size: ChatLook.rowAvatar, presence: presence),
                  const SizedBox(width: BpmTokens.md),
                  Expanded(
                    child: Column(
                      crossAxisAlignment: CrossAxisAlignment.start,
                      mainAxisSize: MainAxisSize.min,
                      children: [
                        Row(
                          children: [
                            Flexible(
                              child: Text(person.name, maxLines: 1, overflow: TextOverflow.ellipsis, style: text.titleSmall),
                            ),
                            if (word != null) ...[
                              const SizedBox(width: BpmTokens.xs),
                              Text(
                                S.presence(word),
                                style: text.labelMedium?.copyWith(color: word == 'Away' ? BpmTokens.attentionInk : null),
                              ),
                            ],
                          ],
                        ),
                        if (person.detail.isNotEmpty)
                          Text(person.detail, maxLines: 1, overflow: TextOverflow.ellipsis, style: text.bodySmall),
                      ],
                    ),
                  ),
                  if (busy) const SizedBox.square(dimension: 20, child: CircularProgressIndicator(strokeWidth: 2)),
                ],
              ),
            ),
          ),
        ),
      ),
    );
  }
}
