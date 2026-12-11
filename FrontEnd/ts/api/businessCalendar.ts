import { del, get, post, put } from "./http.js";
import type { BusinessCalendarDto, SaveHolidayRequest, SaveWeekRequest, WorkingTimeTryDto } from "./types.js";

// Administration → Business calendar: the company's one calendar, a year at a time (each write answers the whole page for
// that year; no year: this year).

const ofYear = (year?: number): string => (year ? `?year=${year}` : "");

export const getBusinessCalendar = (year?: number): Promise<BusinessCalendarDto> =>
  get<BusinessCalendarDto>(`BusinessCalendar${ofYear(year)}`);

export const saveWeek = (request: SaveWeekRequest, year?: number): Promise<BusinessCalendarDto> =>
  put<BusinessCalendarDto>(`BusinessCalendar/Week${ofYear(year)}`, request);

export const addHoliday = (request: SaveHolidayRequest, year?: number): Promise<BusinessCalendarDto> =>
  post<BusinessCalendarDto>(`BusinessCalendar/Holidays${ofYear(year)}`, request);

export const updateHoliday = (id: string, request: SaveHolidayRequest, year?: number): Promise<BusinessCalendarDto> =>
  put<BusinessCalendarDto>(`BusinessCalendar/Holidays/${id}${ofYear(year)}`, request);

export const deleteHoliday = (id: string, year?: number): Promise<BusinessCalendarDto> =>
  del<BusinessCalendarDto>(`BusinessCalendar/Holidays/${id}${ofYear(year)}`);

/** When a length of working time ends: from `at` on the calendar's own clock ("2026-11-20T16:00"), or from now. */
export const tryWorkingTime = (minutes: number, at: string | null): Promise<WorkingTimeTryDto> =>
  get<WorkingTimeTryDto>(`BusinessCalendar/Try?minutes=${minutes}${at ? `&at=${encodeURIComponent(at)}` : ""}`);
