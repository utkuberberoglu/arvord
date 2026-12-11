import 'dart:async';

import 'package:flutter/material.dart';
import 'package:livekit_client/livekit_client.dart';

import '../app_services.dart';
import '../l10n/strings.dart';
import '../ui/ui.dart';
import '../phone.dart';
import 'meeting_devices.dart';
import 'meeting_look.dart';
import 'meeting_session.dart';
import 'meeting_sheets.dart';
import 'meeting_widgets.dart';
import 'meetings_strings.dart';

/// Before going in (EXPERIENCE.md §12 "Prejoin", "At the door"): where the meeting is, who started it and who is inside,
/// the camera's 16:9 preview (or the person's initials), the microphone and camera as they really are - starting, on,
/// off, could not start, no camera, not allowed (with Open Settings) -, Flip and Audio. Join waits while the camera
/// starts; a locked meeting is asked to join, and then the person waits at the door with Cancel.
class PrejoinView extends StatelessWidget {
  const PrejoinView({super.key, required this.session});
  final MeetingSession session;

  @override
  Widget build(BuildContext context) {
    final devices = session.devices;
    final meeting = session.meeting;
    final text = Theme.of(context).textTheme;
    final phase = session.phase;
    final askToJoin = meeting.isLocked && !meeting.isHost;
    final Widget bar = switch (phase) {
      MeetingPhase.knocking => ActionBar(
        note: Mt.waiting,
        noteTone: Tone.attention,
        noteAction: const SizedBox(
          width: MeetingLook.spinner,
          height: MeetingLook.spinner,
          child: CircularProgressIndicator(strokeWidth: 2),
        ),
        actions: [BarAction(S.cancel, session.stopWaiting)],
      ),
      MeetingPhase.joining => ActionBar(actions: [BarAction(askToJoin ? Mt.askToJoin : Mt.join, null, primary: true, busy: true)]),
      _ => ActionBar(
        actions: [BarAction(askToJoin ? Mt.askToJoin : Mt.join, session.joinable ? () => unawaited(session.join()) : null, primary: true)],
      ),
    };
    return Scaffold(
      appBar: PushedBar(
        title: '',
        leading: IconButton(tooltip: S.close, onPressed: () => Navigator.of(context).maybePop(), icon: const Icon(Icons.close_rounded)),
      ),
      body: SingleChildScrollView(
        padding: const EdgeInsets.all(BpmTokens.edge),
        child: Center(
          child: ConstrainedBox(
            constraints: const BoxConstraints(maxWidth: BpmTokens.maxContentWidth),
            child: Column(
              crossAxisAlignment: CrossAxisAlignment.stretch,
              children: [
                Text(Mt.meetingIn(session.where), style: text.headlineMedium),
                const SizedBox(height: BpmTokens.sm),
                Row(
                  children: [
                    PeopleStack(people: meeting.people),
                    if (meeting.people.isNotEmpty) const SizedBox(width: BpmTokens.sm),
                    Expanded(child: Text(Mt.startedBy(meeting.startedBy, meeting.people.length), style: text.bodySmall)),
                  ],
                ),
                const SizedBox(height: BpmTokens.lg),
                _Preview(devices: devices),
                const SizedBox(height: BpmTokens.sm),
                _CameraLine(devices: devices),
                _MicLine(devices: devices),
                const SizedBox(height: BpmTokens.md),
                _Toggles(devices: devices),
                if (session.note.isNotEmpty) ...[
                  const SizedBox(height: BpmTokens.md),
                  Semantics(
                    liveRegion: true,
                    child: Text(session.note, style: text.bodyMedium?.copyWith(color: BpmTokens.errorInk)),
                  ),
                ],
              ],
            ),
          ),
        ),
      ),
      bottomNavigationBar: bar,
    );
  }
}

/// The camera's picture as the others will see it - or the person's initials when it is off.
class _Preview extends StatelessWidget {
  const _Preview({required this.devices});
  final MeetingDevices devices;

  @override
  Widget build(BuildContext context) {
    final preview = devices.preview;
    final name = AppServices.of(context).me.me?.name ?? '';
    return AspectRatio(
      aspectRatio: MeetingLook.aspect,
      child: ClipRRect(
        borderRadius: BorderRadius.circular(BpmTokens.radiusCard),
        child: ColoredBox(
          color: BpmTokens.linkTint10,
          child: devices.camera == CameraState.on && preview != null
              ? VideoTrackRenderer(preview, fit: VideoViewFit.cover)
              : Center(
                  child: devices.camera == CameraState.starting
                      ? const CircularProgressIndicator()
                      : MeetingFace(name: name, size: MeetingLook.faceLarge),
                ),
        ),
      ),
    );
  }
}

/// What the camera really does, in words; not allowed: Open Settings.
class _CameraLine extends StatelessWidget {
  const _CameraLine({required this.devices});
  final MeetingDevices devices;

  @override
  Widget build(BuildContext context) => switch (devices.camera) {
    CameraState.on => const SizedBox.shrink(),
    CameraState.starting => const _DeviceLine(Mt.cameraStarting),
    CameraState.off => const _DeviceLine(Mt.cameraOff),
    CameraState.failed => const _DeviceLine(Mt.cameraFailed, problem: true),
    CameraState.none => const _DeviceLine(Mt.cameraNone),
    CameraState.blocked => const _DeviceLine(Mt.cameraBlocked, problem: true, settings: true),
  };
}

class _MicLine extends StatelessWidget {
  const _MicLine({required this.devices});
  final MeetingDevices devices;

  @override
  Widget build(BuildContext context) => switch (devices.mic) {
    MicState.on => const _DeviceLine(Mt.micOn),
    MicState.off => const _DeviceLine(Mt.micOff),
    MicState.failed => const _DeviceLine(Mt.micFailed, problem: true),
    MicState.blocked => const _DeviceLine(Mt.micBlocked, problem: true, settings: true),
  };
}

class _DeviceLine extends StatelessWidget {
  const _DeviceLine(this.text, {this.problem = false, this.settings = false});
  final String text;
  final bool problem;
  final bool settings;

  @override
  Widget build(BuildContext context) => Semantics(
    liveRegion: true,
    child: Row(
      children: [
        Expanded(
          child: Padding(
            padding: const EdgeInsets.symmetric(vertical: BpmTokens.xs),
            child: Text(
              text,
              style: Theme.of(context).textTheme.bodySmall?.copyWith(color: problem ? BpmTokens.errorInk : BpmTokens.textMuted),
            ),
          ),
        ),
        if (settings) TextButton(onPressed: () => unawaited(Phone.openSettings()), child: const Text(S.openSettings)),
      ],
    ),
  );
}

/// Microphone, Camera, Flip, Audio - each saying what it does ("Mute", "Start camera").
class _Toggles extends StatelessWidget {
  const _Toggles({required this.devices});
  final MeetingDevices devices;

  @override
  Widget build(BuildContext context) {
    final micOn = devices.mic == MicState.on;
    final camera = devices.camera;
    final cameraOn = camera == CameraState.on || camera == CameraState.starting;
    return Row(
      crossAxisAlignment: CrossAxisAlignment.start,
      children: [
        Expanded(
          child: ControlButton(
            icon: micOn ? Icons.mic_rounded : Icons.mic_off_rounded,
            label: micOn ? Mt.mute : Mt.unmute,
            tone: micOn ? ControlTone.idle : ControlTone.off,
            onPressed: () => unawaited(devices.setMic(!micOn)),
          ),
        ),
        Expanded(
          child: ControlButton(
            icon: cameraOn ? Icons.videocam_rounded : Icons.videocam_off_rounded,
            label: cameraOn ? Mt.stopCamera : Mt.startCamera,
            tone: cameraOn ? ControlTone.idle : ControlTone.off,
            onPressed: camera == CameraState.none || camera == CameraState.starting ? null : () => unawaited(devices.setCamera(!cameraOn)),
          ),
        ),
        if (devices.canFlip)
          Expanded(
            child: ControlButton(
              icon: Icons.cameraswitch_rounded,
              label: Mt.flip,
              hint: Mt.flipCamera,
              onPressed: camera == CameraState.on ? () => unawaited(devices.flip()) : null,
            ),
          ),
        Expanded(
          child: ControlButton(icon: Icons.volume_up_rounded, label: Mt.audio, onPressed: () => unawaited(showAudio(context, devices))),
        ),
      ],
    );
  }
}
