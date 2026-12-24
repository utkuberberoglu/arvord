import { get } from "./http.js";
import type { DashboardDto } from "./types.js";

// One request per screen: the backend computes counts, timers and assignee resolution.
export function getDashboard(userId: string): Promise<DashboardDto> {
  return get<DashboardDto>(`Dashboard/${userId}`);
}
