using App.Application.Contracts.Persistence;
using App.Application.Texts;
using App.Domain.Entities;
using FluentValidation;
using System.Globalization;
using System.Net;

namespace App.Application.Features.Calendar
{
    /// <summary>A time zone to choose: its IANA id and how it reads ("(UTC+03:00) Europe/Istanbul").</summary>
    public record TimeZoneOptionDto
    {
        public string Id { get; set; } = string.Empty;
        public string Label { get; set; } = string.Empty;
    }

    /// <summary>A range of the working week: "Monday", "09:00", "18:00" (an end of "00:00" is midnight).</summary>
    public record WorkingRangeDto
    {
        public string Weekday { get; set; } = string.Empty;
        public string Start { get; set; } = string.Empty;
        public string End { get; set; } = string.Empty;
    }

    /// <summary>
    /// A holiday as it is kept (FirstDay, LastDay, OffFrom "13:00" or null, EveryYear) and the days it takes in the year shown
    /// (From, To: an every-year one moved to that year).
    /// </summary>
    public record CalendarHolidayDto
    {
        public Guid Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public DateOnly FirstDay { get; set; }
        public DateOnly LastDay { get; set; }
        public string? OffFrom { get; set; }
        public bool EveryYear { get; set; }
        public DateOnly From { get; set; }
        public DateOnly To { get; set; }
    }

    /// <summary>
    /// A day of the year shown that is not a plain working day. State: Holiday (off the whole day), Eve (off from OffFrom),
    /// Off (the working week has no range that day). Names: the holidays on it.
    /// </summary>
    public record CalendarDayDto
    {
        public DateOnly Day { get; set; }
        public string State { get; set; } = string.Empty;
        public string? OffFrom { get; set; }
        public string? Names { get; set; }
    }

    /// <summary>
    /// Administration → Business calendar: the company's one calendar - its time zone (and the ones to choose from), its
    /// working week and its length, and a year: its holidays and its days that are not plain working days.
    /// </summary>
    public record BusinessCalendarDto
    {
        public string TimeZone { get; set; } = string.Empty;
        public List<TimeZoneOptionDto> TimeZones { get; set; } = new();
        public List<WorkingRangeDto> Week { get; set; } = new();
        public double WeekHours { get; set; }
        public int Year { get; set; }
        public List<CalendarHolidayDto> Holidays { get; set; } = new();
        public List<CalendarDayDto> Days { get; set; } = new();
    }

    /// <summary>"Try it": a length of working time from a moment (From, UTC) ends at Ends (UTC; null: the calendar has no working time); both read on TimeZone's clock.</summary>
    public record WorkingTimeTryDto
    {
        public DateTime From { get; set; }
        public int Minutes { get; set; }
        public DateTime? Ends { get; set; }
        public string TimeZone { get; set; } = string.Empty;
    }

    /// <summary>The working week saved whole, with the time zone it is read in. A day without a range is not a working day.</summary>
    public record SaveWeekRequest(string? TimeZone, List<WorkingRangeRequest>? Ranges);

    public record WorkingRangeRequest(string? Weekday, string? Start, string? End);

    /// <summary>A holiday: its days, OffFrom ("13:00": its first day is off only from then), every year or this time only.</summary>
    public record SaveHolidayRequest(string? Name, DateOnly? FirstDay, DateOnly? LastDay, string? OffFrom, bool EveryYear);

    /// <summary>The calendar's times as they travel: "09:00" (hours and minutes); the one place that reads and writes them.</summary>
    public static class ClockTime
    {
        public static bool TryParse(string? text, out TimeOnly time) =>
            TimeOnly.TryParseExact(text?.Trim(), "HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out time);

        public static string Format(TimeOnly time) => time.ToString("HH:mm", CultureInfo.InvariantCulture);

        public static readonly IReadOnlyList<DayOfWeek> Week =
            [DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday, DayOfWeek.Thursday, DayOfWeek.Friday, DayOfWeek.Saturday, DayOfWeek.Sunday];

        public static bool TryDay(string? text, out DayOfWeek day) =>
            Enum.TryParse(text, false, out day) && Week.Contains(day) && text == day.ToString();

        // A range's minutes from midnight; an end of 00:00 is midnight.
        public static (int Start, int End) Minutes(TimeOnly start, TimeOnly end) =>
            (start.Hour * 60 + start.Minute, end == TimeOnly.MinValue ? 24 * 60 : end.Hour * 60 + end.Minute);
    }

    public sealed class SaveWeekRequestValidator : AbstractValidator<SaveWeekRequest>
    {
        public SaveWeekRequestValidator()
        {
            RuleFor(x => x.TimeZone).Must(zone => WorkingTime.FindZone(zone) is not null)
                .WithMessage(_ => Text.Of("calendar.chooseTimeZone"));
            RuleFor(x => x.Ranges).NotNull().WithMessage(_ => Text.Of("calendar.sendWeek"));
            RuleForEach(x => x.Ranges).ChildRules(range =>
            {
                range.RuleFor(r => r.Weekday).Must(day => ClockTime.TryDay(day, out _)).WithMessage(_ => Text.Of("calendar.rangeNeedsDay"));
                range.RuleFor(r => r.Start).Must(time => ClockTime.TryParse(time, out _)).WithMessage(_ => Text.Of("calendar.writeTime"));
                range.RuleFor(r => r.End).Must(time => ClockTime.TryParse(time, out _)).WithMessage(_ => Text.Of("calendar.writeTime"));
                range.RuleFor(r => r).Must(r => !ClockTime.TryParse(r.Start, out var start) || !ClockTime.TryParse(r.End, out var end)
                        || ClockTime.Minutes(start, end) is var (s, e) && s < e)
                    .WithMessage(_ => Text.Of("calendar.rangeEndsAfterStart"));
            });
            RuleFor(x => x.Ranges).Must(NoOverlap).When(x => x.Ranges is not null)
                .WithMessage(_ => Text.Of("calendar.rangesOverlap"));
        }

        private static bool NoOverlap(List<WorkingRangeRequest>? ranges)
        {
            var parsed = (ranges ?? [])
                .Where(r => ClockTime.TryDay(r.Weekday, out _) && ClockTime.TryParse(r.Start, out _) && ClockTime.TryParse(r.End, out _))
                .Select(r =>
                {
                    ClockTime.TryParse(r.Start, out var start);
                    ClockTime.TryParse(r.End, out var end);
                    return (Day: r.Weekday, Range: ClockTime.Minutes(start, end));
                });
            return parsed.GroupBy(r => r.Day).All(day =>
            {
                var sorted = day.Select(r => r.Range).OrderBy(r => r.Start).ToList();
                return sorted.Zip(sorted.Skip(1)).All(pair => pair.First.End <= pair.Second.Start);
            });
        }
    }

    public sealed class SaveHolidayRequestValidator : AbstractValidator<SaveHolidayRequest>
    {
        public SaveHolidayRequestValidator()
        {
            RuleFor(x => x.Name).NotEmpty().WithMessage(_ => Text.Of("calendar.nameHoliday"))
                .MaximumLength(100).WithMessage(_ => Text.Of("calendar.holidayNameTooLong"));
            RuleFor(x => x.FirstDay).NotNull().WithMessage(_ => Text.Of("calendar.chooseFirstDay"));
            RuleFor(x => x.LastDay).NotNull().WithMessage(_ => Text.Of("calendar.chooseLastDay"));
            RuleFor(x => x).Must(x => x.FirstDay is null || x.LastDay is null || x.FirstDay <= x.LastDay)
                .WithMessage(_ => Text.Of("calendar.lastDayBeforeFirst"));
            RuleFor(x => x.OffFrom).Must(time => ClockTime.TryParse(time, out _)).When(x => !string.IsNullOrWhiteSpace(x.OffFrom))
                .WithMessage(_ => Text.Of("calendar.writeEveTime"));
        }
    }

    /// <summary>The company's calendar as its rule (WorkingTime): every count of working time asks here.</summary>
    public interface IWorkingTimes
    {
        /// <summary>The business calendar, read once in a request (a scope) however many ask.</summary>
        Task<WorkingTime> CompanyAsync();
    }

    public sealed class WorkingTimes(
        IGenericRepository<BusinessCalendar> calendars,
        IGenericRepository<BusinessCalendarHour> hours,
        IGenericRepository<BusinessCalendarHoliday> holidays) : IWorkingTimes
    {
        private WorkingTime? company;

        public async Task<WorkingTime> CompanyAsync()
        {
            if (company is not null)
                return company;
            var calendar = await calendars.GetByIdAsync(BusinessCalendar.CompanyId)
                ?? new BusinessCalendar { Id = BusinessCalendar.CompanyId, Timezone = "UTC" };
            return company = WorkingTime.Of(calendar, await hours.GetAllAsync(), await holidays.GetAllAsync());
        }
    }

    public interface IBusinessCalendarService
    {
        Task<ServiceResult<BusinessCalendarDto>> GetAsync(int? year);
        Task<ServiceResult<BusinessCalendarDto>> SaveWeekAsync(SaveWeekRequest request, int? year);
        Task<ServiceResult<BusinessCalendarDto>> AddHolidayAsync(SaveHolidayRequest request, int? year);
        Task<ServiceResult<BusinessCalendarDto>> UpdateHolidayAsync(Guid id, SaveHolidayRequest request, int? year);
        Task<ServiceResult<BusinessCalendarDto>> DeleteHolidayAsync(Guid id, int? year);
        Task<ServiceResult<WorkingTimeTryDto>> TryAsync(string? at, int minutes);
    }

    /// <summary>
    /// Administration → Business calendar (user decisions 2026-11-15, Sally; BackEnd/CLAUDE.md "Business calendar"): the one
    /// writer of the company's calendar. Every answer is the whole page for the year shown. The week is saved whole - its
    /// rows not in the new week go, the new ones come, the same ones stay (a row never changes in place) -; a holiday is
    /// added, changed or deleted for good; the audit log keeps who did what.
    /// </summary>
    public sealed class BusinessCalendarService(
        IGenericRepository<BusinessCalendar> calendars,
        IGenericRepository<BusinessCalendarHour> hours,
        IGenericRepository<BusinessCalendarHoliday> holidays,
        IWorkingTimes workingTimes,
        IUnitOfWork unitOfWork) : IBusinessCalendarService
    {
        private static string Missing => Text.Of("calendar.notMade");
        private static string HolidayGone => Text.Of("calendar.holidayDeleted");
        private const int MinYear = 1900;
        private const int MaxYear = 2999;

        // The time zones to choose from, by IANA id ("(UTC+03:00) Europe/Istanbul"); the same on every call.
        private static readonly Lazy<List<TimeZoneOptionDto>> Zones = new(() => TimeZoneInfo.GetSystemTimeZones()
            .Select(zone => (Zone: zone, Id: zone.HasIanaId ? zone.Id : TimeZoneInfo.TryConvertWindowsIdToIanaId(zone.Id, out var iana) ? iana : null))
            .Where(z => z.Id is not null)
            .GroupBy(z => z.Id!)
            .Select(g => g.First())
            .OrderBy(z => z.Zone.BaseUtcOffset).ThenBy(z => z.Id, StringComparer.Ordinal)
            .Select(z => new TimeZoneOptionDto { Id = z.Id!, Label = $"(UTC{Offset(z.Zone.BaseUtcOffset)}) {z.Id}" })
            .ToList());

        public async Task<ServiceResult<BusinessCalendarDto>> GetAsync(int? year) => await Answer(year);

        public async Task<ServiceResult<BusinessCalendarDto>> SaveWeekAsync(SaveWeekRequest request, int? year)
        {
            var calendar = await calendars.GetByIdAsync(BusinessCalendar.CompanyId);
            if (calendar is null)
                return ServiceResult<BusinessCalendarDto>.Fail(Missing, HttpStatusCode.Conflict);
            var zone = WorkingTime.FindZone(request.TimeZone)!;
            var id = zone.HasIanaId ? zone.Id : TimeZoneInfo.TryConvertWindowsIdToIanaId(zone.Id, out var iana) ? iana : request.TimeZone!.Trim();
            if (calendar.Timezone != id)
            {
                calendar.Timezone = id;
                calendars.Update(calendar);
            }

            var wanted = (request.Ranges ?? []).Select(r =>
            {
                ClockTime.TryDay(r.Weekday, out var day);
                ClockTime.TryParse(r.Start, out var start);
                ClockTime.TryParse(r.End, out var end);
                return (Day: day, Start: start, End: end);
            }).Distinct().ToList();
            var existing = await hours.GetAllAsync();
            foreach (var row in existing.Where(h => !wanted.Contains((h.Weekday, h.Starttime, h.Endtime))))
                hours.Delete(row);
            foreach (var (day, start, end) in wanted.Where(w => !existing.Any(h => (h.Weekday, h.Starttime, h.Endtime) == w)))
                await hours.AddAsync(new BusinessCalendarHour { Id = Guid.NewGuid(), Weekday = day, Starttime = start, Endtime = end });
            await unitOfWork.SaveChangesAsync();
            return await Answer(year);
        }

        public async Task<ServiceResult<BusinessCalendarDto>> AddHolidayAsync(SaveHolidayRequest request, int? year)
        {
            var holiday = new BusinessCalendarHoliday { Id = Guid.NewGuid() };
            Fill(holiday, request);
            await holidays.AddAsync(holiday);
            await unitOfWork.SaveChangesAsync();
            return await Answer(year ?? holiday.Firstday.Year);
        }

        public async Task<ServiceResult<BusinessCalendarDto>> UpdateHolidayAsync(Guid id, SaveHolidayRequest request, int? year)
        {
            var holiday = await holidays.GetByIdAsync(id);
            if (holiday is null)
                return ServiceResult<BusinessCalendarDto>.Fail(HolidayGone, HttpStatusCode.NotFound);
            Fill(holiday, request);
            holidays.Update(holiday);
            await unitOfWork.SaveChangesAsync();
            return await Answer(year);
        }

        public async Task<ServiceResult<BusinessCalendarDto>> DeleteHolidayAsync(Guid id, int? year)
        {
            var holiday = await holidays.GetByIdAsync(id);
            if (holiday is null)
                return ServiceResult<BusinessCalendarDto>.Fail(HolidayGone, HttpStatusCode.NotFound);
            holidays.Delete(holiday);
            await unitOfWork.SaveChangesAsync();
            return await Answer(year);
        }

        // at: a moment on the calendar's own wall clock ("2026-11-20T16:00"), now when not given.
        public async Task<ServiceResult<WorkingTimeTryDto>> TryAsync(string? at, int minutes)
        {
            if (minutes <= 0)
                return ServiceResult<WorkingTimeTryDto>.Fail(Text.Of("calendar.lengthAtLeastMinute"));
            var calendar = await workingTimes.CompanyAsync();
            DateTime from;
            if (string.IsNullOrWhiteSpace(at))
                from = DateTime.UtcNow;
            else if (DateTime.TryParseExact(at.Trim(), "yyyy-MM-dd'T'HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out var wall))
                from = calendar.WallToUtc(wall);
            else
                return ServiceResult<WorkingTimeTryDto>.Fail(Text.Of("calendar.writeStart"));
            from = DateTime.SpecifyKind(from.AddTicks(-(from.Ticks % TimeSpan.TicksPerMinute)), DateTimeKind.Utc);
            return ServiceResult<WorkingTimeTryDto>.Success(new WorkingTimeTryDto
            {
                From = from,
                Minutes = minutes,
                Ends = calendar.Add(from, TimeSpan.FromMinutes(minutes)),
                TimeZone = ZoneId(calendar.TimeZone)
            });
        }

        // ---- The page -------------------------------------------------------------------------------------------------

        private async Task<ServiceResult<BusinessCalendarDto>> Answer(int? year)
        {
            var calendar = await calendars.GetByIdAsync(BusinessCalendar.CompanyId);
            if (calendar is null)
                return ServiceResult<BusinessCalendarDto>.Fail(Missing, HttpStatusCode.Conflict);
            var weekRows = await hours.GetAllAsync();
            var holidayRows = await holidays.GetAllAsync();
            var rule = WorkingTime.Of(calendar, weekRows, holidayRows);
            var shown = year ?? DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, rule.TimeZone)).Year;
            if (shown < MinYear || shown > MaxYear)
                return ServiceResult<BusinessCalendarDto>.Fail(Text.Of("calendar.chooseYear", new { first = MinYear, last = MaxYear }));

            var zones = Zones.Value;
            if (!zones.Any(z => z.Id == calendar.Timezone))
                zones = [new TimeZoneOptionDto { Id = calendar.Timezone, Label = calendar.Timezone }, .. zones];

            return ServiceResult<BusinessCalendarDto>.Success(new BusinessCalendarDto
            {
                TimeZone = calendar.Timezone,
                TimeZones = zones,
                Week = weekRows.OrderBy(h => DayIndex(h.Weekday)).ThenBy(h => h.Starttime)
                    .Select(h => new WorkingRangeDto { Weekday = h.Weekday.ToString(), Start = ClockTime.Format(h.Starttime), End = ClockTime.Format(h.Endtime) })
                    .ToList(),
                WeekHours = Math.Round(rule.WeekLength.TotalHours, 2),
                Year = shown,
                Holidays = holidayRows
                    .SelectMany(h => WorkingTime.Occurrences(Days(h), shown).Select(o => new CalendarHolidayDto
                    {
                        Id = h.Id,
                        Name = h.Name,
                        FirstDay = h.Firstday,
                        LastDay = h.Lastday,
                        OffFrom = h.Offfrom is TimeOnly off ? ClockTime.Format(off) : null,
                        EveryYear = h.Everyyear,
                        From = o.First,
                        To = o.Last
                    }))
                    .OrderBy(h => h.From).ThenBy(h => h.Name)
                    .ToList(),
                Days = DaysOf(rule, shown)
            });
        }

        // The year's days that are not plain working days: a holiday (the whole day), an eve, a day the week has no range for.
        private static List<CalendarDayDto> DaysOf(WorkingTime rule, int year)
        {
            var days = new List<CalendarDayDto>();
            for (var day = new DateOnly(year, 1, 1); day.Year == year; day = day.AddDays(1))
            {
                var on = rule.HolidaysOn(day).ToList();
                if (on.Count > 0)
                {
                    var whole = on.Any(h => !h.FirstDay || h.Holiday.OffFrom is null);
                    days.Add(new CalendarDayDto
                    {
                        Day = day,
                        State = whole ? "Holiday" : "Eve",
                        OffFrom = whole ? null : ClockTime.Format(on.Min(h => h.Holiday.OffFrom!.Value)),
                        Names = string.Join(", ", on.Select(h => h.Holiday.Name).Distinct())
                    });
                }
                else if (!rule.IsWorkingDay(day))
                    days.Add(new CalendarDayDto { Day = day, State = "Off" });
            }
            return days;
        }

        private static void Fill(BusinessCalendarHoliday holiday, SaveHolidayRequest request)
        {
            holiday.Name = request.Name!.Trim();
            holiday.Firstday = request.FirstDay!.Value;
            holiday.Lastday = request.LastDay!.Value;
            holiday.Offfrom = ClockTime.TryParse(request.OffFrom, out var off) ? off : null;
            holiday.Everyyear = request.EveryYear;
        }

        private static HolidayDays Days(BusinessCalendarHoliday h) => new(h.Firstday, h.Lastday, h.Offfrom, h.Everyyear, h.Name);

        private static int DayIndex(DayOfWeek day) => ((int)day + 6) % 7;   // Monday first

        private static string ZoneId(TimeZoneInfo zone) =>
            zone.HasIanaId ? zone.Id : TimeZoneInfo.TryConvertWindowsIdToIanaId(zone.Id, out var iana) ? iana : zone.Id;

        private static string Offset(TimeSpan offset) =>
            (offset < TimeSpan.Zero ? "-" : "+") + offset.Duration().ToString(@"hh\:mm", CultureInfo.InvariantCulture);
    }
}
