import 'dart:async';
import 'dart:io';
import 'dart:math' as math;
import 'dart:ui' as ui;

import 'package:flutter/material.dart';
import 'package:flutter_image_compress/flutter_image_compress.dart';
import 'package:image_picker/image_picker.dart';
import 'package:path_provider/path_provider.dart';

import '../api/api_client.dart';
import '../app_services.dart';
import '../ui/ui.dart';
import 'me_pages.dart';
import 'me_strings.dart';

/// The person's own profile (EXPERIENCE.md §13; user decision 2026-10-29), from the top of Me: their picture - shown
/// wherever they are -, who they are (the organization's, read only), their password and two-step sign-in. More of their
/// own settings come here; never their e-mail. The web's profile.html is the same page.
class ProfilePage extends StatefulWidget {
  const ProfilePage({super.key});

  @override
  State<ProfilePage> createState() => _ProfilePageState();
}

class _ProfilePageState extends State<ProfilePage> {
  static const _pictureSize = 512;
  static const _quality = 88;
  static const _shown = 96.0;

  bool _busy = false;

  @override
  Widget build(BuildContext context) {
    final services = AppServices.of(context);
    final text = Theme.of(context).textTheme;
    return Scaffold(
      appBar: const PushedBar(title: M.profile),
      body: ListenableBuilder(
        listenable: Listenable.merge([services.me, services.photos]),
        builder: (context, _) {
          final me = services.me.me;
          final has = services.photos.of(me?.userId) != null;
          return ListView(
            padding: const EdgeInsets.only(bottom: BpmTokens.xl),
            children: [
              const ListHeader(M.picture),
              Padding(
                padding: const EdgeInsets.symmetric(horizontal: BpmTokens.edge),
                child: Row(
                  crossAxisAlignment: CrossAxisAlignment.start,
                  children: [
                    PersonAvatar(name: me?.name ?? '', userId: me?.userId, size: _shown),
                    const SizedBox(width: BpmTokens.lg),
                    Expanded(
                      child: Column(
                        crossAxisAlignment: CrossAxisAlignment.start,
                        children: [
                          Text(M.pictureLine, style: text.bodySmall),
                          const SizedBox(height: BpmTokens.sm),
                          if (_busy) const LinearProgressIndicator(),
                          Wrap(
                            spacing: BpmTokens.sm,
                            runSpacing: BpmTokens.sm,
                            children: [
                              CompactButton(
                                label: M.choosePicture,
                                primary: true,
                                icon: Icons.photo_library_outlined,
                                onPressed: _busy ? null : () => unawaited(_pick(ImageSource.gallery)),
                              ),
                              CompactButton(
                                label: M.takePicture,
                                icon: Icons.photo_camera_outlined,
                                onPressed: _busy ? null : () => unawaited(_pick(ImageSource.camera)),
                              ),
                              if (has)
                                CompactButton(
                                  label: M.removePicture,
                                  icon: Icons.delete_outline_rounded,
                                  onPressed: _busy ? null : () => unawaited(_work(services.photos.removeMine)),
                                ),
                            ],
                          ),
                        ],
                      ),
                    ),
                  ],
                ),
              ),
              const ListHeader(M.aboutYou),
              _Fact(label: M.name, value: me?.name ?? ''),
              _Fact(label: M.email, value: me?.email ?? ''),
              _Fact(label: M.position, value: [me?.positionName ?? '', me?.departmentName ?? ''].where((t) => t.isNotEmpty).join(' · ')),
              const Padding(
                padding: EdgeInsets.fromLTRB(BpmTokens.edge, BpmTokens.xs, BpmTokens.edge, 0),
                child: InfoLine(M.keptByAdministrator),
              ),
              const ListHeader(M.signIn),
              ...signInRows(context),
            ],
          );
        },
      ),
    );
  }

  Future<void> _pick(ImageSource source) async {
    final picked = await ImagePicker().pickImage(source: source, requestFullMetadata: false);
    if (picked == null || !mounted) return;
    final photos = AppServices.of(context).photos;
    await _work(() async => photos.uploadMine(await _square(picked)));
  }

  // One change at a time; a failure in the server's words.
  Future<void> _work(Future<void> Function() change) async {
    setState(() => _busy = true);
    try {
      await change();
    } on ApiException catch (e) {
      if (mounted) showSnack(context, e.message, tone: Tone.danger);
    } on Exception {
      if (mounted) showSnack(context, M.pictureFailed, tone: Tone.danger);
    } finally {
      if (mounted) setState(() => _busy = false);
    }
  }

  // The picture upright (the camera's turn applied), its middle square at most 512 across, as a JPEG with nothing a
  // camera writes in a file (its place, its device) - the server takes it as it comes.
  static Future<File> _square(XFile picked) async {
    final upright = await FlutterImageCompress.compressWithFile(
      picked.path,
      minWidth: _pictureSize * 2,
      minHeight: _pictureSize * 2,
      quality: 95,
    );
    if (upright == null) throw const FormatException('unreadable');
    final codec = await ui.instantiateImageCodec(upright);
    final image = (await codec.getNextFrame()).image;
    final side = math.min(image.width, image.height).toDouble();
    final size = math.min(side, _pictureSize.toDouble());
    final recorder = ui.PictureRecorder();
    Canvas(recorder).drawImageRect(
      image,
      Rect.fromLTWH((image.width - side) / 2, (image.height - side) / 2, side, side),
      Rect.fromLTWH(0, 0, size, size),
      Paint()..filterQuality = FilterQuality.high,
    );
    final squared = await recorder.endRecording().toImage(size.round(), size.round());
    final png = await squared.toByteData(format: ui.ImageByteFormat.png);
    image.dispose();
    squared.dispose();
    if (png == null) throw const FormatException('unreadable');
    final jpeg = await FlutterImageCompress.compressWithList(png.buffer.asUint8List(), quality: _quality, format: CompressFormat.jpeg);
    final file = File('${(await getTemporaryDirectory()).path}/picture-${DateTime.now().millisecondsSinceEpoch}.jpg');
    return file.writeAsBytes(jpeg, flush: true);
  }
}

/// A fact about the person, read only: its label and its value.
class _Fact extends StatelessWidget {
  const _Fact({required this.label, required this.value});
  final String label;
  final String value;

  @override
  Widget build(BuildContext context) {
    final text = Theme.of(context).textTheme;
    return MergeSemantics(
      child: Padding(
        padding: const EdgeInsets.symmetric(horizontal: BpmTokens.edge, vertical: BpmTokens.xs),
        child: Row(
          crossAxisAlignment: CrossAxisAlignment.start,
          children: [
            SizedBox(width: 96, child: Text(label, style: text.bodySmall)),
            Expanded(child: Text(value.isEmpty ? '—' : value, style: text.bodyMedium)),
          ],
        ),
      ),
    );
  }
}
