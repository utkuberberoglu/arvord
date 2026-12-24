import { get, post } from "./http.js";
import type { ProcessMonitorDto } from "./types.js";

// Administration → Process monitor: the newest processes of a view (by status, or the running ones in trouble),
// at most `take` of them, of one process and/or for a person; cancelling one. The backend decides what each view
// holds, which counts are allowed and who matches a name.

export type MonitorView = "All" | "Running" | "Stuck" | "Completed" | "Cancelled";

export interface MonitorFilter {
  view: MonitorView;
  take: number;
  processId: string;
  person: string;
}

const query = (f: MonitorFilter): string =>
  new URLSearchParams({ View: f.view, Take: String(f.take || ""), ProcessId: f.processId, Person: f.person }).toString();

export function getProcessMonitor(filter: MonitorFilter): Promise<ProcessMonitorDto> {
  return get<ProcessMonitorDto>(`ProcessMonitor?${query(filter)}`);
}

export function cancelProcess(instanceId: string, filter: MonitorFilter): Promise<ProcessMonitorDto> {
  return post<ProcessMonitorDto>(`ProcessMonitor/${instanceId}/Cancel?${query(filter)}`, {});
}
