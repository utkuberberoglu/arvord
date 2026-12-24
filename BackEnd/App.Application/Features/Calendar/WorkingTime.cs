using App.Domain.Entities;

namespace App.Application.Features.Calendar
{
    /// <summary>A range of the working week, on the calendar's wall clock: End 00:00 is midnight (the end of the day).</summary>
    public sealed record WorkingRange(DayOfWeek Day, TimeOnly Start, TimeOnly End);

    /// <summary>A holiday's days: OffFrom - its first day is off only from then (an eve); EveryYear - the same dates every year from its own year on.</summary>
    public sealed record HolidayDays(DateOnly FirstDay, DateOnly LastDay, TimeOnly? OffFrom = null, bool EveryYear = false, string Name = "");

    /// <summary>
    /// The company's working time (user decisions 2026-11-15; BackEnd/CLAUDE.md "Business calendar"): the one place every
    /// count of working time comes from. Built from the calendar's time zone, its working week and its holidays; everything
    /// is counted on that wall clock, and each range is turned into UTC on its own, so a change of the clocks is counted in
    /// real time. Moments in and out are UTC.
    /// </summary>
    public sealed class WorkingTime
    {
        private const int MinutesInDay = 24 * 60;
        // How far ahead working time is looked for: a calendar without any in three years has none (Add gives null).
        private const int SearchDays = 3 * 366;

        private readonly TimeZoneInfo zone;
        private readonly Dictionary<DayOfWeek, List<(int Start, int End)>> week;
        private readonly List<HolidayDays> holidays;

        public WorkingTime(TimeZoneInfo zone, IEnumerable<WorkingRange> week, IEnumerable<HolidayDays> holidays)
        {
            this.zone = zone;
            this.week = week.GroupBy(r => r.Day).ToDictionary(g => g.Key, g => Merge(g.Select(r => (Minutes(r.Start), r.End == TimeOnly.MinValue ? MinutesInDay : Minutes(r.End)))));
            this.holidays = holidays.ToList();
        }

        /// <summary>The company's calendar as its three tables hold it.</summary>
        public static WorkingTime Of(BusinessCalendar calendar, IEnumerable<BusinessCalendarHour> hours, IEnumerable<BusinessCalendarHoliday> holidays) =>
            new(ZoneOf(calendar.Timezone),
                hours.Select(h => new WorkingRange(h.Weekday, h.Starttime, h.Endtime)),
                holidays.Select(h => new HolidayDays(h.Firstday, h.Lastday, h.Offfrom, h.Everyyear, h.Name)));

        /// <summary>A time zone by its IANA id ("Europe/Istanbul"); null when this computer does not know it.</summary>
        public static TimeZoneInfo? FindZone(string? id) =>
            !string.IsNullOrWhiteSpace(id) && TimeZoneInfo.TryFindSystemTimeZoneById(id, out var zone) ? zone : null;

        /// <summary>The calendar's time zone; one this computer does not know is read as UTC, never as the server's.</summary>
        public static TimeZoneInfo ZoneOf(string? id) => FindZone(id) ?? TimeZoneInfo.Utc;

        public TimeZoneInfo TimeZone => zone;

        /// <summary>The working week's length: its ranges, every day, overlapping ones counted once.</summary>
        public TimeSpan WeekLength => TimeSpan.FromMinutes(week.Values.Sum(ranges => ranges.Sum(r => r.End - r.Start)));

        /// <summary>The holidays that take a day, and whether it is their first day (an eve is off only from its time).</summary>
        public IEnumerable<(HolidayDays Holiday, bool FirstDay)> HolidaysOn(DateOnly day)
        {
            foreach (var holiday in holidays)
                if (Covers(holiday, day, out var firstDay))
                    yield return (holiday, firstDay);
        }

        /// <summary>
        /// The days a holiday takes that touch a year: its own dates; every year, the dates moved to that year and the year
        /// before (one over New Year), from its own year on - a date the year lacks (29 February) is not that year.
        /// </summary>
        public static IEnumerable<(DateOnly First, DateOnly Last)> Occurrences(HolidayDays holiday, int year)
        {
            if (!holiday.EveryYear)
            {
                if (holiday.FirstDay.Year <= year && year <= holiday.LastDay.Year)
                    yield return (holiday.FirstDay, holiday.LastDay);
                yield break;
            }
            foreach (var shift in new[] { year - 1 - holiday.FirstDay.Year, year - holiday.FirstDay.Year })
            {
                if (shift < 0 || !TryMove(holiday.FirstDay, shift, out var first) || !TryMove(holiday.LastDay, shift, out var last))
                    continue;
                if (first.Year <= year && year <= last.Year)
                    yield return (first, last);
            }
        }

        /// <summary>A day's working ranges on the wall clock: the week's ranges of its weekday, less what a holiday takes.</summary>
        public IReadOnlyList<(TimeOnly Start, TimeOnly End)> RangesOn(DateOnly day) =>
            MinutesOn(day).Select(r => (FromMinutes(r.Start), FromMinutes(r.End))).ToList();

        public bool IsWorkingDay(DateOnly day) => MinutesOn(day).Count > 0;

        /// <summary>Whether a moment falls in working time.</summary>
        public bool IsWorking(DateTime atUtc)
        {
            var at = Utc(atUtc);
            var day = DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(at, zone));
            return MinutesOn(day).Any(r => ToUtc(day, r.Start) <= at && at < ToUtc(day, r.End));
        }

        /// <summary>The first working moment at or after a moment (the moment itself when it is working time); null when there is none.</summary>
        public DateTime? NextStart(DateTime fromUtc)
        {
            var from = Utc(fromUtc);
            var day = DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(from, zone)).AddDays(-1);
            for (var i = 0; i <= SearchDays; i++, day = day.AddDays(1))
            {
                foreach (var (start, end) in MinutesOn(day))
                {
                    var endUtc = ToUtc(day, end);
                    if (endUtc <= from)
                        continue;
                    var startUtc = ToUtc(day, start);
                    return startUtc > from ? startUtc : from;
                }
            }
            return null;
        }

        /// <summary>
        /// The moment a length of working time has passed after a moment: the time outside working hours and on holidays does
        /// not count; a start outside working time waits for the next working moment. Null when the calendar has no working
        /// time to count it in.
        /// </summary>
        public DateTime? Add(DateTime fromUtc, TimeSpan length)
        {
            var from = Utc(fromUtc);
            if (length <= TimeSpan.Zero)
                return from;
            var remaining = length;
            // The day before too: a range of the previous local day can still be running at the moment.
            var day = DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(from, zone)).AddDays(-1);
            for (var i = 0; i <= SearchDays; i++, day = day.AddDays(1))
            {
                foreach (var (start, end) in MinutesOn(day))
                {
                    var endUtc = ToUtc(day, end);
                    if (endUtc <= from)
                        continue;
                    var startUtc = ToUtc(day, start);
                    if (startUtc < from)
                        startUtc = from;
                    var available = endUtc - startUtc;
                    if (available >= remaining)
                        return startUtc + remaining;
                    remaining -= available;
                }
            }
            return null;
        }

        /// <summary>The working time between two moments (none when the second is not after the first).</summary>
        public TimeSpan Between(DateTime fromUtc, DateTime toUtc)
        {
            var from = Utc(fromUtc);
            var to = Utc(toUtc);
            if (to <= from)
                return TimeSpan.Zero;
            var total = TimeSpan.Zero;
            var day = DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(from, zone)).AddDays(-1);
            var last = DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(to, zone));
            for (; day <= last; day = day.AddDays(1))
            {
                foreach (var (start, end) in MinutesOn(day))
                {
                    var startUtc = ToUtc(day, start);
                    var endUtc = ToUtc(day, end);
                    var overlapStart = startUtc > from ? startUtc : from;
                    var overlapEnd = endUtc < to ? endUtc : to;
                    if (overlapEnd > overlapStart)
                        total += overlapEnd - overlapStart;
                }
            }
            return total;
        }

        // ---- A day --------------------------------------------------------------------------------------------------

        // The day's working ranges in minutes from its midnight: the weekday's, cut by the holidays on it - a whole day off
        // wins over an eve; of several eves the earliest.
        private List<(int Start, int End)> MinutesOn(DateOnly day)
        {
            if (!week.TryGetValue(day.DayOfWeek, out var ranges))
                return [];
            int? offFrom = null;
            foreach (var (holiday, firstDay) in HolidaysOn(day))
            {
                if (!firstDay || holiday.OffFrom is not TimeOnly from)
                    return [];
                var minutes = Minutes(from);
                offFrom = offFrom is int earlier ? Math.Min(earlier, minutes) : minutes;
            }
            if (offFrom is not int cut)
                return ranges;
            return ranges.Where(r => r.Start < cut).Select(r => (r.Start, Math.Min(r.End, cut))).ToList();
        }

        // Whether a holiday takes the day, and whether it is its first day.
        private static bool Covers(HolidayDays holiday, DateOnly day, out bool firstDay)
        {
            foreach (var (first, last) in Occurrences(holiday, day.Year))
            {
                if (first <= day && day <= last)
                {
                    firstDay = day == first;
                    return true;
                }
            }
            firstDay = false;
            return false;
        }

        private static bool TryMove(DateOnly date, int years, out DateOnly moved)
        {
            var year = date.Year + years;
            moved = default;
            if (date.Month == 2 && date.Day == 29 && !DateTime.IsLeapYear(year))
                return false;
            moved = new DateOnly(year, date.Month, date.Day);
            return true;
        }

        // The week's ranges of a weekday in order, overlapping and touching ones joined.
        private static List<(int Start, int End)> Merge(IEnumerable<(int Start, int End)> ranges)
        {
            var merged = new List<(int Start, int End)>();
            foreach (var range in ranges.Where(r => r.End > r.Start).OrderBy(r => r.Start))
            {
                if (merged.Count > 0 && range.Start <= merged[^1].End)
                    merged[^1] = (merged[^1].Start, Math.Max(merged[^1].End, range.End));
                else
                    merged.Add(range);
            }
            return merged;
        }

        // ---- The wall clock and UTC -----------------------------------------------------------------------------------

        // A minute of a day on the wall clock as a UTC moment. A time the clocks skip (spring forward) is read as the first
        // one after the gap; a time they pass twice (fall back) as standard time, the second of the two (.NET's reading).
        private DateTime ToUtc(DateOnly day, int minutes) => WallToUtc(day.ToDateTime(TimeOnly.MinValue).AddMinutes(minutes));

        /// <summary>A moment on the calendar's wall clock as UTC (a time the clocks skip: the first one after the gap).</summary>
        public DateTime WallToUtc(DateTime wallClock)
        {
            var local = DateTime.SpecifyKind(wallClock, DateTimeKind.Unspecified);
            while (zone.IsInvalidTime(local))
                local = local.AddMinutes(1);
            return TimeZoneInfo.ConvertTimeToUtc(local, zone);
        }

        private static DateTime Utc(DateTime value) => DateTime.SpecifyKind(value, DateTimeKind.Utc);

        private static int Minutes(TimeOnly time) => time.Hour * 60 + time.Minute;

        private static TimeOnly FromMinutes(int minutes) => minutes >= MinutesInDay ? TimeOnly.MinValue : new TimeOnly(minutes / 60, minutes % 60);
    }
}
