import 'package:flutter/gestures.dart';
import 'package:flutter/material.dart';

import '../../api/models.g.dart';
import '../../app_services.dart';
import '../../l10n/strings.dart';
import '../bpm_tokens.dart';
import '../rich_document.dart';
import 'mentions.dart';
import 'picture_viewer.dart';

/// A file a rich text's picture may show: one of the ticket's files (its link is the server's, as the ticket gives it).
typedef RichFile = ({String id, String name, String url});

/// A ticket's description or comment as people read it - a document or a plain text, read by [RichDocument] - drawn
/// with Flutter's own widgets (nothing is read as HTML). Paragraphs and headings are one rich line each (bold, italic,
/// struck, underlined, code; a link opens through Navigation.openUrl, a mention is the chat's "@Name" chip - the reader's
/// own in the attention tones); lists are indented with their bullets, numbers or (read only) ticks; a quote has a bar
/// on its left; code is monospace on a tinted box that scrolls sideways; a panel is a box in its tone; a table scrolls
/// sideways; a picture is the ticket's file, opened full screen by a tap - one no longer on the ticket says
/// "Image removed". [suffix] ("(edited)") follows the last paragraph.
class RichTextView extends StatefulWidget {
  const RichTextView(this.text, {super.key, required this.mentions, this.files = const [], this.meId, this.suffix});

  /// The text as it is stored.
  final String text;

  /// The names the text's mentions have today.
  final List<PersonOptionDto> mentions;
  final List<RichFile> files;

  /// The reader, whose mentions stand out; the signed-in person when not given.
  final String? meId;
  final String? suffix;

  @override
  State<RichTextView> createState() => _RichTextViewState();
}

class _RichTextViewState extends State<RichTextView> {
  late RichDocument _document = RichDocument.parse(widget.text);
  var _links = <TapGestureRecognizer>[];

  @override
  void didUpdateWidget(RichTextView old) {
    super.didUpdateWidget(old);
    if (old.text != widget.text) _document = RichDocument.parse(widget.text);
  }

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
    final draw = _Draw(
      context,
      services: services,
      me: (widget.meId ?? services.session.userId)?.toLowerCase(),
      names: Mentions.namesOf(widget.mentions),
      files: {for (final file in widget.files) file.id.toLowerCase(): file},
      links: _links,
    );
    return draw.blocks(_document.blocks, Theme.of(context).textTheme.bodyLarge!, suffix: widget.suffix);
  }
}

/// One drawing of a document: what every block needs to be drawn, and the blocks' widgets.
class _Draw {
  _Draw(this.context, {required this.services, required this.me, required this.names, required this.files, required this.links})
    : text = Theme.of(context).textTheme;

  final BuildContext context;
  final AppServices services;
  final String? me;
  final Map<String, String> names;
  final Map<String, RichFile> files;
  final List<TapGestureRecognizer> links;
  final TextTheme text;

  Widget blocks(List<RichBlock> blocks, TextStyle style, {String? suffix}) {
    final last = blocks.isEmpty ? null : blocks.last;
    final children = [
      for (final b in blocks) block(b, style, suffix: identical(b, last) ? suffix : null),
      if (suffix != null && last is! RichParagraph) Text(suffix, style: text.labelMedium),
    ];
    if (children.isEmpty) return const SizedBox.shrink();
    if (children.length == 1) return children.single;
    return Column(crossAxisAlignment: CrossAxisAlignment.stretch, spacing: BpmTokens.md, children: children);
  }

  Widget block(RichBlock b, TextStyle style, {String? suffix}) => switch (b) {
    RichParagraph(:final content) => line(content, style, suffix: suffix),
    RichHeading(:final level, :final content) => Semantics(header: true, child: line(content, _heading(level))),
    RichList() => list(b, style),
    RichQuote(blocks: final inner) => quote(inner, style),
    RichCode() => code(b),
    RichPanel() => panel(b, style),
    RichRule() => const Divider(height: BpmTokens.lg, color: BpmTokens.hairline),
    RichTable() => table(b, style),
    RichImage(:final fileId) => image(fileId),
  };

  TextStyle _heading(int level) => switch (level) {
    1 => text.titleLarge!,
    2 => text.titleMedium!,
    _ => text.titleSmall!,
  };

  // ---- A line of text -------------------------------------------------------------------------------------------

  Widget line(List<RichInline> content, TextStyle style, {String? suffix}) => Text.rich(
    TextSpan(
      style: style,
      children: [
        for (final inline in content) span(inline),
        if (suffix != null) TextSpan(text: ' $suffix', style: text.labelMedium),
      ],
    ),
  );

  InlineSpan span(RichInline inline) => switch (inline) {
    RichBreak() => const TextSpan(text: '\n'),
    RichMention(:final personId) => WidgetSpan(
      alignment: PlaceholderAlignment.baseline,
      baseline: TextBaseline.alphabetic,
      child: MentionChip(name: names[personId] ?? S.someone, isMe: personId == me),
    ),
    RichRun() => run(inline),
  };

  TextSpan run(RichRun r) {
    final address = r.link == null ? null : Uri.tryParse(r.link!);
    TapGestureRecognizer? tap;
    if (address != null) {
      tap = TapGestureRecognizer()..onTap = () => services.navigation.openUrl(address);
      links.add(tap);
    }
    final code = r.has('code');
    final lines = [
      if (r.has('s')) TextDecoration.lineThrough,
      if (r.has('u') || address != null) TextDecoration.underline,
    ];
    return TextSpan(
      text: r.text,
      recognizer: tap,
      style: TextStyle(
        fontWeight: r.has('b') ? FontWeight.w700 : null,
        fontStyle: r.has('i') ? FontStyle.italic : null,
        decoration: lines.isEmpty ? null : TextDecoration.combine(lines),
        decorationColor: address != null ? BpmTokens.link : null,
        color: address != null ? BpmTokens.link : null,
        fontFamily: code ? BpmTokens.monoFamily : null,
        fontFamilyFallback: code ? BpmTokens.monoFallback : null,
        backgroundColor: code ? BpmTokens.codeFill : null,
      ),
    );
  }

  // ---- Blocks ---------------------------------------------------------------------------------------------------

  Widget list(RichList l, TextStyle style) => Column(
    crossAxisAlignment: CrossAxisAlignment.stretch,
    spacing: BpmTokens.xs,
    children: [
      for (final (index, item) in l.items.indexed)
        Row(
          crossAxisAlignment: CrossAxisAlignment.start,
          children: [
            ConstrainedBox(
              constraints: const BoxConstraints(minWidth: BpmTokens.listMarkerWidth),
              child: Padding(padding: const EdgeInsets.only(right: BpmTokens.xs), child: _marker(l.style, index, item, style)),
            ),
            Expanded(child: blocks(item.blocks, style)),
          ],
        ),
    ],
  );

  Widget _marker(String listStyle, int index, RichListItem item, TextStyle style) => switch (listStyle) {
    // Read only: a ticked box is changed on the web.
    'check' => Checkbox(
      value: item.checked,
      onChanged: null,
      visualDensity: const VisualDensity(horizontal: VisualDensity.minimumDensity, vertical: VisualDensity.minimumDensity),
      materialTapTargetSize: MaterialTapTargetSize.shrinkWrap,
    ),
    'number' => Text('${index + 1}.', style: style),
    _ => Text('•', style: style),
  };

  Widget quote(List<RichBlock> inner, TextStyle style) => DecoratedBox(
    decoration: const BoxDecoration(
      border: Border(left: BorderSide(color: BpmTokens.quoteBar, width: BpmTokens.quoteBarWidth)),
    ),
    child: Padding(
      padding: const EdgeInsets.only(left: BpmTokens.md),
      child: blocks(inner, style.copyWith(color: BpmTokens.textMuted)),
    ),
  );

  Widget code(RichCode c) {
    final mono = text.bodyMedium!.copyWith(
      fontFamily: BpmTokens.monoFamily,
      fontFamilyFallback: BpmTokens.monoFallback,
      color: BpmTokens.textBody,
    );
    return DecoratedBox(
      decoration: BoxDecoration(
        color: BpmTokens.codeFill,
        borderRadius: BorderRadius.circular(BpmTokens.radiusControl),
        border: Border.all(color: BpmTokens.hairline),
      ),
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.start,
        children: [
          if (c.lang.isNotEmpty)
            Padding(
              padding: const EdgeInsets.fromLTRB(BpmTokens.md, BpmTokens.sm, BpmTokens.md, 0),
              child: Text(c.lang, style: text.labelSmall),
            ),
          SingleChildScrollView(
            scrollDirection: Axis.horizontal,
            padding: const EdgeInsets.all(BpmTokens.md),
            child: Text(c.text, style: mono, softWrap: false),
          ),
        ],
      ),
    );
  }

  Widget panel(RichPanel p, TextStyle style) {
    final tone = BpmTokens.panelTone(p.tone);
    final icon = switch (p.tone) {
      'note' => Icons.sticky_note_2_outlined,
      'success' => Icons.check_circle_outline_rounded,
      'warning' => Icons.warning_amber_rounded,
      'error' => Icons.error_outline_rounded,
      _ => Icons.info_outline_rounded,
    };
    return ClipRRect(
      borderRadius: BorderRadius.circular(BpmTokens.radiusControl),
      child: DecoratedBox(
        decoration: BoxDecoration(
          color: tone.fill,
          border: Border(left: BorderSide(color: tone.ink, width: BpmTokens.quoteBarWidth)),
        ),
        child: Padding(
          padding: const EdgeInsets.all(BpmTokens.md),
          child: Row(
            crossAxisAlignment: CrossAxisAlignment.start,
            children: [
              Icon(icon, size: BpmTokens.lineIcon, color: tone.ink),
              const SizedBox(width: BpmTokens.sm),
              Expanded(child: blocks(p.blocks, style.copyWith(color: BpmTokens.textBody))),
            ],
          ),
        ),
      ),
    );
  }

  Widget table(RichTable t, TextStyle style) {
    final width = t.rows.fold(0, (most, row) => row.length > most ? row.length : most);
    if (width == 0) return const SizedBox.shrink();
    return SingleChildScrollView(
      scrollDirection: Axis.horizontal,
      child: Table(
        defaultColumnWidth: const IntrinsicColumnWidth(),
        defaultVerticalAlignment: TableCellVerticalAlignment.top,
        border: TableBorder.all(color: BpmTokens.hairline),
        children: [
          for (final (index, row) in t.rows.indexed)
            TableRow(
              decoration: t.header && index == 0 ? const BoxDecoration(color: BpmTokens.fill) : null,
              children: [
                for (var column = 0; column < width; column++)
                  ConstrainedBox(
                    constraints: const BoxConstraints(maxWidth: BpmTokens.tableCellWidth),
                    child: Padding(
                      padding: const EdgeInsets.all(BpmTokens.sm),
                      child: column < row.length
                          ? blocks(row[column], t.header && index == 0 ? style.copyWith(fontWeight: FontWeight.w700) : style)
                          : const SizedBox.shrink(),
                    ),
                  ),
              ],
            ),
        ],
      ),
    );
  }

  Widget image(String fileId) {
    final muted = text.bodyMedium?.copyWith(color: BpmTokens.textMuted, fontStyle: FontStyle.italic);
    final file = files[fileId];
    if (file == null) return Text(S.imageRemoved, style: muted);
    final ratio = MediaQuery.devicePixelRatioOf(context);
    return Semantics(
      button: true,
      label: S.picture(file.name),
      child: GestureDetector(
        onTap: () => services.navigation.pushOver<void>(PictureViewer(link: file.url, name: file.name)),
        child: Align(
          alignment: Alignment.centerLeft,
          child: ConstrainedBox(
            constraints: const BoxConstraints(maxHeight: BpmTokens.richImageHeight),
            child: ClipRRect(
              borderRadius: BorderRadius.circular(BpmTokens.radiusControl),
              child: Image.network(
                services.company.serverUrl.resolve(file.url).toString(),
                fit: BoxFit.contain,
                cacheWidth: (MediaQuery.sizeOf(context).width * ratio).round(),
                errorBuilder: (_, _, _) => Text(S.pictureFailed, style: muted),
              ),
            ),
          ),
        ),
      ),
    );
  }
}
