import 'dart:async';

import 'package:flutter/material.dart';
import 'package:flutter/rendering.dart' show ScrollCacheExtent;

import '../api/models.g.dart';
import '../l10n/strings.dart';
import '../ui/ui.dart';
import 'chat_sheet.dart';
import 'meeting_look.dart';
import 'meeting_room.dart';
import 'meeting_session.dart';
import 'meeting_sheets.dart';
import 'meeting_tile.dart';
import 'meeting_widgets.dart';
import 'meetings_strings.dart';
import 'people_sheet.dart';

/// The meeting's stage (EXPERIENCE.md §12): a light canvas, the large tile - the one speaking or a shared screen - and
/// the others small (a strip under it in portrait, a column beside it in landscape; only the tiles on screen receive
/// pictures). Top: picture-in-picture where the phone has it, the title, the running time, the person's own
/// connection, Chat and People. Bottom: Mic, Camera, Raise hand, React, More, Leave. In landscape both bars hide after
/// four seconds without a touch; in picture-in-picture only the large tile is left.
class StageView extends StatefulWidget {
  const StageView({super.key, required this.session, required this.room});
  final MeetingSession session;
  final MeetingRoom room;

  @override
  State<StageView> createState() => _StageViewState();
}

class _StageViewState extends State<StageView> {
  final _board = ReactionBoard();
  final _listening = <StreamSubscription<Object?>>[];
  Timer? _hideBars;
  bool _barsShown = true;
  bool? _landscapeBefore;

  // "Reduce motion" as the stage last drew: reactions then stay still.
  bool _still = false;

  MeetingSession get _session => widget.session;
  MeetingRoom get _room => widget.room;

  @override
  void initState() {
    super.initState();
    _listening
      ..add(_room.reactions.listen(_reacted))
      ..add(_session.asking.listen(_asking));
    _touched();
  }

  @override
  void dispose() {
    _hideBars?.cancel();
    for (final listening in _listening) {
      unawaited(listening.cancel());
    }
    _board.dispose();
    super.dispose();
  }

  void _reacted(Reaction reaction) => _board.show(reaction, _still ? MeetingLook.reactionStill : MeetingLook.reactionTime);

  // A host hears who knocks, and may open the door from there.
  void _asking(PersonOptionDto person) {
    showSnack(context, Mt.asking(person.name), action: Mt.see, onAction: () => showPeople(context, _session));
  }

  // Landscape: any touch brings the bars back for a while.
  void _touched() {
    _hideBars?.cancel();
    if (!_barsShown) setState(() => _barsShown = true);
    _hideBars = Timer(MeetingLook.barsHideAfter, () {
      if (mounted) setState(() => _barsShown = false);
    });
  }

  @override
  Widget build(BuildContext context) {
    final call = _session.call;
    _still = MediaQuery.disableAnimationsOf(context);
    // Turned to landscape: the bars show first, then hide after a while.
    final landscape = MediaQuery.orientationOf(context) == Orientation.landscape;
    if (_landscapeBefore != landscape) {
      _landscapeBefore = landscape;
      if (landscape) WidgetsBinding.instance.addPostFrameCallback((_) => mounted ? _touched() : null);
    }
    return ListenableBuilder(
      listenable: Listenable.merge([_session, _room, call.pictureInPicture, ?_session.chat]),
      builder: (context, _) {
        final video = !_session.away;
        if (call.pictureInPicture.value) {
          return Scaffold(
            backgroundColor: BpmTokens.canvas,
            body: _large(video: video),
          );
        }
        return Scaffold(backgroundColor: BpmTokens.canvas, body: landscape ? _landscape(video) : _portrait(video));
      },
    );
  }

  Widget _portrait(bool video) {
    final small = _room.small;
    return Column(
      children: [
        _TopBar(session: _session, room: _room),
        ..._strips(),
        Expanded(
          child: Padding(
            padding: const EdgeInsets.fromLTRB(BpmTokens.md, BpmTokens.md, BpmTokens.md, 0),
            child: Stack(
              children: [
                Column(
                  children: [
                    Expanded(child: _large(video: video)),
                    if (small.isNotEmpty) ...[
                      const SizedBox(height: MeetingLook.stageGap),
                      SizedBox(
                        height: MeetingLook.smallWidth / MeetingLook.aspect,
                        child: _strip(small, Axis.horizontal, MeetingLook.smallWidth, video),
                      ),
                    ],
                  ],
                ),
                Positioned(
                  right: BpmTokens.md,
                  bottom: MeetingLook.smallWidth / MeetingLook.aspect + MeetingLook.stageGap + BpmTokens.md,
                  child: _elsewhere(),
                ),
              ],
            ),
          ),
        ),
        const SizedBox(height: BpmTokens.md),
        _Controls(session: _session, room: _room),
      ],
    );
  }

  Widget _landscape(bool video) {
    final small = _room.small;
    final width = MediaQuery.sizeOf(context).width;
    final column = (width * MeetingLook.columnShare).clamp(MeetingLook.smallWidth, MeetingLook.columnWidthMax);
    final hidden = !_barsShown;
    final fade = MediaQuery.disableAnimationsOf(context) ? Duration.zero : MeetingLook.barsFade;
    Widget bar(Widget child) => IgnorePointer(
      ignoring: hidden,
      child: AnimatedOpacity(opacity: hidden ? 0 : 1, duration: fade, child: child),
    );
    return Listener(
      behavior: HitTestBehavior.translucent,
      onPointerDown: (_) => _touched(),
      child: Stack(
        children: [
          Positioned.fill(
            child: SafeArea(
              child: Padding(
                padding: const EdgeInsets.all(BpmTokens.md),
                child: Row(
                  children: [
                    Expanded(child: _large(video: video)),
                    if (small.isNotEmpty) ...[
                      const SizedBox(width: MeetingLook.stageGap),
                      SizedBox(width: column, child: _strip(small, Axis.vertical, column, video)),
                    ],
                  ],
                ),
              ),
            ),
          ),
          Positioned(right: BpmTokens.xl, bottom: MeetingLook.controlsHeight, child: _elsewhere()),
          Positioned(
            top: 0,
            left: 0,
            right: 0,
            child: bar(
              Column(
                children: [
                  _TopBar(session: _session, room: _room),
                  ..._strips(),
                ],
              ),
            ),
          ),
          Positioned(
            left: 0,
            right: 0,
            bottom: 0,
            child: bar(_Controls(session: _session, room: _room)),
          ),
        ],
      ),
    );
  }

  Widget _large({required bool video}) => MeetingTile(
    key: ValueKey('large:${_room.main.key}'),
    tile: _room.main,
    large: true,
    video: video,
    board: _board,
    onStopSharing: _room.toggleShare,
  );

  // Only the tiles on screen are built (no cache extent): only they receive pictures.
  Widget _strip(List<StageTile> tiles, Axis axis, double width, bool video) => ListView.separated(
    scrollDirection: axis,
    scrollCacheExtent: const ScrollCacheExtent.pixels(0),
    itemCount: tiles.length,
    separatorBuilder: (_, _) => const SizedBox(width: MeetingLook.stageGap, height: MeetingLook.stageGap),
    itemBuilder: (context, i) => SizedBox(
      width: width,
      height: width / MeetingLook.aspect,
      child: MeetingTile(key: ValueKey(tiles[i].key), tile: tiles[i], large: false, video: video, board: _board),
    ),
  );

  // The reactions of people whose tiles are not on screen.
  Widget _elsewhere() => ListenableBuilder(
    listenable: _board,
    builder: (context, _) => IgnorePointer(
      child: ExcludeSemantics(
        child: Column(
          mainAxisSize: MainAxisSize.min,
          crossAxisAlignment: CrossAxisAlignment.end,
          children: [
            for (final shown in _board.elsewhere)
              RisingReaction(key: ValueKey(shown.id), emoji: shown.reaction.emoji, name: shown.reaction.name),
          ],
        ),
      ),
    ),
  );

  List<Widget> _strips() {
    if (_room.gaveUp) {
      return [
        StageStrip(
          text: Mt.couldNotReconnect,
          danger: true,
          actions: [
            TextButton(onPressed: _session.startOver, child: const Text(Mt.rejoin)),
            TextButton(onPressed: _session.leave, child: const Text(Mt.leave)),
          ],
        ),
      ];
    }
    if (_room.reconnecting) return [const StageStrip(text: S.reconnecting, busy: true)];
    if (_room.weak) return [const StageStrip(text: Mt.weak)];
    return const [];
  }
}

/// The stage's top bar (L2): picture-in-picture, the title over the running time and the person's connection, Chat
/// (a dot when something new came) and People with their number (a dot for a host when someone knocks).
class _TopBar extends StatelessWidget {
  const _TopBar({required this.session, required this.room});
  final MeetingSession session;
  final MeetingRoom room;

  @override
  Widget build(BuildContext context) {
    final text = Theme.of(context).textTheme;
    final meeting = session.meeting;
    final unread = (session.chat?.unread ?? 0) > 0;
    return Frosted(
      child: SafeArea(
        bottom: false,
        child: ConstrainedBox(
          constraints: const BoxConstraints(minHeight: MeetingLook.topBarHeight),
          child: Row(
            children: [
              if (session.call.canPictureInPicture)
                IconButton(
                  tooltip: Mt.minimise,
                  onPressed: () => session.call.enterPictureInPicture(),
                  icon: const Icon(Icons.keyboard_arrow_down_rounded),
                )
              else
                const SizedBox(width: BpmTokens.edge),
              Expanded(
                child: Column(
                  mainAxisSize: MainAxisSize.min,
                  crossAxisAlignment: CrossAxisAlignment.start,
                  children: [
                    Text(Mt.stageTitle(session.where), maxLines: 1, overflow: TextOverflow.ellipsis, style: text.titleMedium),
                    Row(
                      children: [
                        if (meeting.startedAt.millisecondsSinceEpoch > 0) ...[
                          _Clock(since: meeting.startedAt),
                          const SizedBox(width: BpmTokens.sm),
                        ],
                        QualityBars(room.me.connectionQuality),
                      ],
                    ),
                  ],
                ),
              ),
              _TopButton(
                icon: Icons.chat_bubble_outline_rounded,
                label: unread ? Mt.chatUnread : Mt.chat,
                dot: unread,
                onPressed: () => showMeetingChat(context, session),
              ),
              const SizedBox(width: BpmTokens.xs),
              _TopButton(
                icon: Icons.people_alt_outlined,
                text: '${room.count}',
                label: Mt.peopleCount(room.count),
                dot: meeting.isHost && meeting.knocking.isNotEmpty,
                onPressed: () => showPeople(context, session),
              ),
              const SizedBox(width: BpmTokens.sm),
            ],
          ),
        ),
      ),
    );
  }
}

/// A 36 px pill with an icon (and a number) in a 48 px target; a red dot when something waits.
class _TopButton extends StatelessWidget {
  const _TopButton({required this.icon, required this.label, required this.onPressed, this.text, this.dot = false});
  final IconData icon;
  final String label;
  final String? text;
  final bool dot;
  final VoidCallback onPressed;

  @override
  Widget build(BuildContext context) => Semantics(
    button: true,
    label: label,
    excludeSemantics: true,
    child: InkWell(
      onTap: onPressed,
      customBorder: const StadiumBorder(),
      child: ConstrainedBox(
        constraints: const BoxConstraints(minHeight: BpmTokens.touch, minWidth: BpmTokens.touch),
        child: Center(
          child: Stack(
            clipBehavior: Clip.none,
            children: [
              Container(
                height: MeetingLook.topButton,
                padding: const EdgeInsets.symmetric(horizontal: BpmTokens.sm),
                decoration: const ShapeDecoration(
                  color: BpmTokens.surface,
                  shape: StadiumBorder(side: BorderSide(color: BpmTokens.contour)),
                ),
                child: Row(
                  mainAxisSize: MainAxisSize.min,
                  children: [
                    Icon(icon, size: MeetingLook.inlineIcon, color: BpmTokens.textStrong),
                    if (text != null) ...[const SizedBox(width: BpmTokens.xs), Text(text!, style: Theme.of(context).textTheme.labelLarge)],
                  ],
                ),
              ),
              if (dot) const Positioned(top: 0, right: 0, child: CountBadge(dot: true)),
            ],
          ),
        ),
      ),
    ),
  );
}

/// How long the meeting has run ("12:41", "1:02:07"), ticking every second.
class _Clock extends StatefulWidget {
  const _Clock({required this.since});
  final DateTime since;

  @override
  State<_Clock> createState() => _ClockState();
}

class _ClockState extends State<_Clock> {
  late final Timer _tick;

  @override
  void initState() {
    super.initState();
    _tick = Timer.periodic(const Duration(seconds: 1), (_) => setState(() {}));
  }

  @override
  void dispose() {
    _tick.cancel();
    super.dispose();
  }

  @override
  Widget build(BuildContext context) {
    final span = DateTime.now().toUtc().difference(widget.since.toUtc());
    final seconds = span.isNegative ? 0 : span.inSeconds;
    String two(int n) => n.toString().padLeft(2, '0');
    final hours = seconds ~/ 3600;
    final shown = hours > 0 ? '$hours:${two(seconds ~/ 60 % 60)}:${two(seconds % 60)}' : '${seconds ~/ 60}:${two(seconds % 60)}';
    return Text(shown, softWrap: false, style: Theme.of(context).textTheme.bodySmall);
  }
}

/// The stage's controls (L2): six buttons, each saying what it does.
class _Controls extends StatelessWidget {
  const _Controls({required this.session, required this.room});
  final MeetingSession session;
  final MeetingRoom room;

  @override
  Widget build(BuildContext context) {
    final mic = room.micOn;
    final camera = room.cameraOn;
    final hand = room.handRaised;
    return Frosted(
      top: false,
      child: SafeArea(
        top: false,
        child: Padding(
          padding: const EdgeInsets.fromLTRB(BpmTokens.md, BpmTokens.sm, BpmTokens.md, BpmTokens.sm),
          child: Row(
            crossAxisAlignment: CrossAxisAlignment.start,
            children: [
              Expanded(
                child: ControlButton(
                  icon: mic ? Icons.mic_rounded : Icons.mic_off_rounded,
                  label: mic ? Mt.mute : Mt.unmute,
                  tone: mic ? ControlTone.idle : ControlTone.off,
                  onPressed: session.toggleMic,
                ),
              ),
              Expanded(
                child: ControlButton(
                  icon: camera ? Icons.videocam_rounded : Icons.videocam_off_rounded,
                  label: camera ? Mt.stopVideo : Mt.startVideo,
                  tone: camera ? ControlTone.idle : ControlTone.off,
                  onPressed: session.toggleCamera,
                ),
              ),
              Expanded(
                child: ControlButton(
                  icon: Icons.back_hand_rounded,
                  label: hand ? Mt.lower : Mt.raise,
                  hint: hand ? Mt.lowerYourHand : Mt.raiseHand,
                  tone: hand ? ControlTone.on : ControlTone.idle,
                  onPressed: room.toggleHand,
                ),
              ),
              Expanded(
                child: _ReactButton(palette: room.palette, onPick: room.react),
              ),
              Expanded(
                child: ControlButton(icon: Icons.more_horiz_rounded, label: S.more, onPressed: () => showMore(context, session)),
              ),
              Expanded(
                child: ControlButton(icon: Icons.call_end_rounded, label: Mt.leave, tone: ControlTone.leave, onPressed: session.leave),
              ),
            ],
          ),
        ),
      ),
    );
  }
}

/// React: the meeting's palette in a small popover over the button (two rows of four).
class _ReactButton extends StatefulWidget {
  const _ReactButton({required this.palette, required this.onPick});
  final List<String> palette;
  final void Function(String emoji) onPick;

  @override
  State<_ReactButton> createState() => _ReactButtonState();
}

class _ReactButtonState extends State<_ReactButton> {
  final _menu = MenuController();

  @override
  Widget build(BuildContext context) {
    const columns = 4;
    return MenuAnchor(
      controller: _menu,
      style: MenuStyle(
        backgroundColor: const WidgetStatePropertyAll(BpmTokens.surface),
        surfaceTintColor: const WidgetStatePropertyAll(Colors.transparent),
        elevation: const WidgetStatePropertyAll(0),
        padding: const WidgetStatePropertyAll(EdgeInsets.all(BpmTokens.xs)),
        shape: WidgetStatePropertyAll(
          RoundedRectangleBorder(
            borderRadius: BorderRadius.circular(BpmTokens.radiusCard),
            side: const BorderSide(color: BpmTokens.contour),
          ),
        ),
      ),
      menuChildren: [
        Semantics(
          label: Mt.sendReaction,
          container: true,
          child: SizedBox(
            width: columns * BpmTokens.touch,
            child: Wrap(
              children: [
                for (final emoji in widget.palette)
                  Semantics(
                    button: true,
                    label: Mt.sendEmoji(emoji),
                    excludeSemantics: true,
                    child: InkResponse(
                      onTap: () {
                        _menu.close();
                        widget.onPick(emoji);
                      },
                      child: SizedBox(
                        width: BpmTokens.touch,
                        height: BpmTokens.touch,
                        child: Center(child: Text(emoji, style: Theme.of(context).textTheme.headlineMedium)),
                      ),
                    ),
                  ),
              ],
            ),
          ),
        ),
      ],
      builder: (context, menu, _) => ControlButton(
        icon: Icons.add_reaction_outlined,
        label: Mt.react,
        hint: Mt.sendReaction,
        onPressed: widget.palette.isEmpty ? null : () => menu.isOpen ? menu.close() : menu.open(),
      ),
    );
  }
}
