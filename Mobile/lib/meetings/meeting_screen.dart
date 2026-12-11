import 'dart:async';

import 'package:flutter/material.dart';
import 'package:flutter/services.dart';

import '../app_services.dart';
import '../l10n/strings.dart';
import '../ui/ui.dart';
import 'meeting_room.dart';
import 'meeting_session.dart';
import 'meeting_widgets.dart';
import 'meetings_strings.dart';
import 'prejoin_view.dart';
import 'stage_view.dart';

// The meetings the person asked to go into again from "You left the meeting." - they skip the prejoin.
final _rejoining = <String>{};

/// A meeting, over the tabs (Navigation.openMeeting; EXPERIENCE.md §12): its page and the camera before going in, the
/// door of a locked one, the stage, and why it ended. The stage may turn to landscape - the rest of the app stays
/// upright (main.dart) and is put back so when the screen goes. Leaving does not ask: the screen closes and a snackbar
/// offers Rejoin. In the background the meeting's sound goes on (Android: the ongoing notification; iPhone: the audio
/// background mode); the camera pauses until the app is back, unless the stage is in picture-in-picture.
class MeetingScreen extends StatefulWidget {
  const MeetingScreen({super.key, required this.meetingId});
  final String meetingId;

  @override
  State<MeetingScreen> createState() => _MeetingScreenState();
}

class _MeetingScreenState extends State<MeetingScreen> with WidgetsBindingObserver {
  late final AppServices _services;
  late final MeetingSession _session;
  StreamSubscription<String>? _notes;
  bool _started = false;
  bool _closing = false;
  bool _appAway = false;
  bool? _turns;
  MeetingPhase? _phase;
  ModalRoute<Object?>? _route;

  @override
  void didChangeDependencies() {
    super.didChangeDependencies();
    _route = ModalRoute.of(context);
    if (_started) return;
    _started = true;
    _services = AppServices.of(context);
    _session = MeetingSession(_services, widget.meetingId)..addListener(_changed);
    _session.call.pictureInPicture.addListener(_awayChanged);
    _notes = _session.notes.listen((text) {
      if (mounted) showSnack(context, text, tone: Tone.danger);
    });
    WidgetsBinding.instance.addObserver(this);
    unawaited(_session.start(rejoin: _rejoining.remove(widget.meetingId)));
  }

  @override
  void dispose() {
    WidgetsBinding.instance.removeObserver(this);
    unawaited(_notes?.cancel());
    _session.call.pictureInPicture.removeListener(_awayChanged);
    _session.removeListener(_changed);
    _session.dispose();
    unawaited(SystemChrome.setPreferredOrientations(const [DeviceOrientation.portraitUp]));
    super.dispose();
  }

  @override
  void didChangeAppLifecycleState(AppLifecycleState state) {
    _appAway = state == AppLifecycleState.paused || state == AppLifecycleState.hidden;
    _awayChanged();
  }

  void _awayChanged() => unawaited(_session.background(_appAway && !_session.call.pictureInPicture.value));

  void _changed() {
    final phase = _session.phase;
    if (phase == _phase) return;
    final wasStage = _phase == MeetingPhase.stage;
    _phase = phase;
    _turn(phase == MeetingPhase.stage);
    // Off the stage, its sheets (chat, people, more) go with it.
    if (wasStage && mounted) Navigator.of(context).popUntil((r) => r == _route || r.isFirst);
    if (phase == MeetingPhase.out && _session.out == MeetingOut.left) _left();
  }

  void _turn(bool turns) {
    if (_turns == turns) return;
    _turns = turns;
    unawaited(
      SystemChrome.setPreferredOrientations(
        turns
            ? const [DeviceOrientation.portraitUp, DeviceOrientation.landscapeLeft, DeviceOrientation.landscapeRight]
            : const [DeviceOrientation.portraitUp],
      ),
    );
  }

  // The person left: back where they were, with Rejoin for a moment.
  void _left() {
    if (_closing || !mounted) return;
    _closing = true;
    final id = widget.meetingId;
    final navigation = _services.navigation;
    Navigator.of(context).pop();
    final root = navigation.rootKey.currentContext;
    if (root == null) return;
    showSnack(
      root,
      Mt.left,
      action: Mt.rejoin,
      onAction: () {
        _rejoining.add(id);
        navigation.openMeeting(id);
      },
    );
  }

  void _close() {
    if (!_closing) Navigator.of(context).maybePop();
  }

  @override
  Widget build(BuildContext context) => ListenableBuilder(
    listenable: _session,
    builder: (context, _) {
      final phase = _session.phase;
      final room = _session.room;
      return PopScope(
        // On the stage, Back does not leave the meeting: it shrinks it into picture-in-picture where it can.
        canPop: phase != MeetingPhase.stage,
        onPopInvokedWithResult: (didPop, _) {
          if (!didPop) unawaited(_session.call.enterPictureInPicture());
        },
        child: switch (phase) {
          MeetingPhase.loading => const _Plain(child: SkeletonList(cards: 2)),
          MeetingPhase.unavailable => _Plain(
            child: MeetingNotice(
              text: _session.note.isEmpty ? Mt.doorEnded : _session.note,
              actions: [
                if (_session.loadFailed) OutlinedButton(onPressed: _session.retry, child: const Text(S.tryAgain)),
                FilledButton(onPressed: _close, child: const Text(S.close)),
              ],
            ),
          ),
          MeetingPhase.prejoin || MeetingPhase.joining || MeetingPhase.knocking => ListenableBuilder(
            listenable: _session.devices,
            builder: (context, _) => PrejoinView(session: _session),
          ),
          MeetingPhase.turnedAway => _Plain(
            child: MeetingNotice(
              text: Mt.turnedAway,
              actions: [
                OutlinedButton(onPressed: () => unawaited(_session.join()), child: const Text(Mt.askAgain)),
                FilledButton(onPressed: _close, child: const Text(S.close)),
              ],
            ),
          ),
          MeetingPhase.stage =>
            room == null ? const _Plain(child: Center(child: CircularProgressIndicator())) : StageView(session: _session, room: room),
          MeetingPhase.out => _Plain(child: _outNotice()),
        },
      );
    },
  );

  Widget _outNotice() => switch (_session.out) {
    MeetingOut.lost => MeetingNotice(
      text: Mt.lost,
      actions: [
        OutlinedButton(onPressed: _close, child: const Text(Mt.leave)),
        FilledButton(onPressed: () => unawaited(_session.rejoin()), child: const Text(Mt.rejoin)),
      ],
    ),
    MeetingOut.removed => _closeOnly(Mt.removed),
    MeetingOut.ended => _closeOnly(Mt.ended),
    MeetingOut.elsewhere => _closeOnly(Mt.elsewhere),
    MeetingOut.left || null => const SizedBox.shrink(),
  };

  Widget _closeOnly(String text) => MeetingNotice(
    text: text,
    actions: [FilledButton(onPressed: _close, child: const Text(S.close))],
  );
}

/// A plain page of the meeting: a top bar with Close over its content.
class _Plain extends StatelessWidget {
  const _Plain({required this.child});
  final Widget child;

  @override
  Widget build(BuildContext context) => Scaffold(
    appBar: PushedBar(
      title: '',
      leading: IconButton(tooltip: S.close, onPressed: () => Navigator.of(context).maybePop(), icon: const Icon(Icons.close_rounded)),
    ),
    body: child,
  );
}
