import { get } from "./http.js";
import type { InstanceFlowDto } from "./types.js";

// Read-only flow view of one instance: nodes with runtime state, edges with traversal flags.
export function getInstanceFlow(instanceId: string): Promise<InstanceFlowDto> {
  return get<InstanceFlowDto>(`WorkflowInstances/${instanceId}/Flow`);
}

// The same view found by the request number people type.
export function getRequestFlow(requestNumber: string): Promise<InstanceFlowDto> {
  return get<InstanceFlowDto>(`Requests/${encodeURIComponent(requestNumber)}`);
}
