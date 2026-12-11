import 'dart:io';
import 'dart:math';

import 'package:flutter/material.dart';

import '../api/api_client.dart';
import '../api/file_share.dart';
import '../api/models.g.dart';
import '../app_services.dart';
import '../ui/ui.dart';
import 'chat_look.dart';
import 'chat_strings.dart';

/// Gives a fresh copy of the message (its file links last an hour - Files:LinkMinutes); null when it cannot be had.
typedef FreshLinks = Future<ChatMessageDto?> Function();

/// A message's attachments (DESIGN.md "Attachments"): pictures shown - one in a 240 × 180 frame with its shape kept,
/// several two by two - and any other file as a row that downloads it and hands it to the phone (open, save, share).
/// The frames are fixed so a picture arriving never moves what is read around it.
class MessageFiles extends StatelessWidget {
  const MessageFiles({super.key, required this.message, this.freshLinks});
  final ChatMessageDto message;
  final FreshLinks? freshLinks;

  @override
  Widget build(BuildContext context) {
    final pictures = message.files.where((f) => f.isImage && f.url.isNotEmpty).toList();
    final others = message.files.where((f) => !pictures.contains(f)).toList();
    return Column(
      crossAxisAlignment: CrossAxisAlignment.start,
      children: [
        if (pictures.length == 1)
          Padding(
            padding: const EdgeInsets.only(top: BpmTokens.sm),
            child: _Picture(
              file: pictures.single,
              message: message,
              width: ChatLook.pictureWidth,
              height: ChatLook.pictureHeight,
              fit: BoxFit.contain,
              freshLinks: freshLinks,
            ),
          ),
        if (pictures.length > 1)
          Padding(
            padding: const EdgeInsets.only(top: BpmTokens.sm),
            child: LayoutBuilder(
              builder: (context, constraints) {
                final tile = (min(constraints.maxWidth, ChatLook.gridWidth) - BpmTokens.sm) / 2;
                return Wrap(
                  spacing: BpmTokens.sm,
                  runSpacing: BpmTokens.sm,
                  children: [
                    for (final file in pictures)
                      _Picture(
                        file: file,
                        message: message,
                        width: tile,
                        height: ChatLook.gridHeight,
                        fit: BoxFit.cover,
                        freshLinks: freshLinks,
                      ),
                  ],
                );
              },
            ),
          ),
        for (final file in others)
          Padding(
            padding: const EdgeInsets.only(top: BpmTokens.sm),
            child: FileRow(file: file, freshLinks: freshLinks),
          ),
      ],
    );
  }
}

/// A picture in its frame: a tap opens it full screen; a link that no longer works offers to load it again.
class _Picture extends StatelessWidget {
  const _Picture({
    required this.file,
    required this.message,
    required this.width,
    required this.height,
    required this.fit,
    this.freshLinks,
  });

  final ChatFileDto file;
  final ChatMessageDto message;
  final double width;
  final double height;
  final BoxFit fit;
  final FreshLinks? freshLinks;

  @override
  Widget build(BuildContext context) {
    final services = AppServices.of(context);
    final url = services.company.serverUrl.resolve(file.url);
    void open() => services.navigation.pushOver<void>(
      PictureViewer(link: file.url, name: file.name, title: message.authorName, at: message.createdAt),
    );
    return Semantics(
      container: true,
      button: true,
      label: C.openPicture(file.name),
      onTap: open,
      excludeSemantics: true,
      child: ClipRRect(
        borderRadius: BorderRadius.circular(BpmTokens.radiusCard),
        child: ColoredBox(
          color: BpmTokens.fill,
          child: SizedBox(
            width: width,
            height: height,
            child: GestureDetector(
              onTap: open,
              child: Image.network(
                url.toString(),
                fit: fit,
                width: width,
                height: height,
                // Decoded at the size it is shown, not the photo's own (a phone's picture is many times larger).
                cacheWidth: (width * MediaQuery.devicePixelRatioOf(context)).round(),
                errorBuilder: (_, _, _) => _LoadAgain(onTap: freshLinks),
              ),
            ),
          ),
        ),
      ),
    );
  }
}

class _LoadAgain extends StatelessWidget {
  const _LoadAgain({this.onTap});
  final FreshLinks? onTap;

  @override
  Widget build(BuildContext context) => InkWell(
    onTap: onTap == null ? null : () => onTap!(),
    child: Center(
      child: Column(
        mainAxisSize: MainAxisSize.min,
        children: [
          const Icon(Icons.refresh_rounded, color: BpmTokens.textMuted),
          Text(C.loadAgain, textAlign: TextAlign.center, style: Theme.of(context).textTheme.labelMedium),
        ],
      ),
    ),
  );
}

/// A file that is not a picture (DESIGN.md: an L1 row - its kind, its name with the middle cut, its size): a tap
/// downloads it with the person's session and hands it to the phone's share sheet (open in an app, save, send on).
class FileRow extends StatefulWidget {
  const FileRow({super.key, required this.file, this.freshLinks});
  final ChatFileDto file;
  final FreshLinks? freshLinks;

  @override
  State<FileRow> createState() => _FileRowState();
}

class _FileRowState extends State<FileRow> {
  bool _busy = false;

  Future<void> _share(String link) {
    final services = AppServices.of(context);
    return shareDownload(services.api, services.company.serverUrl.resolve(link));
  }

  Future<void> _open() async {
    setState(() => _busy = true);
    try {
      await _share(widget.file.url);
    } on ApiException catch (e) {
      if (!mounted) return;
      // An hour-old link: the message again, with fresh ones.
      final fresh = e.status == HttpStatus.notFound ? await widget.freshLinks?.call() : null;
      final again = fresh?.files.where((f) => f.id == widget.file.id).firstOrNull;
      if (again != null && mounted) {
        try {
          await _share(again.url);
        } on ApiException catch (e) {
          if (mounted) showSnack(context, e.message, tone: Tone.danger);
        }
      } else if (mounted) {
        showSnack(context, e.status == HttpStatus.notFound ? C.linkExpired : e.message, tone: Tone.danger);
      }
    } finally {
      if (mounted) setState(() => _busy = false);
    }
  }

  @override
  Widget build(BuildContext context) {
    final text = Theme.of(context).textTheme;
    final file = widget.file;
    final open = file.url.isEmpty || _busy ? null : _open;
    return Semantics(
      container: true,
      button: file.url.isNotEmpty,
      label: C.downloadFile(file.name, C.size(file.size)),
      onTap: open,
      excludeSemantics: true,
      child: ConstrainedBox(
        constraints: const BoxConstraints(maxWidth: ChatLook.cardWidth),
        child: BpmCard(
          padding: const EdgeInsets.all(BpmTokens.sm),
          onTap: open,
          child: Row(
            children: [
              EntityAvatar(icon: iconOfFile(file.name), size: ChatLook.rowAvatar, neutral: true),
              const SizedBox(width: BpmTokens.md),
              Expanded(
                child: Column(
                  crossAxisAlignment: CrossAxisAlignment.start,
                  children: [
                    Text(middleCut(file.name), maxLines: 1, softWrap: false, overflow: TextOverflow.fade, style: text.titleSmall),
                    if (file.size > 0) Text(C.size(file.size), style: text.bodySmall),
                  ],
                ),
              ),
              if (file.url.isNotEmpty) ...[
                const SizedBox(width: BpmTokens.sm),
                _busy
                    ? const SizedBox.square(dimension: 20, child: CircularProgressIndicator(strokeWidth: 2))
                    : const Icon(Icons.download_rounded, size: 20, color: BpmTokens.textMuted),
              ],
            ],
          ),
        ),
      ),
    );
  }
}

/// The kind of a file by its name, as an icon.
IconData iconOfFile(String name) {
  final dot = name.lastIndexOf('.');
  return switch (dot < 0 ? '' : name.substring(dot + 1).toLowerCase()) {
    'pdf' => Icons.picture_as_pdf_outlined,
    'xls' || 'xlsx' || 'csv' || 'ods' => Icons.table_chart_outlined,
    'doc' || 'docx' || 'odt' || 'rtf' || 'txt' || 'md' => Icons.description_outlined,
    'ppt' || 'pptx' || 'odp' || 'key' => Icons.slideshow_outlined,
    'zip' || 'rar' || '7z' || 'gz' => Icons.folder_zip_outlined,
    'mp3' || 'wav' || 'm4a' || 'aac' => Icons.audio_file_outlined,
    'mp4' || 'mov' || 'avi' || 'mkv' => Icons.video_file_outlined,
    'jpg' || 'jpeg' || 'png' || 'gif' || 'webp' || 'heic' || 'heif' => Icons.image_outlined,
    _ => Icons.insert_drive_file_outlined,
  };
}

/// A long file name with its middle cut, so its start and its kind stay ("Leave-poli…2026.pdf").
String middleCut(String name, {int keep = 32}) {
  final letters = name.characters;
  if (letters.length <= keep) return name;
  final dot = name.lastIndexOf('.');
  final kind = dot > 0 && name.length - dot <= 6 ? name.substring(dot) : '';
  final stem = kind.isEmpty ? letters : name.substring(0, dot).characters;
  final room = keep - kind.characters.length - 1;
  final head = (room * 0.6).floor();
  final tail = room - head;
  return '${stem.take(head)}…${stem.skip(stem.length - tail)}$kind';
}
