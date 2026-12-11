import { download, get } from "./http.js";
import type { DataListDto } from "./types.js";

// The processes' list pages (Inventory → Stock, …): the rows at the top, or under one row (a tree).

export interface DataListQuery {
  filter?: string | null;
  q?: string | null;
  parent?: string | null;
}

/** The list (its top rows, as filtered) downloaded in a file format. */
export function exportDataList(id: string, format: string, query: DataListQuery = {}): Promise<void> {
  const params = new URLSearchParams({ format });
  if (query.filter) params.set("filter", query.filter);
  if (query.q) params.set("q", query.q);
  return download("GET", `DataLists/${encodeURIComponent(id)}/Export?${params}`);
}

export function getDataList(id: string, query: DataListQuery = {}): Promise<DataListDto> {
  const params = new URLSearchParams();
  if (query.filter) params.set("filter", query.filter);
  if (query.q) params.set("q", query.q);
  if (query.parent) params.set("parent", query.parent);
  const search = params.toString();
  return get<DataListDto>(`DataLists/${encodeURIComponent(id)}${search ? `?${search}` : ""}`);
}
