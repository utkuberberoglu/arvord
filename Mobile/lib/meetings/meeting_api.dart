import '../api/api_client.dart';
import '../api/models.g.dart';

/// One meeting's calls to the server (like the web's api/meetings.ts): what it is and who is in it, the pass in - or,
/// locked, the knock -, its hosts' actions (the lock, the door, microphones, hands, putting someone out) and who came.
/// Every host action answers with the meeting as it is now.
class MeetingApi {
  MeetingApi(this.api, this.meetingId);

  final ApiClient api;
  final String meetingId;

  String get _base => 'Meetings/$meetingId';

  Future<MeetingDto> get() async => MeetingDto.fromJson(await api.getObject(_base));

  /// The pass and the path its media connection opens at (on this server) - or Waiting: the caller knocked.
  Future<MeetingJoinDto> join() async => MeetingJoinDto.fromJson((await api.post('$_base/Join', const {})) as Map<String, dynamic>);

  /// Where the media connection opens: the server's own address (the API relays it to the media server).
  Uri mediaUrl(MeetingJoinDto pass) {
    final server = api.company.serverUrl;
    return server.replace(scheme: server.scheme == 'https' ? 'wss' : 'ws', path: pass.path);
  }

  Future<MeetingDto> lock(bool locked) => _meeting(api.put('$_base/Lock', LockMeetingRequest(locked: locked).toJson()));

  /// The caller stops asking to come in: the hosts no longer see the knock.
  Future<MeetingDto> leaveDoor() => _meeting(api.delete('$_base/Door'));
  Future<MeetingDto> letIn(String userId) => _meeting(api.post('$_base/Door/$userId/LetIn', const {}));
  Future<MeetingDto> turnAway(String userId) => _meeting(api.post('$_base/Door/$userId/TurnAway', const {}));

  /// Everyone's microphone off but the caller's.
  Future<MeetingDto> muteEveryone() => _meeting(api.post('$_base/Mute', const {}));
  Future<MeetingDto> mute(String userId) => _meeting(api.post('$_base/People/$userId/Mute', const {}));
  Future<MeetingDto> lowerHand(String userId) => _meeting(api.post('$_base/People/$userId/LowerHand', const {}));
  Future<MeetingDto> remove(String userId) => _meeting(api.post('$_base/People/$userId/Remove', const {}));

  Future<MeetingAttendanceDto> attendance() async => MeetingAttendanceDto.fromJson(await api.getObject('$_base/Attendance'));

  /// Who came, as a file in one of the attendance's export formats.
  Future<({List<int> bytes, String fileName, String contentType})> attendanceFile(String format) =>
      api.download('GET', api.url('$_base/Attendance/File', {'format': format}));

  static Future<MeetingDto> _meeting(Future<Object?> call) async => MeetingDto.fromJson((await call) as Map<String, dynamic>);
}
