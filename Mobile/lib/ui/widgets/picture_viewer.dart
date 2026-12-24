import 'dart:async';

import 'package:flutter/material.dart';
import 'package:flutter/services.dart';

import '../../api/api_client.dart';
import '../../api/file_share.dart';
import '../../app_services.dart';
import '../../l10n/strings.dart';
import '../bpm_tokens.dart';
import '../format.dart';
import 'bars.dart';
import 'basics.dart';

/// A picture full screen, light (DESIGN.md: no dark viewer): pinch or double tap to zoom, drag down to close; the bar
/// says what it is (who sent it when, in a chat) and shares it - the share sheet is also where it is saved to the
/// phone. The screen turns with the phone here (EXPERIENCE.md §1). [link]: the file's link as the server gives it.
class PictureViewer extends StatefulWidget {
  const PictureViewer({super.key, required this.link, required this.name, this.title, this.at});
  final String link;
  final String name;

  /// The bar's title (the sender in a chat; the picture's name otherwise) and when it came.
  final String? title;
  final DateTime? at;

  @override
  State<PictureViewer> createState() => _PictureViewerState();
}

class _PictureViewerState extends State<PictureViewer> {
  final _zoom = TransformationController();
  TapDownDetails? _doubleTap;
  double _drag = 0;
  bool _sharing = false;

  // Dragged this far down (or flung), the picture closes.
  static const _closeAt = 120.0;
  static const _zoomedIn = 2.5;

  @override
  void initState() {
    super.initState();
    unawaited(SystemChrome.setPreferredOrientations(DeviceOrientation.values));
  }

  @override
  void dispose() {
    unawaited(SystemChrome.setPreferredOrientations([DeviceOrientation.portraitUp]));
    _zoom.dispose();
    super.dispose();
  }

  bool get _zoomed => _zoom.value.getMaxScaleOnAxis() > 1.01;

  void _toggleZoom() {
    if (_zoomed) {
      _zoom.value = Matrix4.identity();
      return;
    }
    final at = _doubleTap?.localPosition ?? Offset.zero;
    _zoom.value = Matrix4.identity()
      ..translateByDouble(-at.dx * (_zoomedIn - 1), -at.dy * (_zoomedIn - 1), 0, 1)
      ..scaleByDouble(_zoomedIn, _zoomedIn, 1, 1);
  }

  Future<void> _share() async {
    setState(() => _sharing = true);
    try {
      final services = AppServices.of(context);
      await shareDownload(services.api, services.company.serverUrl.resolve(widget.link));
    } on ApiException catch (e) {
      if (mounted) showSnack(context, e.message, tone: Tone.danger);
    } finally {
      if (mounted) setState(() => _sharing = false);
    }
  }

  @override
  Widget build(BuildContext context) {
    final url = AppServices.of(context).company.serverUrl.resolve(widget.link);
    final fade = (1 - _drag.abs() / (_closeAt * 3)).clamp(0.0, 1.0);
    return Scaffold(
      backgroundColor: BpmTokens.surface,
      appBar: PushedBar(
        title: widget.title ?? widget.name,
        subtitle: widget.at == null ? null : Format.dateTime(widget.at),
        leading: const CloseButton(),
        actions: [
          IconButton(
            tooltip: S.share,
            onPressed: _sharing ? null : _share,
            icon: _sharing ? const BpmSpinner() : const Icon(Icons.ios_share_rounded),
          ),
        ],
      ),
      body: GestureDetector(
        onDoubleTapDown: (details) => _doubleTap = details,
        onDoubleTap: _toggleZoom,
        child: Transform.translate(
          offset: Offset(0, _drag),
          child: Opacity(opacity: fade, child: _picture(url)),
        ),
      ),
    );
  }

  // Not zoomed in, a drag down moves the picture away; let go far enough (or fast) and it closes.
  Widget _picture(Uri url) => InteractiveViewer(
    transformationController: _zoom,
    maxScale: 4,
    onInteractionUpdate: (details) {
      if (_zoomed || details.pointerCount > 1) return;
      setState(() => _drag += details.focalPointDelta.dy);
    },
    onInteractionEnd: (details) {
      if (_zoomed) return;
      if (_drag.abs() > _closeAt || details.velocity.pixelsPerSecond.dy.abs() > _closeAt * 8) {
        Navigator.of(context).pop();
      } else {
        setState(() => _drag = 0);
      }
    },
    child: Center(
      child: Semantics(
        image: true,
        label: S.picture(widget.name),
        child: Image.network(url.toString(), fit: BoxFit.contain, errorBuilder: (_, _, _) => const EmptyState(S.pictureFailed)),
      ),
    ),
  );
}
