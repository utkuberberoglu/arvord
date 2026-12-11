import 'dart:async';
import 'dart:io';

import 'package:file_picker/file_picker.dart';
import 'package:flutter/material.dart';
import 'package:flutter/services.dart';
import 'package:flutter_image_compress/flutter_image_compress.dart';
import 'package:image_picker/image_picker.dart';
import 'package:path_provider/path_provider.dart';

import '../api/api_client.dart';
import '../l10n/strings.dart';
import '../ui/ui.dart';
import '../phone.dart';
import 'chat_api.dart';
import 'chat_strings.dart';

/// Where an attachment comes from (the composer's "+": Camera · Photos · File).
enum AttachFrom { camera, photos, file }

enum AttachState { preparing, uploading, done, failed }

/// A file being attached to a message: made ready first - a photo becomes a JPEG about 2000 px on its shorter side,
/// without its EXIF (the place it was taken), since the server takes no HEIC and no file over its limit - then uploaded
/// at once, its progress shown; the message takes its Id. The person may remove it while it goes (the upload stops),
/// and retry one that failed (never tried again by itself).
class Attachment extends ChangeNotifier {
  Attachment(this._api, this.source, String name, {required this.maxBytes}) : name = name.isEmpty ? 'file' : name;

  final ChatApi _api;
  final File source;

  /// The server's limit (Files:MaxBytes, from api/Info): a larger file is refused before it is sent at all.
  final int maxBytes;
  String name;
  AttachState state = AttachState.preparing;
  File? ready;
  String? id;
  String? error;

  /// The share uploaded so far (0..1).
  double sent = 0;
  final _abort = Completer<void>();

  /// A failure that trying again can mend (the connection, the server) - not a file too large or of a refused kind.
  bool canRetry = false;
  bool _gone = false;

  static const _photo = {'jpg', 'jpeg', 'heic', 'heif', 'png', 'webp'};
  static const _side = 2048;
  static const _quality = 82;

  bool get isPicture => _photo.contains(_kind(name)) || _kind(name) == 'gif';

  Future<void> start() async {
    try {
      ready ??= await _prepare();
      if (_gone) return;
      if (await ready!.length() > maxBytes) {
        _fail(C.tooLarge(maxBytes), retry: false);
        return;
      }
      _set(AttachState.uploading);
      final uploaded = await _api.attach(
        ready!,
        name,
        abort: _abort.future,
        onProgress: (share) {
          sent = share;
          if (!_gone) notifyListeners();
        },
      );
      if (_gone) return;
      id = uploaded.id;
      _set(AttachState.done);
    } on ApiException catch (e) {
      if (e.isCancelled) return;
      _fail(e.message, retry: e.isOffline || e.status == HttpStatus.requestTimeout || e.status >= 500);
    } on FileSystemException {
      _fail(S.serverError, retry: true);
    }
  }

  Future<void> retry() {
    error = null;
    _set(AttachState.preparing);
    return start();
  }

  /// Taken out of the message: an upload under way stops.
  void cancel() {
    _gone = true;
    if (!_abort.isCompleted) _abort.complete();
  }

  Future<File> _prepare() async {
    if (!_photo.contains(_kind(name))) return source;
    final folder = await getTemporaryDirectory();
    final stem = name.contains('.') ? name.substring(0, name.lastIndexOf('.')) : name;
    final target = '${folder.path}/bpm-${DateTime.now().microsecondsSinceEpoch}.jpg';
    XFile? made;
    try {
      made = await FlutterImageCompress.compressAndGetFile(
        source.path,
        target,
        minWidth: _side,
        minHeight: _side,
        quality: _quality,
        format: CompressFormat.jpeg,
        keepExif: false,
      );
    } catch (_) {
      // A picture the phone cannot read: it goes as the file it is (the server keeps it as an attachment).
      made = null;
    }
    if (made == null) return source;
    name = '$stem.jpg';
    return File(made.path);
  }

  void _set(AttachState next) {
    if (_gone) return;
    state = next;
    notifyListeners();
  }

  void _fail(String message, {required bool retry}) {
    if (_gone) return;
    error = message;
    canRetry = retry;
    _set(AttachState.failed);
  }

  static String _kind(String name) => name.contains('.') ? name.substring(name.lastIndexOf('.') + 1).toLowerCase() : '';
}

/// A file picked on the phone: where it is and the name it goes with.
typedef PickedFile = ({String path, String name});

/// The phone's own pickers: the camera, the photos (several at once; no photo-library permission is asked - the system
/// picker gives only what is chosen), any file. A refused camera or photo access says so, with the way to Settings.
class AttachPicker {
  AttachPicker._();

  static Future<List<PickedFile>> pick(BuildContext context, AttachFrom from) async {
    try {
      switch (from) {
        case AttachFrom.camera:
          final photo = await ImagePicker().pickImage(source: ImageSource.camera, requestFullMetadata: false);
          return [if (photo != null) (path: photo.path, name: photo.name)];
        case AttachFrom.photos:
          final photos = await ImagePicker().pickMultiImage(requestFullMetadata: false);
          return [for (final photo in photos) (path: photo.path, name: photo.name)];
        case AttachFrom.file:
          final files = await FilePicker.pickFiles();
          return [
            for (final file in files)
              if (file.path != null) (path: file.path!, name: file.name),
          ];
      }
    } on PlatformException catch (e) {
      final denied = switch (e.code) {
        'camera_access_denied' => C.cameraOff,
        'photo_access_denied' => C.photosOff,
        _ => null,
      };
      if (denied != null && context.mounted) {
        showSnack(context, denied, tone: Tone.attention, action: S.openSettings, onAction: () => unawaited(Phone.openSettings()));
      }
      return const [];
    }
  }

  // iPhone opens the app's own page in Settings by this address; Android has no address for it (the snackbar says where).
}

/// The "+" sheet: Camera · Photos · File.
Future<AttachFrom?> showAttachSheet(BuildContext context) => showModalBottomSheet<AttachFrom>(
  context: context,
  builder: (sheet) => SafeArea(
    child: Column(
      mainAxisSize: MainAxisSize.min,
      children: [
        for (final (from, icon, label) in const [
          (AttachFrom.camera, Icons.photo_camera_outlined, C.camera),
          (AttachFrom.photos, Icons.photo_library_outlined, C.photos),
          (AttachFrom.file, Icons.attach_file_rounded, C.file),
        ])
          ListTile(
            leading: Icon(icon, color: BpmTokens.textMuted),
            title: Text(label),
            onTap: () => Navigator.of(sheet).pop(from),
          ),
      ],
    ),
  ),
);
