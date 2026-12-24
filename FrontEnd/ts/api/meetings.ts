// A meeting's page: what it is and who is in it, and the pass to go in - or, locked, the knock (api/Meetings). Its hosts'
// actions: lock it, answer the door, turn microphones off, lower a hand, put someone out, who came. A meeting is started
// from its conversation (chat.ts → startMeeting).
import { download, get, post, put } from "./http.js";
import type { LockMeetingRequest, MeetingAttendanceDto, MeetingDto, MeetingJoinDto } from "./types.js";

export function getMeeting(meetingId: string): Promise<MeetingDto> {
  return get<MeetingDto>(`Meetings/${meetingId}`);
}

/** The caller's pass into the meeting and the path its media connection opens at (on this server) - or waiting: they knock. */
export function joinMeeting(meetingId: string): Promise<MeetingJoinDto> {
  return post<MeetingJoinDto>(`Meetings/${meetingId}/Join`, {});
}

export function lockMeeting(meetingId: string, locked: boolean): Promise<MeetingDto> {
  const request: LockMeetingRequest = { locked };
  return put<MeetingDto>(`Meetings/${meetingId}/Lock`, request);
}

export function letIn(meetingId: string, userId: string): Promise<MeetingDto> {
  return post<MeetingDto>(`Meetings/${meetingId}/Door/${userId}/LetIn`, {});
}

export function turnAway(meetingId: string, userId: string): Promise<MeetingDto> {
  return post<MeetingDto>(`Meetings/${meetingId}/Door/${userId}/TurnAway`, {});
}

/** Everyone's microphone off but the caller's. */
export function muteEveryone(meetingId: string): Promise<MeetingDto> {
  return post<MeetingDto>(`Meetings/${meetingId}/Mute`, {});
}

export function mutePerson(meetingId: string, userId: string): Promise<MeetingDto> {
  return post<MeetingDto>(`Meetings/${meetingId}/People/${userId}/Mute`, {});
}

export function lowerHand(meetingId: string, userId: string): Promise<MeetingDto> {
  return post<MeetingDto>(`Meetings/${meetingId}/People/${userId}/LowerHand`, {});
}

export function removePerson(meetingId: string, userId: string): Promise<MeetingDto> {
  return post<MeetingDto>(`Meetings/${meetingId}/People/${userId}/Remove`, {});
}

export function getAttendance(meetingId: string): Promise<MeetingAttendanceDto> {
  return get<MeetingAttendanceDto>(`Meetings/${meetingId}/Attendance`);
}

/** Who came, as a file the browser saves. */
export function downloadAttendance(meetingId: string, format: string): Promise<void> {
  return download("GET", `Meetings/${meetingId}/Attendance/File?format=${encodeURIComponent(format)}`);
}
