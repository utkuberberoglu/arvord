import { get, put } from "./http.js";
import type { ProcessVersionsDto } from "./types.js";

// A process's state and saved versions (v1, v2…): whether it takes new requests and which version they start
// on. Changing them is an administrator's; the backend decides who may (ProcessVersionsDto.canManage).

export function getVersions(templateId: string): Promise<ProcessVersionsDto> {
  return get<ProcessVersionsDto>(`Versions/Process/${templateId}`);
}

// "Active": new requests start on versionId (null: the version already chosen). "Passive": stopped, the
// chosen version stays.
export function setProcessState(templateId: string, status: "Active" | "Passive", versionId: string | null): Promise<ProcessVersionsDto> {
  return put<ProcessVersionsDto>(`Versions/Process/${templateId}/State`, { status, versionId });
}
