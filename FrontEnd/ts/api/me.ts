import { get, put } from "./http.js";
import type { MeDto } from "./types.js";

// Who is calling and which permission codes they hold; the backend resolves them.
export function getMe(): Promise<MeDto> {
  return get<MeDto>("Me");
}

/** Available, Busy or Away; the answer is the caller's MeDto again. */
export function setAvailability(availability: string): Promise<MeDto> {
  return put<MeDto>("Me/Availability", { availability });
}
