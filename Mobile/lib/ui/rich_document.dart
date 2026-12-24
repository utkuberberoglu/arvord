import 'dart:convert';

import 'widgets/mentions.dart';

/// A piece of a paragraph's or a heading's line.
sealed class RichInline {
  const RichInline();
}

/// Words, with their marks (b, i, s, u, code) and, when they are a link, its address.
final class RichRun extends RichInline {
  const RichRun(this.text, {this.marks = const {}, this.link});
  final String text;
  final Set<String> marks;
  final String? link;

  bool has(String mark) => marks.contains(mark);
}

/// A person mentioned (their Id, lower case): shown with the name the server gives today.
final class RichMention extends RichInline {
  const RichMention(this.personId);
  final String personId;
}

/// A line break inside a paragraph.
final class RichBreak extends RichInline {
  const RichBreak();
}

sealed class RichBlock {
  const RichBlock();
}

final class RichParagraph extends RichBlock {
  const RichParagraph(this.content);
  final List<RichInline> content;
}

final class RichHeading extends RichBlock {
  const RichHeading(this.level, this.content);

  /// 1 to 3.
  final int level;
  final List<RichInline> content;
}

final class RichListItem {
  const RichListItem(this.blocks, {this.checked = false});
  final List<RichBlock> blocks;

  /// Ticked (a check list's item).
  final bool checked;
}

final class RichList extends RichBlock {
  const RichList(this.style, this.items);

  /// bullet, number or check.
  final String style;
  final List<RichListItem> items;
}

final class RichQuote extends RichBlock {
  const RichQuote(this.blocks);
  final List<RichBlock> blocks;
}

final class RichCode extends RichBlock {
  const RichCode(this.text, {this.lang = ''});
  final String text;
  final String lang;
}

final class RichPanel extends RichBlock {
  const RichPanel(this.tone, this.blocks);

  /// info, note, success, warning or error.
  final String tone;
  final List<RichBlock> blocks;
}

final class RichRule extends RichBlock {
  const RichRule();
}

final class RichTable extends RichBlock {
  const RichTable(this.rows, {this.header = false});

  /// Its rows, each a list of cells, each cell its blocks.
  final List<List<List<RichBlock>>> rows;

  /// The first row is the header.
  final bool header;
}

/// A picture: one of the ticket's files, by its Id (lower case).
final class RichImage extends RichBlock {
  const RichImage(this.fileId);
  final String fileId;
}

/// The work tracker's rich text (a ticket's description and its comments) - the one reader of it in the app, for the
/// view and for the editor's question "is this plain text?" alike. Its form is the backend's (`RichText.cs`): a document
/// `{"v":1,"blocks":[...]}` - never HTML -, or a plain text (anything not starting with `{"v"`): paragraphs apart by an
/// empty line, a new line a line break, `<@Id>` a mention, a web address a link (the chat's rule, [Mentions.parts]).
/// A document that cannot be read is read as plain text, as the server does; a block this app does not know yet is
/// left out.
class RichDocument {
  const RichDocument(this.blocks);
  final List<RichBlock> blocks;

  /// The deepest a document's blocks go (the server's own limit; anything deeper is not drawn).
  static const _maxDepth = 6;
  static final _blankLine = RegExp(r'\n[ \t]*\n');

  /// Whether a stored text is a document; otherwise it is plain text, which the phone edits as it is.
  static bool isDocument(String text) => text.trimLeft().startsWith('{"v"');

  factory RichDocument.parse(String text) {
    if (isDocument(text)) {
      try {
        final json = jsonDecode(text);
        if (json is Map<String, dynamic>) return RichDocument(_blocks(json['blocks'], 1));
      } on FormatException {
        // not a document after all: plain text
      }
    }
    return RichDocument.plain(text);
  }

  /// A plain text: a paragraph per run of lines, a line break inside, its mentions and addresses.
  factory RichDocument.plain(String text) {
    final blocks = <RichBlock>[];
    for (final part in text.replaceAll('\r\n', '\n').trim().split(_blankLine)) {
      if (part.trim().isEmpty) continue;
      final content = <RichInline>[];
      final lines = part.split('\n');
      for (var i = 0; i < lines.length; i++) {
        if (i > 0) content.add(const RichBreak());
        for (final piece in Mentions.parts(lines[i])) {
          content.add(switch (piece) {
            PlainPart(:final text) => RichRun(text),
            MentionPart(:final personId) => RichMention(personId),
            LinkPart(:final address) => RichRun(address, link: address),
          });
        }
      }
      blocks.add(RichParagraph(content));
    }
    return RichDocument(blocks);
  }

  static List<RichBlock> _blocks(Object? node, int depth) {
    if (node is! List || depth > _maxDepth) return const [];
    return node.whereType<Map<String, dynamic>>().map((block) => _block(block, depth)).nonNulls.toList();
  }

  static RichBlock? _block(Map<String, dynamic> block, int depth) => switch (block['type']) {
    'paragraph' => RichParagraph(_inlines(block['content'])),
    'heading' => RichHeading(_level(block['level']), _inlines(block['content'])),
    'list' => RichList(_text(block['style']), [
      for (final item in _list(block['items']).whereType<Map<String, dynamic>>())
        RichListItem(_blocks(item['blocks'], depth + 1), checked: item['checked'] == true),
    ]),
    'quote' => RichQuote(_blocks(block['blocks'], depth + 1)),
    'code' => RichCode(_text(block['text']), lang: _text(block['lang'])),
    'panel' => RichPanel(_text(block['tone']), _blocks(block['blocks'], depth + 1)),
    'rule' => const RichRule(),
    'table' => RichTable(header: block['header'] == true, [
      for (final row in _list(block['rows']).whereType<List<dynamic>>())
        [for (final cell in row.whereType<Map<String, dynamic>>()) _blocks(cell['blocks'], depth + 1)],
    ]),
    'image' => RichImage(_text(block['file']).toLowerCase()),
    _ => null,
  };

  static List<RichInline> _inlines(Object? node) {
    final content = <RichInline>[];
    for (final inline in _list(node).whereType<Map<String, dynamic>>()) {
      final mention = inline['mention'];
      if (mention is String) {
        content.add(RichMention(mention.toLowerCase()));
      } else if (inline['br'] == true) {
        content.add(const RichBreak());
      } else {
        final text = _text(inline['text']);
        final marks = {for (final mark in _list(inline['marks'])) if (mark is String) mark};
        final link = inline['link'] is String ? inline['link'] as String : null;
        // A new line inside a run is a line break (the server writes them apart; an older text may not).
        final pieces = text.split('\n');
        for (var i = 0; i < pieces.length; i++) {
          if (i > 0) content.add(const RichBreak());
          if (pieces[i].isNotEmpty) content.add(RichRun(pieces[i], marks: marks, link: link));
        }
      }
    }
    return content;
  }

  static List<Object?> _list(Object? node) => node is List ? node : const [];
  static String _text(Object? node) => node is String ? node : '';
  /// A heading's level, 1 to 3.
  static int _level(Object? node) {
    final level = node is num ? node.toInt() : 1;
    return level < 1 ? 1 : (level > 3 ? 3 : level);
  }
}
