import 'package:flutter/gestures.dart';
import 'package:flutter/material.dart';

import '../../api/models.g.dart';
import '../../app_services.dart';
import '../../l10n/strings.dart';
import '../bpm_tokens.dart';
import '../search_words.dart';
import 'basics.dart';

/// A piece of a text: words, a mention (by the person's Id) or a web address.
sealed class TextPart {
  const TextPart();
}

final class PlainPart extends TextPart {
  const PlainPart(this.text);
  final String text;
}

final class MentionPart extends TextPart {
  const MentionPart(this.personId);
  final String personId;
}

final class LinkPart extends TextPart {
  const LinkPart(this.address);
  final String address;
}

/// Mentions in a text - the one place for their rules, for chat messages and for tickets alike (the backend's
/// MessageText): a mention is kept as <@the person's Id> and shown with the name the server gives today; an address is
/// plain text turned into a link (the web's dom.ts linkedText: the mark that ends a sentence after it is not part of it).
/// Nothing is ever read as HTML. While a text is written, "@" followed by a name offers the people it matches; a chosen
/// name becomes <@Id> by the person chosen, never by a name looked up afterwards (two people may share a name).
class Mentions {
  Mentions._();

  static final pattern = RegExp(r'<@([0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{12})>');
  static final _address = RegExp(r'''\bhttps?://[^\s<>"']+''', caseSensitive: false);
  static final _sentenceEnd = RegExp(r'[.,;:!?)\]]+$');
  static final _space = RegExp(r'\s');

  /// The longest name typed after "@" that is still looked for.
  static const _longestQuery = 40;

  static List<TextPart> parts(String body) {
    final parts = <TextPart>[];
    var last = 0;
    for (final match in pattern.allMatches(body)) {
      if (match.start > last) _addWords(parts, body.substring(last, match.start));
      parts.add(MentionPart(match.group(1)!.toLowerCase()));
      last = match.end;
    }
    if (last < body.length) _addWords(parts, body.substring(last));
    return parts;
  }

  static void _addWords(List<TextPart> parts, String text) {
    var last = 0;
    for (final match in _address.allMatches(text)) {
      final address = match.group(0)!.replaceFirst(_sentenceEnd, '');
      if (match.start > last) parts.add(PlainPart(text.substring(last, match.start)));
      parts.add(LinkPart(address));
      last = match.start + address.length;
    }
    if (last < text.length) parts.add(PlainPart(text.substring(last)));
  }

  /// The names a text's mentions have today, by the person's Id (lower case).
  static Map<String, String> namesOf(List<PersonOptionDto> mentions) => {for (final p in mentions) p.id.toLowerCase(): p.name};

  /// The text with each mention as "@Name" - to copy it, or to edit it.
  static String plain(String body, List<PersonOptionDto> mentions) {
    final names = namesOf(mentions);
    return body.replaceAllMapped(pattern, (m) => '@${names[m.group(1)!.toLowerCase()] ?? S.someone}');
  }

  /// The text to send: each chosen "@Name" as <@Id>, the longest names first ("@Ali Can Demir" is not "@Ali Can").
  static String tokens(String text, Map<String, String> chosen) {
    var result = text;
    for (final name in chosen.keys.toList()..sort((a, b) => b.length.compareTo(a.length))) {
      result = result.split(name).join('<@${chosen[name]}>');
    }
    return result;
  }

  /// "@" being typed before the caret, at the start of a word: where it is and what follows it; null when there is
  /// none (or it is the "@" a person was just chosen for, [done]).
  static ({int at, String query})? typing(TextEditingValue value, {int done = -1}) {
    final caret = value.selection.baseOffset;
    if (caret < 0 || caret > value.text.length || !value.selection.isCollapsed) return null;
    final before = value.text.substring(0, caret);
    final at = before.lastIndexOf('@');
    if (at < 0 || at == done || (at > 0 && !_space.hasMatch(before[at - 1]))) return null;
    final query = before.substring(at + 1);
    if (query.contains('\n') || query.length > _longestQuery) return null;
    return (at: at, query: query);
  }

  /// Every word typed starts one of the name's words: "ay ka" finds "Ayşe Kaya".
  static bool matches(String name, String query) {
    final parts = searchFold(name).split(RegExp(r'\s+'));
    return searchWords(query).every((word) => parts.any((part) => part.startsWith(word)));
  }

  /// The text with "@Name " put where "@" was typed, and where the caret goes.
  static TextEditingValue choose(TextEditingValue value, int at, String name) {
    final text = '${value.text.substring(0, at)}@$name ${value.text.substring(value.selection.baseOffset)}';
    return TextEditingValue(
      text: text,
      selection: TextSelection.collapsed(offset: at + name.length + 2),
    );
  }
}

/// A text as people read it: a mention is an "@Name" chip - the reader's own in the attention tones - that opens the
/// person when [onMention] is given; an address is a link the app opens (Navigation.openUrl: the company's own pages as
/// their screens, anything else in the browser); the words a search found are bold; [suffix] ("(edited)") after it.
class MentionText extends StatefulWidget {
  const MentionText(this.body, {super.key, required this.mentions, this.suffix, this.found = const [], this.maxLines, this.onMention});

  final String body;
  final List<PersonOptionDto> mentions;
  final String? suffix;

  /// The words a search looked for: shown bold.
  final List<String> found;
  final int? maxLines;
  final void Function(String personId, String name)? onMention;

  @override
  State<MentionText> createState() => _MentionTextState();
}

class _MentionTextState extends State<MentionText> {
  var _links = <TapGestureRecognizer>[];

  @override
  void dispose() {
    _forget(_links);
    super.dispose();
  }

  static void _forget(List<TapGestureRecognizer> links) {
    for (final link in links) {
      link.dispose();
    }
  }

  @override
  Widget build(BuildContext context) {
    // The last drawing's links go once this one has replaced it (a tap may still be on its way to them).
    final old = _links;
    _links = [];
    WidgetsBinding.instance.addPostFrameCallback((_) => _forget(old));

    final services = AppServices.of(context);
    final theme = Theme.of(context);
    final style = theme.textTheme.bodyLarge!;
    final me = services.session.userId?.toLowerCase();
    final names = Mentions.namesOf(widget.mentions);
    final found = _foundWords();
    final spans = <InlineSpan>[];
    for (final part in Mentions.parts(widget.body)) {
      switch (part) {
        case PlainPart(:final text):
          spans.addAll(_withFound(text, found));
        case MentionPart(:final personId):
          final name = names[personId] ?? S.someone;
          spans.add(
            WidgetSpan(
              alignment: PlaceholderAlignment.baseline,
              baseline: TextBaseline.alphabetic,
              child: MentionChip(
                name: name,
                isMe: personId == me,
                onTap: widget.onMention == null ? null : () => widget.onMention!(personId, name),
              ),
            ),
          );
        case LinkPart(:final address):
          final url = Uri.tryParse(address);
          final link = TapGestureRecognizer()..onTap = url == null ? null : () => services.navigation.openUrl(url);
          _links.add(link);
          spans.add(
            TextSpan(
              text: address,
              recognizer: link,
              style: const TextStyle(color: BpmTokens.link, decoration: TextDecoration.underline, decorationColor: BpmTokens.link),
            ),
          );
      }
    }
    if (widget.suffix != null) spans.add(TextSpan(text: ' ${widget.suffix}', style: theme.textTheme.labelMedium));
    return Text.rich(
      TextSpan(style: style, children: spans),
      maxLines: widget.maxLines,
      overflow: widget.maxLines == null ? TextOverflow.clip : TextOverflow.ellipsis,
    );
  }

  RegExp? _foundWords() {
    final words = widget.found.where((w) => w.isNotEmpty).map(RegExp.escape).toList();
    return words.isEmpty ? null : RegExp(words.join('|'), caseSensitive: false);
  }

  static List<InlineSpan> _withFound(String text, RegExp? found) {
    if (found == null) return [TextSpan(text: text)];
    final spans = <InlineSpan>[];
    var last = 0;
    for (final match in found.allMatches(text)) {
      if (match.start > last) spans.add(TextSpan(text: text.substring(last, match.start)));
      spans.add(
        TextSpan(
          text: match.group(0),
          style: const TextStyle(fontWeight: FontWeight.w700, color: BpmTokens.textStrong),
        ),
      );
      last = match.end;
    }
    if (last < text.length) spans.add(TextSpan(text: text.substring(last)));
    return spans;
  }
}

/// "@Name" inside a text (DESIGN.md "Mention chip"): brand on the brand tint, the reader's own in the attention tones.
class MentionChip extends StatelessWidget {
  const MentionChip({super.key, required this.name, required this.isMe, this.onTap});
  final String name;
  final bool isMe;
  final VoidCallback? onTap;

  @override
  Widget build(BuildContext context) {
    final chip = DecoratedBox(
      decoration: BoxDecoration(
        color: isMe ? BpmTokens.attentionBg : BpmTokens.linkSoft,
        borderRadius: BorderRadius.circular(BpmTokens.radiusControl),
      ),
      child: Padding(
        padding: const EdgeInsets.symmetric(horizontal: BpmTokens.xs),
        child: Text(
          '@$name',
          style: Theme.of(
            context,
          ).textTheme.bodyLarge?.copyWith(color: isMe ? BpmTokens.attentionInk : BpmTokens.link, fontWeight: FontWeight.w600),
        ),
      ),
    );
    return Semantics(
      container: true,
      button: onTap != null,
      label: S.mentionOf(name),
      onTap: onTap,
      excludeSemantics: true,
      child: onTap == null ? chip : GestureDetector(onTap: onTap, child: chip),
    );
  }
}

/// Who may be mentioned, as a list shows them: the person's Id, name, a muted detail, their presence (null: not shown).
typedef MentionOption = ({String id, String name, String detail, String? presence});

/// The people matching what follows "@" (DESIGN.md: an L3 list over the box, five rows to see, the rest by scrolling).
class MentionList extends StatelessWidget {
  const MentionList({super.key, required this.people, required this.onChoose});
  final List<MentionOption> people;
  final ValueChanged<MentionOption> onChoose;

  static const rows = 5;

  @override
  Widget build(BuildContext context) {
    final text = Theme.of(context).textTheme;
    return Padding(
      padding: const EdgeInsets.fromLTRB(BpmTokens.sm, 0, BpmTokens.sm, BpmTokens.sm),
      child: Semantics(
        label: S.peopleToMention,
        container: true,
        child: DecoratedBox(
          decoration: BoxDecoration(
            color: BpmTokens.surface,
            borderRadius: BorderRadius.circular(BpmTokens.radiusCard),
            border: Border.all(color: BpmTokens.contour),
            boxShadow: BpmTokens.overlayShadow,
          ),
          child: ConstrainedBox(
            constraints: const BoxConstraints(maxHeight: BpmTokens.touch * rows),
            child: ListView(
              padding: EdgeInsets.zero,
              shrinkWrap: true,
              children: [
                for (final person in people)
                  InkWell(
                    onTap: () => onChoose(person),
                    child: ConstrainedBox(
                      constraints: const BoxConstraints(minHeight: BpmTokens.touch),
                      child: Padding(
                        padding: const EdgeInsets.symmetric(horizontal: BpmTokens.md),
                        child: Row(
                          children: [
                            PersonAvatar(name: person.name, userId: person.id, size: BpmTokens.xl, presence: person.presence),
                            const SizedBox(width: BpmTokens.md),
                            Flexible(
                              child: Text(person.name, maxLines: 1, overflow: TextOverflow.ellipsis, style: text.titleSmall),
                            ),
                            if (person.detail.isNotEmpty) ...[
                              const SizedBox(width: BpmTokens.sm),
                              Expanded(
                                child: Text(person.detail, maxLines: 1, overflow: TextOverflow.ellipsis, style: text.bodySmall),
                              ),
                            ],
                          ],
                        ),
                      ),
                    ),
                  ),
              ],
            ),
          ),
        ),
      ),
    );
  }
}

/// Who was chosen in a text being written: "@Name" → the person's Id. A ticket's description and comments keep one.
class MentionDraft {
  final _chosen = <String, String>{};

  /// People already in the text (an edited text's mentions): their names stay theirs.
  void know(List<PersonOptionDto> people) {
    for (final person in people) {
      if (person.id.isNotEmpty && person.name.isNotEmpty) _chosen['@${person.name}'] = person.id;
    }
  }

  void choose(String id, String name) => _chosen['@$name'] = id;

  /// The text to send, its mentions as <@Id>.
  String tokens(String text) => Mentions.tokens(text, _chosen);
}

/// "@" in a text being written (a ticket's editor): while a name is typed after it, the people it matches over the
/// keyboard ([MentionList]); a tap puts "@Name " in the text and the person in [draft]. The people are the server's.
class MentionPicker extends StatefulWidget {
  const MentionPicker({super.key, required this.controller, required this.people, required this.draft});
  final TextEditingController controller;
  final List<PersonOptionDto> people;
  final MentionDraft draft;

  @override
  State<MentionPicker> createState() => _MentionPickerState();
}

class _MentionPickerState extends State<MentionPicker> {
  /// The "@" a person was just chosen for: it does not open the list again.
  int _done = -1;

  @override
  Widget build(BuildContext context) {
    return ListenableBuilder(
      listenable: widget.controller,
      builder: (context, _) {
        final value = widget.controller.value;
        if (_done >= value.text.length || (_done >= 0 && value.text[_done] != '@')) _done = -1;
        final typing = Mentions.typing(value, done: _done);
        final found = typing == null
            ? const <PersonOptionDto>[]
            : widget.people.where((p) => Mentions.matches(p.name, typing.query)).take(MentionList.rows).toList();
        if (typing == null || found.isEmpty) return const SizedBox.shrink();
        return MentionList(
          people: [for (final p in found) (id: p.id, name: p.name, detail: p.detail, presence: null)],
          onChoose: (person) {
            widget.draft.choose(person.id, person.name);
            _done = typing.at;
            widget.controller.value = Mentions.choose(value, typing.at, person.name);
          },
        );
      },
    );
  }
}
