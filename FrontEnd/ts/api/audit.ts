import { get } from "./http.js";
import type { AuditDto } from "./types.js";

// Administration → Audit log: the latest saves of the administration (read only).

export interface AuditFilter {
  take?: number;
  area?: string | null;
  person?: string | null;
}

export function getAudit(filter: AuditFilter): Promise<AuditDto> {
  const query = new URLSearchParams();
  if (filter.take) query.set("take", String(filter.take));
  if (filter.area) query.set("area", filter.area);
  if (filter.person) query.set("person", filter.person);
  return get<AuditDto>(`Audit?${query}`);
}
