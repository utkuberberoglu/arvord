import { del, get, post, put } from "./http.js";
import type {
  MoveUserRequest,
  OrganizationDto,
  SaveDepartmentRequest,
  SavePositionRequest,
  SaveUserRequest,
  SetPositionDepartmentRequest,
  SetPositionManagerRequest,
} from "./types.js";

// Every change returns the fresh organization, so the screen renders server state after one request.
// Delete deactivates the row on the backend.

type Org = Promise<OrganizationDto>;
const BASE = "Organization";

export function getOrganization(): Org {
  return get<OrganizationDto>(BASE);
}

// ---- Departments

export function createDepartment(body: SaveDepartmentRequest): Org {
  return post<OrganizationDto>(`${BASE}/Departments`, body);
}

export function updateDepartment(id: string, body: SaveDepartmentRequest): Org {
  return put<OrganizationDto>(`${BASE}/Departments/${id}`, body);
}

export function deleteDepartment(id: string): Org {
  return del<OrganizationDto>(`${BASE}/Departments/${id}`);
}

export function removeDepartmentFromChart(id: string): Org {
  return put<OrganizationDto>(`${BASE}/Departments/${id}/RemoveFromChart`, {});
}

export function restoreDepartment(id: string): Org {
  return put<OrganizationDto>(`${BASE}/Departments/${id}/Restore`, {});
}

// ---- Positions

export function createPosition(body: SavePositionRequest): Org {
  return post<OrganizationDto>(`${BASE}/Positions`, body);
}

export function updatePosition(id: string, body: SavePositionRequest): Org {
  return put<OrganizationDto>(`${BASE}/Positions/${id}`, body);
}

export function deletePosition(id: string): Org {
  return del<OrganizationDto>(`${BASE}/Positions/${id}`);
}

export function removePositionFromChart(id: string): Org {
  return put<OrganizationDto>(`${BASE}/Positions/${id}/RemoveFromChart`, {});
}

export function restorePosition(id: string): Org {
  return put<OrganizationDto>(`${BASE}/Positions/${id}/Restore`, {});
}

export function setPositionManager(id: string, managerPositionId: string | null): Org {
  const body: SetPositionManagerRequest = { managerPositionId };
  return put<OrganizationDto>(`${BASE}/Positions/${id}/Manager`, body);
}

export function setPositionDepartment(id: string, departmentId: string): Org {
  const body: SetPositionDepartmentRequest = { departmentId };
  return put<OrganizationDto>(`${BASE}/Positions/${id}/Department`, body);
}

// ---- People

export function createUser(body: SaveUserRequest): Org {
  return post<OrganizationDto>(`${BASE}/Users`, body);
}

export function updateUser(id: string, body: SaveUserRequest): Org {
  return put<OrganizationDto>(`${BASE}/Users/${id}`, body);
}

export function deleteUser(id: string): Org {
  return del<OrganizationDto>(`${BASE}/Users/${id}`);
}

export function restoreUser(id: string): Org {
  return put<OrganizationDto>(`${BASE}/Users/${id}/Restore`, {});
}

export function moveUserToPosition(id: string, positionId: string | null): Org {
  const body: MoveUserRequest = { positionId };
  return put<OrganizationDto>(`${BASE}/Users/${id}/Position`, body);
}
