import { get } from "./http.js";
import type { SearchResultDto } from "./types.js";

// The search screen's one call: a request number, or words in the values of submitted steps.
// The parameters are the search form's own (q, process, from, to, page), passed through as they are.
export function search(params: URLSearchParams): Promise<SearchResultDto> {
  return get<SearchResultDto>(`Search?${params.toString()}`);
}
