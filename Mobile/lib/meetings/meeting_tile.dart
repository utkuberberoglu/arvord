import 'dart:async';

import 'package:flutter/material.dart';
import 'package:livekit_client/livekit_client.dart';

import '../ui/ui.dart';
import 'meeting_look.dart';
import 'meeting_room.dart';
import 'meeting_widgets.dart';
import 'meetings_strings.dart';

/// A reaction on the stage for a moment.
class ShownReaction {
  ShownReaction(this.id, this.reaction);
  final int id;
  final Reaction reaction;
}

/// The reactions on the stage now: each rises from its sender's tile when that tile is on screen, otherwise over the
/// stage with the sender's name (the web's float). Tiles say when they are on screen.
class ReactionBoard extends ChangeNotifier {
  final _shown = <ShownReaction>[];
  final _onScreen = <String, int>{};
  final _timers = <Timer>{};
  int _next = 0;
  bool _disposed = false;

  void show(Reaction reaction, Duration time) {
    final shown = ShownReaction(_next++, reaction);
    _shown.add(shown);
    notifyListeners();
    late final Timer timer;
    timer = Timer(time, () {
      _timers.remove(timer);
      _shown.remove(shown);
      if (!_disposed) notifyListeners();
    });
    _timers.add(timer);
  }

  void mounted(String identity) => _onScreen.update(identity, (n) => n + 1, ifAbsent: () => 1);

  void unmounted(String identity) {
    final left = (_onScreen[identity] ?? 1) - 1;
    if (left <= 0) {
      _onScreen.remove(identity);
    } else {
      _onScreen[identity] = left;
    }
  }

  List<ShownReaction> on(String identity) =>
      _shown.where((s) => s.reaction.identity == identity && _onScreen.containsKey(identity)).toList();

  List<ShownReaction> get elsewhere => _shown.where((s) => !_onScreen.containsKey(s.reaction.identity)).toList();

  @override
  void dispose() {
    _disposed = true;
    for (final timer in _timers) {
      timer.cancel();
    }
    super.dispose();
  }
}

/// One person - or a shared screen - on the stage (DESIGN.md "meeting"): their picture, or their initials on the
/// tile's tint; their name with a muted microphone, a raised hand, their connection when it is weak (always on the
/// large tile), the teal ring while they speak, the reactions they send. A picture is shown only when [video] says so
/// - the app in the background shows none, so none is received.
class MeetingTile extends StatefulWidget {
  const MeetingTile({super.key, required this.tile, required this.large, required this.video, required this.board, this.onStopSharing});

  final StageTile tile;
  final bool large;
  final bool video;
  final ReactionBoard board;

  /// The person's own shared screen is not drawn (it would show itself): a line and Stop sharing instead.
  final VoidCallback? onStopSharing;

  @override
  State<MeetingTile> createState() => _MeetingTileState();
}

class _MeetingTileState extends State<MeetingTile> {
  // A shared screen is not where its sharer's reactions rise; their camera tile is.
  String? get _registered => widget.tile.screen ? null : widget.tile.who.identity;

  @override
  void initState() {
    super.initState();
    if (_registered != null) widget.board.mounted(_registered!);
  }

  @override
  void didUpdateWidget(MeetingTile old) {
    super.didUpdateWidget(old);
    final before = old.tile.screen ? null : old.tile.who.identity;
    if (before == _registered) return;
    if (before != null) widget.board.unmounted(before);
    if (_registered != null) widget.board.mounted(_registered!);
  }

  @override
  void dispose() {
    if (_registered != null) widget.board.unmounted(_registered!);
    super.dispose();
  }

  @override
  Widget build(BuildContext context) {
    final tile = widget.tile;
    final who = tile.who;
    final large = widget.large;
    final track = widget.video ? tile.video : null;
    final speaking = who.isSpeaking && !tile.screen;
    final muted = !who.isMicrophoneEnabled() && !tile.screen;
    final hand = !tile.screen && MeetingRoom.handOf(who) != null;
    final quality = who.connectionQuality;
    final name = tile.isMe ? Mt.you : MeetingRoom.nameOf(who);
    final label = tile.screen ? Mt.screenOf(name) : name;
    final radius = BorderRadius.circular(BpmTokens.radiusCard);
    final ownScreen = tile.screen && tile.isMe;

    final Widget picture;
    if (ownScreen) {
      picture = _OwnScreen(onStop: widget.onStopSharing);
    } else if (track == null) {
      picture = Center(
        child: MeetingFace(name: name, size: large ? MeetingLook.faceLarge : MeetingLook.faceSmall),
      );
    } else if (tile.screen) {
      picture = _ScreenPicture(track: track, dimensions: tile.dimensions);
    } else {
      picture = VideoTrackRenderer(track, fit: VideoViewFit.cover);
    }

    return Semantics(
      container: true,
      label: Mt.tileLabel(
        label,
        speaking: speaking,
        muted: muted,
        hand: hand,
        quality: QualityBars.isPoor(quality) ? QualityBars.wordOf(quality) : '',
      ),
      child: ClipRRect(
        borderRadius: radius,
        child: ColoredBox(
          color: track == null || ownScreen ? BpmTokens.linkTint10 : BpmTokens.fill,
          child: Stack(
            fit: StackFit.expand,
            children: [
              ExcludeSemantics(excluding: !ownScreen, child: picture),
              Positioned(
                left: large ? BpmTokens.sm : BpmTokens.xs,
                bottom: large ? BpmTokens.sm : BpmTokens.xs,
                right: large ? MeetingLook.handBadge + BpmTokens.xl : BpmTokens.xs,
                child: Align(
                  alignment: Alignment.bottomLeft,
                  child: _NameTag(label: label, large: large, muted: muted, speaking: speaking),
                ),
              ),
              if (hand)
                Positioned(top: large ? BpmTokens.sm : BpmTokens.xs, left: large ? BpmTokens.sm : BpmTokens.xs, child: const _HandBadge()),
              if (!tile.screen && (large || QualityBars.isPoor(quality)))
                Positioned(
                  top: large ? BpmTokens.sm : BpmTokens.xs,
                  right: large ? BpmTokens.sm : BpmTokens.xs,
                  child: _QualityTag(quality),
                ),
              if (_registered != null)
                Positioned(
                  right: BpmTokens.md,
                  bottom: BpmTokens.md,
                  child: ListenableBuilder(
                    listenable: widget.board,
                    builder: (context, _) => _ignoreTouches(
                      Column(
                        mainAxisSize: MainAxisSize.min,
                        children: [
                          for (final shown in widget.board.on(who.identity))
                            RisingReaction(key: ValueKey(shown.id), emoji: shown.reaction.emoji),
                        ],
                      ),
                    ),
                  ),
                ),
              if (speaking)
                IgnorePointer(
                  child: DecoratedBox(
                    decoration: BoxDecoration(
                      borderRadius: radius,
                      border: Border.all(color: BpmTokens.meetingSpeaking, width: MeetingLook.speakingRing),
                    ),
                  ),
                ),
            ],
          ),
        ),
      ),
    );
  }

  static Widget _ignoreTouches(Widget child) => IgnorePointer(child: ExcludeSemantics(child: child));
}

class _NameTag extends StatelessWidget {
  const _NameTag({required this.label, required this.large, required this.muted, required this.speaking});
  final String label;
  final bool large;
  final bool muted;
  final bool speaking;

  @override
  Widget build(BuildContext context) {
    final text = large ? Theme.of(context).textTheme.labelMedium : Theme.of(context).textTheme.labelSmall;
    final icon = large ? MeetingLook.tagIconLarge : MeetingLook.tagIconSmall;
    return ExcludeSemantics(
      child: Container(
        height: large ? MeetingLook.tagLarge : MeetingLook.tagSmall,
        padding: const EdgeInsets.symmetric(horizontal: BpmTokens.sm),
        decoration: ShapeDecoration(
          color: MeetingLook.tagFill,
          shape: StadiumBorder(side: large ? const BorderSide(color: BpmTokens.hairline) : BorderSide.none),
        ),
        child: Row(
          mainAxisSize: MainAxisSize.min,
          children: [
            if (muted) ...[
              Icon(Icons.mic_off_rounded, size: icon, color: BpmTokens.errorInk),
              const SizedBox(width: BpmTokens.xs),
            ] else if (speaking && large) ...[
              Icon(Icons.mic_rounded, size: icon, color: BpmTokens.meetingSpeaking),
              const SizedBox(width: BpmTokens.xs),
            ],
            Flexible(
              child: Text(
                label,
                maxLines: 1,
                overflow: TextOverflow.ellipsis,
                softWrap: false,
                style: text?.copyWith(color: BpmTokens.textStrong),
              ),
            ),
          ],
        ),
      ),
    );
  }
}

class _HandBadge extends StatelessWidget {
  const _HandBadge();

  @override
  Widget build(BuildContext context) {
    final attention = BpmTokens.tones[Tone.attention]!;
    return ExcludeSemantics(
      child: Container(
        width: MeetingLook.handBadge,
        height: MeetingLook.handBadge,
        decoration: BoxDecoration(
          color: attention.fill,
          shape: BoxShape.circle,
          border: Border.all(color: BpmTokens.surface, width: MeetingLook.ring),
        ),
        child: Icon(Icons.back_hand_rounded, size: MeetingLook.tagIconLarge, color: attention.ink),
      ),
    );
  }
}

class _QualityTag extends StatelessWidget {
  const _QualityTag(this.quality);
  final ConnectionQuality quality;

  @override
  Widget build(BuildContext context) => ExcludeSemantics(
    child: Container(
      height: MeetingLook.handBadge,
      padding: const EdgeInsets.symmetric(horizontal: BpmTokens.sm),
      decoration: ShapeDecoration(
        color: MeetingLook.tagFill,
        shape: const StadiumBorder(side: BorderSide(color: BpmTokens.hairline)),
      ),
      child: Center(widthFactor: 1, child: QualityBars(quality)),
    ),
  );
}

/// The person shares their own screen: it is not drawn (it would show itself over and over).
class _OwnScreen extends StatelessWidget {
  const _OwnScreen({required this.onStop});
  final VoidCallback? onStop;

  @override
  Widget build(BuildContext context) => Center(
    child: Padding(
      padding: const EdgeInsets.all(BpmTokens.lg),
      child: Column(
        mainAxisSize: MainAxisSize.min,
        children: [
          const Icon(Icons.screen_share_rounded, color: BpmTokens.textBody),
          const SizedBox(height: BpmTokens.sm),
          Text(Mt.sharingYourScreen, textAlign: TextAlign.center, style: Theme.of(context).textTheme.bodyMedium),
          if (onStop != null) ...[
            const SizedBox(height: BpmTokens.md),
            OutlinedButton(onPressed: onStop, child: const Text(Mt.stopSharing)),
          ],
        ],
      ),
    ),
  );
}

/// A shared screen, always shown whole: pinch to zoom and pan; a double tap goes to 100% where it was tapped (twice the
/// size when the screen is smaller than the tile) and back to fit.
class _ScreenPicture extends StatefulWidget {
  const _ScreenPicture({required this.track, required this.dimensions});
  final VideoTrack track;
  final VideoDimensions? dimensions;

  @override
  State<_ScreenPicture> createState() => _ScreenPictureState();
}

class _ScreenPictureState extends State<_ScreenPicture> {
  final _zoom = TransformationController();
  Offset _tapped = Offset.zero;

  @override
  void dispose() {
    _zoom.dispose();
    super.dispose();
  }

  void _toggle(Size box) {
    if (_zoom.value.getMaxScaleOnAxis() > 1.01) {
      _zoom.value = Matrix4.identity();
      return;
    }
    final scale = _fullSize(box);
    _zoom.value = Matrix4.diagonal3Values(scale, scale, 1)..setTranslationRaw(-_tapped.dx * (scale - 1), -_tapped.dy * (scale - 1), 0);
  }

  // One of the screen's pixels on one of the phone's.
  double _fullSize(Size box) {
    final size = widget.dimensions;
    if (size == null || size.width <= 0 || size.height <= 0) return MeetingLook.zoomStep;
    final shown = (box.width / box.height > size.width / size.height) ? box.height * size.width / size.height : box.width;
    final scale = size.width / (shown * MediaQuery.devicePixelRatioOf(context));
    return scale > 1.05 ? scale.clamp(1.0, MeetingLook.zoomMax) : MeetingLook.zoomStep;
  }

  @override
  Widget build(BuildContext context) => LayoutBuilder(
    builder: (context, box) => GestureDetector(
      onDoubleTapDown: (details) => _tapped = details.localPosition,
      onDoubleTap: () => _toggle(box.biggest),
      child: InteractiveViewer(
        transformationController: _zoom,
        maxScale: MeetingLook.zoomMax,
        child: SizedBox.expand(child: VideoTrackRenderer(widget.track)),
      ),
    ),
  );
}

/// A reaction rising from where it was sent, fading at the end; with "reduce motion" it stays still.
class RisingReaction extends StatelessWidget {
  const RisingReaction({super.key, required this.emoji, this.name});
  final String emoji;

  /// Over the stage rather than its sender's tile: who sent it.
  final String? name;

  @override
  Widget build(BuildContext context) {
    final face = Text(emoji, style: Theme.of(context).textTheme.displaySmall?.copyWith(fontSize: MeetingLook.reactionSize, height: 1));
    final shown = name == null
        ? face
        : Column(
            mainAxisSize: MainAxisSize.min,
            children: [
              face,
              Container(
                height: MeetingLook.tagSmall,
                alignment: Alignment.center,
                padding: const EdgeInsets.symmetric(horizontal: BpmTokens.sm),
                decoration: ShapeDecoration(
                  color: MeetingLook.tagFill,
                  shape: const StadiumBorder(side: BorderSide(color: BpmTokens.hairline)),
                ),
                child: Text(name!, maxLines: 1, overflow: TextOverflow.ellipsis, style: Theme.of(context).textTheme.labelSmall),
              ),
            ],
          );
    if (MediaQuery.disableAnimationsOf(context)) return shown;
    return TweenAnimationBuilder<double>(
      tween: Tween(begin: 0, end: 1),
      duration: MeetingLook.reactionTime,
      builder: (context, t, child) => Opacity(
        opacity: t < 0.7 ? 1 : (1 - (t - 0.7) / 0.3).clamp(0.0, 1.0),
        child: Transform.translate(offset: Offset(0, -MeetingLook.reactionRise * t), child: child),
      ),
      child: shown,
    );
  }
}
