import 'dart:async';
import 'dart:io';

import 'package:flutter/material.dart';
import 'package:path_provider/path_provider.dart';
import 'package:share_plus/share_plus.dart';

import '../api/api_client.dart';
import '../api/models.g.dart';
import '../ui/ui.dart';
import 'meeting_devices.dart';
import 'meeting_look.dart';
import 'meeting_session.dart';
import 'meetings_strings.dart';

/// A sheet's title row (DESIGN.md "Bottom sheet": headlineSmall, the edge padding).
class SheetTitle extends StatelessWidget {
  const SheetTitle(this.text, {super.key, this.trailing});
  final String text;
  final Widget? trailing;

  @override
  Widget build(BuildContext context) => Padding(
    padding: const EdgeInsets.fromLTRB(BpmTokens.edge, 0, BpmTokens.sm, BpmTokens.sm),
    child: Row(
      children: [
        Expanded(
          child: Semantics(header: true, child: Text(text, style: Theme.of(context).textTheme.headlineSmall)),
        ),
        ?trailing,
      ],
    ),
  );
}

/// More on the stage: flip the camera, where the sound goes, share the screen (Android), and for a host the lock and
/// who came.
Future<void> showMore(BuildContext context, MeetingSession session) => showModalBottomSheet<void>(
  context: context,
  builder: (sheet) => SafeArea(
    child: ListenableBuilder(
      listenable: Listenable.merge([session, ?session.room]),
      builder: (sheet, _) {
        final room = session.room;
        if (room == null) return const SizedBox.shrink();
        void then(VoidCallback action) {
          Navigator.of(sheet).pop();
          action();
        }

        return SingleChildScrollView(
          child: Column(
            mainAxisSize: MainAxisSize.min,
            children: [
              if (session.devices.canFlip)
                ListTile(
                  leading: const Icon(Icons.cameraswitch_rounded),
                  title: const Text(Mt.flipCamera),
                  onTap: () => then(() => unawaited(room.flip())),
                ),
              ListTile(
                leading: const Icon(Icons.volume_up_rounded),
                title: const Text(Mt.audio),
                subtitle: Text(routeName(session.devices.route)),
                onTap: () => then(() => unawaited(showAudio(context, session.devices))),
              ),
              if (Platform.isAndroid)
                ListTile(
                  leading: Icon(room.sharing ? Icons.stop_screen_share_rounded : Icons.screen_share_rounded),
                  title: Text(room.sharing ? Mt.stopSharing : Mt.shareScreen),
                  onTap: () => then(() => unawaited(room.toggleShare())),
                ),
              if (session.meeting.isHost) ...[
                LockSwitch(session: session),
                ListTile(
                  leading: const Icon(Icons.fact_check_outlined),
                  title: const Text(Mt.attendance),
                  onTap: () => then(() => unawaited(showAttendance(context, session))),
                ),
              ],
            ],
          ),
        );
      },
    ),
  ),
);

/// A host's lock: locked, new people knock and wait at the door (the backend: lock and waiting room are one setting).
class LockSwitch extends StatelessWidget {
  const LockSwitch({super.key, required this.session});
  final MeetingSession session;

  @override
  Widget build(BuildContext context) => SwitchListTile(
    secondary: Icon(session.meeting.isLocked ? Icons.lock_rounded : Icons.lock_open_rounded),
    title: const Text(Mt.lockMeeting),
    subtitle: const Text(Mt.lockLine),
    value: session.meeting.isLocked,
    onChanged: (locked) => session.host((api) => api.lock(locked)),
  );
}

String routeName(AudioRoute route) => switch (route) {
  AudioRoute.speaker => Mt.speaker,
  AudioRoute.phone => Mt.phone,
  AudioRoute.headset => Mt.headset,
};

/// Where the meeting's sound goes: the speaker, the phone's earpiece, or a headset when one is connected.
Future<void> showAudio(BuildContext context, MeetingDevices devices) => showModalBottomSheet<void>(
  context: context,
  builder: (sheet) => SafeArea(
    child: ListenableBuilder(
      listenable: devices,
      builder: (sheet, _) => Column(
        mainAxisSize: MainAxisSize.min,
        children: [
          const SheetTitle(Mt.audio),
          for (final (route, icon, line) in const [
            (AudioRoute.speaker, Icons.volume_up_rounded, Mt.speakerLine),
            (AudioRoute.phone, Icons.phone_in_talk_rounded, Mt.phoneLine),
            (AudioRoute.headset, Icons.headphones_rounded, Mt.headsetLine),
          ])
            ListTile(
              leading: Icon(icon),
              title: Text(routeName(route)),
              subtitle: Text(line),
              selected: devices.route == route,
              trailing: devices.route == route ? const Icon(Icons.check_rounded) : null,
              onTap: () {
                unawaited(devices.setRoute(route));
                Navigator.of(sheet).pop();
              },
            ),
        ],
      ),
    ),
  ),
);

/// Who came (a host): when first, until when (or in it now), how long in all, how many times; downloadable.
Future<void> showAttendance(BuildContext context, MeetingSession session) => showModalBottomSheet<void>(
  context: context,
  isScrollControlled: true,
  builder: (sheet) => _Attendance(session: session),
);

class _Attendance extends StatefulWidget {
  const _Attendance({required this.session});
  final MeetingSession session;

  @override
  State<_Attendance> createState() => _AttendanceState();
}

class _AttendanceState extends State<_Attendance> {
  MeetingAttendanceDto? _attendance;
  String? _error;
  String? _downloading;

  @override
  void initState() {
    super.initState();
    unawaited(_load());
  }

  Future<void> _load() async {
    setState(() => _error = null);
    try {
      final attendance = await widget.session.api.attendance();
      if (mounted) setState(() => _attendance = attendance);
    } on ApiException catch (e) {
      if (mounted) setState(() => _error = e.message);
    }
  }

  // The file from the server, then the phone's share sheet (save, mail, ...).
  Future<void> _download(String format) async {
    setState(() => _downloading = format);
    try {
      final file = await widget.session.api.attendanceFile(format);
      final folder = await getTemporaryDirectory();
      final saved = File('${folder.path}/${file.fileName.replaceAll(RegExp(r'[\\/:*?"<>|]'), '_')}');
      await saved.writeAsBytes(file.bytes);
      await SharePlus.instance.share(ShareParams(files: [XFile(saved.path, mimeType: file.contentType)]));
    } on ApiException catch (e) {
      if (mounted) setState(() => _error = e.message);
    } finally {
      if (mounted) setState(() => _downloading = null);
    }
  }

  @override
  Widget build(BuildContext context) {
    final attendance = _attendance;
    final text = Theme.of(context).textTheme;
    final Widget body;
    if (_error != null) {
      body = ErrorState(_error!, onRetry: _load);
    } else if (attendance == null) {
      body = const SkeletonList(cards: 2);
    } else if (attendance.people.isEmpty) {
      body = const EmptyState(Mt.noAttendance);
    } else {
      body = ListView(
        shrinkWrap: true,
        padding: const EdgeInsets.fromLTRB(BpmTokens.edge, 0, BpmTokens.edge, BpmTokens.edge),
        children: [
          BpmGroup(
            children: [
              for (final person in attendance.people)
                MergeSemantics(
                  child: ListTile(
                    leading: PersonAvatar(name: person.name, userId: person.id),
                    title: Text(person.name, style: text.titleSmall),
                    subtitle: Text(
                      Mt.attendee(
                        joined: Format.dateTime(person.firstJoined),
                        left: person.isIn ? '' : Format.dateTime(person.lastLeft),
                        minutes: Mt.minutes(person.minutes),
                        joins: person.joins,
                      ),
                    ),
                  ),
                ),
            ],
          ),
        ],
      );
    }
    return SafeArea(
      child: ConstrainedBox(
        constraints: BoxConstraints(maxHeight: MediaQuery.sizeOf(context).height * MeetingLook.sheetMax),
        child: Column(
          mainAxisSize: MainAxisSize.min,
          crossAxisAlignment: CrossAxisAlignment.stretch,
          children: [
            const SheetTitle(Mt.attendance),
            Flexible(child: body),
            if (attendance != null && attendance.people.isNotEmpty)
              ActionBar(
                actions: [
                  for (final format in attendance.exportFormats)
                    BarAction(
                      Mt.download(format),
                      _downloading == null ? () => unawaited(_download(format)) : null,
                      primary: format == attendance.exportFormats.first,
                      busy: _downloading == format,
                    ),
                ],
              ),
          ],
        ),
      ),
    );
  }
}
