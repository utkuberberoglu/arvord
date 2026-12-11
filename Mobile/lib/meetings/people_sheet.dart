import 'dart:async';

import 'package:flutter/material.dart';
import 'package:livekit_client/livekit_client.dart';

import '../api/models.g.dart';
import '../l10n/strings.dart';
import '../ui/ui.dart';
import 'meeting_look.dart';
import 'meeting_room.dart';
import 'meeting_session.dart';
import 'meeting_sheets.dart';
import 'meeting_widgets.dart';
import 'meetings_strings.dart';

/// People in the meeting (EXPERIENCE.md §12): everyone - the raised hands first, in the order they went up -, with a
/// host's badge, their microphone and connection. A host also sees who is at the door (Let in / Turn away, Let everyone
/// in), the lock, Mute everyone and Attendance, and on each person Mute, Lower hand and Remove (which asks). Who is in it
/// is the media server's; who runs it and who knocks, the backend's.
Future<void> showPeople(BuildContext context, MeetingSession session) => showModalBottomSheet<void>(
  context: context,
  isScrollControlled: true,
  builder: (sheet) => SafeArea(
    child: ConstrainedBox(
      constraints: BoxConstraints(maxHeight: MediaQuery.sizeOf(sheet).height * MeetingLook.sheetMax),
      child: ListenableBuilder(
        listenable: Listenable.merge([session, ?session.room]),
        builder: (sheet, _) => _People(session: session),
      ),
    ),
  ),
);

class _People extends StatelessWidget {
  const _People({required this.session});
  final MeetingSession session;

  @override
  Widget build(BuildContext context) {
    final room = session.room;
    if (room == null) return const SizedBox.shrink();
    final meeting = session.meeting;
    final host = meeting.isHost;
    final everyone = room.byHand;
    final raised = everyone.where((p) => MeetingRoom.handOf(p) != null).toList();
    return Column(
      mainAxisSize: MainAxisSize.min,
      crossAxisAlignment: CrossAxisAlignment.stretch,
      children: [
        SheetTitle(Mt.peopleCount(room.count)),
        Flexible(
          child: ListView(
            shrinkWrap: true,
            padding: const EdgeInsets.fromLTRB(BpmTokens.edge, 0, BpmTokens.edge, BpmTokens.edge),
            children: [
              if (host && meeting.knocking.isNotEmpty) ...[
                ListHeader(
                  Mt.atTheDoor(meeting.knocking.length),
                  action: Mt.letEveryoneIn,
                  onAction: () => unawaited(session.letEveryoneIn()),
                ),
                BpmGroup(
                  children: [for (final person in meeting.knocking) _DoorRow(session: session, person: person)],
                ),
                const SizedBox(height: BpmTokens.md),
              ],
              if (host) ...[
                BpmGroup(
                  children: [
                    LockSwitch(session: session),
                    ListTile(
                      leading: const Icon(Icons.mic_off_rounded),
                      title: const Text(Mt.muteEveryone),
                      onTap: () => unawaited(session.host((api) => api.muteEveryone())),
                    ),
                    ListTile(
                      leading: const Icon(Icons.fact_check_outlined),
                      title: const Text(Mt.attendance),
                      onTap: () => unawaited(showAttendance(context, session)),
                    ),
                  ],
                ),
                const SizedBox(height: BpmTokens.md),
              ],
              BpmGroup(
                children: [for (final person in everyone) _PersonRow(session: session, person: person, handAt: raised.indexOf(person))],
              ),
            ],
          ),
        ),
      ],
    );
  }
}

class _DoorRow extends StatelessWidget {
  const _DoorRow({required this.session, required this.person});
  final MeetingSession session;
  final PersonOptionDto person;

  @override
  Widget build(BuildContext context) => Padding(
    padding: const EdgeInsets.symmetric(horizontal: BpmTokens.md, vertical: BpmTokens.sm),
    child: Row(
      children: [
        PersonAvatar(name: person.name, userId: person.id),
        const SizedBox(width: BpmTokens.md),
        Expanded(child: Text(person.name, style: Theme.of(context).textTheme.titleSmall)),
        OutlinedButton(onPressed: () => unawaited(session.host((api) => api.turnAway(person.id))), child: const Text(Mt.turnAway)),
        const SizedBox(width: BpmTokens.sm),
        FilledButton(onPressed: () => unawaited(session.host((api) => api.letIn(person.id))), child: const Text(Mt.letIn)),
      ],
    ),
  );
}

enum _HostAction { mute, lowerHand, remove }

class _PersonRow extends StatelessWidget {
  const _PersonRow({required this.session, required this.person, required this.handAt});
  final MeetingSession session;
  final Participant person;

  /// Where their hand is in the queue (0 the first); -1 down.
  final int handAt;

  @override
  Widget build(BuildContext context) {
    final text = Theme.of(context).textTheme;
    final me = person is LocalParticipant;
    final name = MeetingRoom.nameOf(person);
    final micOn = person.isMicrophoneEnabled();
    final isHost = session.isHost(person.identity);
    return Padding(
      padding: const EdgeInsets.only(left: BpmTokens.md),
      child: ConstrainedBox(
        constraints: const BoxConstraints(minHeight: BpmTokens.touch + BpmTokens.lg),
        child: Row(
          children: [
            PersonAvatar(name: name, userId: person.identity),
            const SizedBox(width: BpmTokens.md),
            Expanded(
              child: Column(
                mainAxisSize: MainAxisSize.min,
                crossAxisAlignment: CrossAxisAlignment.start,
                children: [
                  Text(me ? Mt.yours(name) : name, style: text.titleSmall),
                  if (isHost) ...[const SizedBox(height: BpmTokens.xs), const ToneChip(label: Mt.host)],
                ],
              ),
            ),
            if (handAt >= 0) ...[
              Semantics(
                label: Mt.handOrder(handAt + 1),
                excludeSemantics: true,
                child: ToneChip(label: '${handAt + 1}', icon: Icons.back_hand_rounded, tone: Tone.attention),
              ),
              const SizedBox(width: BpmTokens.sm),
            ],
            Semantics(
              label: micOn ? Mt.micOnLabel : Mt.mutedLabel,
              excludeSemantics: true,
              child: Icon(
                micOn ? Icons.mic_rounded : Icons.mic_off_rounded,
                size: MeetingLook.inlineIcon,
                color: micOn ? BpmTokens.textMuted : BpmTokens.errorInk,
              ),
            ),
            const SizedBox(width: BpmTokens.sm),
            QualityBars(person.connectionQuality),
            if (session.meeting.isHost && !me)
              PopupMenuButton<_HostAction>(
                tooltip: Mt.actionsFor(name),
                icon: const Icon(Icons.more_vert_rounded),
                onSelected: (action) => unawaited(_act(context, action, name)),
                itemBuilder: (_) => [
                  if (micOn) const PopupMenuItem(value: _HostAction.mute, child: Text(Mt.mute)),
                  if (handAt >= 0) const PopupMenuItem(value: _HostAction.lowerHand, child: Text(Mt.lowerHand)),
                  PopupMenuItem(
                    value: _HostAction.remove,
                    child: Text(Mt.remove, style: text.bodyMedium?.copyWith(color: BpmTokens.errorInk)),
                  ),
                ],
              )
            else
              const SizedBox(width: BpmTokens.md),
          ],
        ),
      ),
    );
  }

  Future<void> _act(BuildContext context, _HostAction action, String name) async {
    final who = person.identity;
    switch (action) {
      case _HostAction.mute:
        await session.host((api) => api.mute(who));
      case _HostAction.lowerHand:
        await session.host((api) => api.lowerHand(who));
      case _HostAction.remove:
        if (await _askRemove(context, name)) await session.host((api) => api.remove(who));
    }
  }

  static Future<bool> _askRemove(BuildContext context, String name) async =>
      await showDialog<bool>(
        context: context,
        builder: (dialog) => AlertDialog(
          title: Text(Mt.removeAsk(name)),
          content: const Text(Mt.removeLine),
          actions: [
            OutlinedButton(onPressed: () => Navigator.of(dialog).pop(false), child: const Text(S.cancel)),
            FilledButton(
              style: FilledButton.styleFrom(backgroundColor: BpmTokens.error),
              onPressed: () => Navigator.of(dialog).pop(true),
              child: const Text(Mt.remove),
            ),
          ],
        ),
      ) ??
      false;
}
