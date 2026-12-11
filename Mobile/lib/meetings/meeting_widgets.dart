import 'package:flutter/material.dart';
import 'package:livekit_client/livekit_client.dart';

import '../api/models.g.dart';
import '../ui/ui.dart';
import 'meeting_look.dart';
import 'meetings_strings.dart';

/// How a meeting control looks: idle, off (the microphone or camera is off), on (a raised hand), or Leave.
enum ControlTone { idle, off, on, leave }

/// A meeting control (mockup "mb"): a 48 px round button with a word under it that says what it does ("Mute",
/// "Start video"). Off is the error tones with a slashed icon; Leave is red.
class ControlButton extends StatelessWidget {
  const ControlButton({super.key, required this.icon, required this.label, this.onPressed, this.tone = ControlTone.idle, this.hint});
  final IconData icon;
  final String label;
  final VoidCallback? onPressed;
  final ControlTone tone;

  /// For screen readers when the word alone is not enough ("Flip" → "Flip camera").
  final String? hint;

  @override
  Widget build(BuildContext context) {
    final attention = BpmTokens.tones[Tone.attention]!;
    final (fill, edge, ink) = switch (tone) {
      ControlTone.idle => (BpmTokens.surface, BpmTokens.contour, BpmTokens.textStrong),
      ControlTone.off => (BpmTokens.errorBg, BpmTokens.errorBg, BpmTokens.errorInk),
      ControlTone.on => (attention.fill, attention.fill, attention.ink),
      ControlTone.leave => (BpmTokens.error, BpmTokens.error, BpmTokens.surface),
    };
    final enabled = onPressed != null;
    return Semantics(
      button: true,
      enabled: enabled,
      label: hint ?? label,
      excludeSemantics: true,
      child: InkResponse(
        onTap: onPressed,
        radius: BpmTokens.touch / 2 + BpmTokens.xs,
        child: Opacity(
          opacity: enabled ? 1 : 0.4,
          child: Padding(
            padding: const EdgeInsets.symmetric(vertical: BpmTokens.xs),
            child: Column(
              mainAxisSize: MainAxisSize.min,
              children: [
                Container(
                  width: BpmTokens.touch,
                  height: BpmTokens.touch,
                  decoration: BoxDecoration(
                    color: fill,
                    shape: BoxShape.circle,
                    border: Border.all(color: edge),
                  ),
                  child: Icon(icon, color: ink),
                ),
                const SizedBox(height: BpmTokens.xs),
                Text(
                  label,
                  maxLines: 2,
                  textAlign: TextAlign.center,
                  style: Theme.of(
                    context,
                  ).textTheme.labelSmall?.copyWith(color: tone == ControlTone.leave ? BpmTokens.errorInk : BpmTokens.textBody),
                ),
              ],
            ),
          ),
        ),
      ),
    );
  }
}

/// A person's connection as three bars (the media server measures it), with its word for screen readers.
class QualityBars extends StatelessWidget {
  const QualityBars(this.quality, {super.key});
  final ConnectionQuality quality;

  static String wordOf(ConnectionQuality quality) => switch (quality) {
    ConnectionQuality.excellent || ConnectionQuality.good => Mt.goodConnection,
    ConnectionQuality.poor => Mt.weakConnection,
    ConnectionQuality.lost => Mt.lostConnection,
    ConnectionQuality.unknown => Mt.unmeasured,
  };

  static bool isPoor(ConnectionQuality quality) => quality == ConnectionQuality.poor || quality == ConnectionQuality.lost;

  @override
  Widget build(BuildContext context) {
    final colors = MeetingLook.bars(quality);
    return Semantics(
      label: wordOf(quality),
      excludeSemantics: true,
      child: SizedBox(
        height: MeetingLook.barHeights.last,
        child: Row(
          mainAxisSize: MainAxisSize.min,
          crossAxisAlignment: CrossAxisAlignment.end,
          children: [
            for (var i = 0; i < colors.length; i++) ...[
              if (i > 0) const SizedBox(width: MeetingLook.barGap),
              Container(
                width: MeetingLook.barWidth,
                height: MeetingLook.barHeights[i],
                decoration: BoxDecoration(color: colors[i], borderRadius: BorderRadius.circular(MeetingLook.barRadius)),
              ),
            ],
          ],
        ),
      ),
    );
  }
}

/// A person's initials where there is no picture: a white circle on the tile's tint (mockup), brand initials.
class MeetingFace extends StatelessWidget {
  const MeetingFace({super.key, required this.name, required this.size});
  final String name;
  final double size;

  @override
  Widget build(BuildContext context) {
    final text = size >= MeetingLook.faceLarge ? Theme.of(context).textTheme.headlineMedium : Theme.of(context).textTheme.titleSmall;
    return Container(
      width: size,
      height: size,
      alignment: Alignment.center,
      decoration: const BoxDecoration(color: BpmTokens.surface, shape: BoxShape.circle),
      child: Text(PersonAvatar.initialsOf(name), style: text?.copyWith(color: BpmTokens.link)),
    );
  }
}

/// Who is in a meeting before going in: up to four overlapping avatars, then "+2".
class PeopleStack extends StatelessWidget {
  const PeopleStack({super.key, required this.people});
  final List<PersonOptionDto> people;

  @override
  Widget build(BuildContext context) {
    if (people.isEmpty) return const SizedBox.shrink();
    final shown = people.take(MeetingLook.stackShown).toList();
    return ExcludeSemantics(
      child: Row(
        mainAxisSize: MainAxisSize.min,
        children: [
          SizedBox(
            width: MeetingLook.stackAvatar + (shown.length - 1) * (MeetingLook.stackAvatar - MeetingLook.stackOverlap),
            height: MeetingLook.stackAvatar,
            child: Stack(
              children: [
                for (var i = 0; i < shown.length; i++)
                  Positioned(
                    left: i * (MeetingLook.stackAvatar - MeetingLook.stackOverlap),
                    child: Container(
                      decoration: BoxDecoration(
                        shape: BoxShape.circle,
                        border: Border.all(color: BpmTokens.surface, width: MeetingLook.ring),
                      ),
                      child: PersonAvatar(name: shown[i].name, userId: shown[i].id, size: MeetingLook.stackAvatar - 2 * MeetingLook.ring),
                    ),
                  ),
              ],
            ),
          ),
          if (people.length > MeetingLook.stackShown) ...[
            const SizedBox(width: BpmTokens.xs),
            Text(Mt.more(people.length - MeetingLook.stackShown), style: Theme.of(context).textTheme.labelMedium),
          ],
        ],
      ),
    );
  }
}

/// A full-screen sentence where the meeting is not (yet, or any more): why, and what the person can do.
class MeetingNotice extends StatelessWidget {
  const MeetingNotice({super.key, required this.text, this.actions = const []});
  final String text;
  final List<Widget> actions;

  @override
  Widget build(BuildContext context) {
    return Center(
      child: SingleChildScrollView(
        padding: const EdgeInsets.all(BpmTokens.xl),
        child: Column(
          mainAxisSize: MainAxisSize.min,
          children: [
            Semantics(
              liveRegion: true,
              child: Text(text, textAlign: TextAlign.center, style: Theme.of(context).textTheme.titleMedium),
            ),
            const SizedBox(height: BpmTokens.lg),
            Wrap(spacing: BpmTokens.md, runSpacing: BpmTokens.sm, alignment: WrapAlignment.center, children: actions),
          ],
        ),
      ),
    );
  }
}

/// The stage's strip under the top bar: a weak connection, reconnecting (with a spinner), could not reconnect.
class StageStrip extends StatelessWidget {
  const StageStrip({super.key, required this.text, this.busy = false, this.danger = false, this.actions = const []});
  final String text;
  final bool busy;
  final bool danger;
  final List<Widget> actions;

  @override
  Widget build(BuildContext context) {
    final colors = BpmTokens.tones[danger ? Tone.danger : Tone.attention]!;
    return Semantics(
      liveRegion: true,
      child: Container(
        constraints: const BoxConstraints(minHeight: MeetingLook.stripHeight),
        color: colors.fill,
        padding: const EdgeInsets.symmetric(horizontal: BpmTokens.edge),
        child: Row(
          children: [
            if (busy) ...[
              SizedBox(
                width: MeetingLook.spinner,
                height: MeetingLook.spinner,
                child: CircularProgressIndicator(strokeWidth: 2, color: colors.ink),
              ),
              const SizedBox(width: BpmTokens.sm),
            ],
            Expanded(
              child: Text(text, style: Theme.of(context).textTheme.bodySmall?.copyWith(color: colors.ink)),
            ),
            ...actions,
          ],
        ),
      ),
    );
  }
}
