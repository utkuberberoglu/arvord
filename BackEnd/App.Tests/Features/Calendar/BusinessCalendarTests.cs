using App.Application.Features.Calendar;
using App.Testing;
using System.Globalization;
using System.Net;

namespace App.Tests.Features.Calendar
{
    /// <summary>
    /// Administration → Business calendar (BackEnd/CLAUDE.md "Business calendar"): administrators only; the company's one
    /// calendar is made at start in a time zone the server knows; every answer is the whole page for a year; the week is saved
    /// whole with its time zone and its length counted (a lunch break between two ranges, an end of 00:00 is midnight) -
    /// an unknown time zone, a range that does not end after it starts and two ranges of a day that overlap are refused; a
    /// holiday needs a name and its last day not before its first; one every year comes back in the next years; an eve is
    /// off from its time on its first day; a holiday is changed and deleted for good; "Try it" counts working time on the
    /// calendar's own clock. The calendar is the company's one: each test sets the week it counts on, and its holidays are
    /// on days no other test uses.
    /// </summary>
    public sealed class BusinessCalendarTests
    {
        private const string Istanbul = "Europe/Istanbul";

        private static readonly string[] Weekdays = ["Monday", "Tuesday", "Wednesday", "Thursday", "Friday"];

        private static SaveWeekRequest Week(string zone, params string[] ranges) =>
            new(zone, Weekdays.SelectMany(day => ranges.Select(r => new WorkingRangeRequest(day, r[..5], r[6..]))).ToList());

        private static SaveHolidayRequest Holiday(string name, string first, string last, string? offFrom = null, bool everyYear = false) =>
            new(name, DateOnly.Parse(first, CultureInfo.InvariantCulture), DateOnly.Parse(last, CultureInfo.InvariantCulture), offFrom, everyYear);

        [Theory, ClassData(typeof(Engines))]
        public async Task Only_an_administrator_opens_the_business_calendar(string engine)
        {
            var host = await Hosts.For(engine);
            var person = await host.NewPersonAsync(null);
            (await person.Api.Get<BusinessCalendarDto>("api/BusinessCalendar")).Refused(HttpStatusCode.Forbidden);
            (await person.Api.Put<BusinessCalendarDto>("api/BusinessCalendar/Week", Week(Istanbul, "09:00-18:00"))).Refused(HttpStatusCode.Forbidden);
            (await person.Api.Get<WorkingTimeTryDto>("api/BusinessCalendar/Try?minutes=60")).Refused(HttpStatusCode.Forbidden);
        }

        [Theory, ClassData(typeof(Engines))]
        public async Task The_company_calendar_is_made_at_start_in_a_time_zone_the_server_knows(string engine)
        {
            var host = await Hosts.For(engine);
            var admin = await host.Admin();
            var page = (await admin.Api.Get<BusinessCalendarDto>("api/BusinessCalendar?year=2026")).Ok();
            Assert.Equal(2026, page.Year);
            Assert.NotNull(WorkingTime.FindZone(page.TimeZone));
            Assert.Contains(page.TimeZones, z => z.Id == page.TimeZone);
            Assert.Contains(page.TimeZones, z => z.Id == Istanbul && z.Label == "(UTC+03:00) Europe/Istanbul");
        }

        [Theory, ClassData(typeof(Engines))]
        public async Task The_week_is_saved_whole_with_its_time_zone_and_its_length_counted(string engine)
        {
            var host = await Hosts.For(engine);
            var admin = await host.Admin();
            var page = (await admin.Api.Put<BusinessCalendarDto>("api/BusinessCalendar/Week?year=2026", Week(Istanbul, "09:00-12:00", "13:00-18:00"))).Ok();
            Assert.Equal(Istanbul, page.TimeZone);
            Assert.Equal(10, page.Week.Count);
            Assert.Equal(new WorkingRangeDto { Weekday = "Monday", Start = "09:00", End = "12:00" }, page.Week[0]);
            Assert.Equal(40, page.WeekHours);
            // Saturday 21 November 2026 has no range: not a working day.
            Assert.Contains(page.Days, d => d.Day == new DateOnly(2026, 11, 21) && d.State == "Off");
            Assert.DoesNotContain(page.Days, d => d.Day == new DateOnly(2026, 11, 20));

            // Saved again whole: what is not in it goes.
            page = (await admin.Api.Put<BusinessCalendarDto>("api/BusinessCalendar/Week", Week(Istanbul, "09:00-18:00"))).Ok();
            Assert.Equal(5, page.Week.Count);
            Assert.Equal(45, page.WeekHours);
        }

        [Theory, ClassData(typeof(Engines))]
        public async Task A_range_ending_at_00_00_runs_to_midnight(string engine)
        {
            var host = await Hosts.For(engine);
            var admin = await host.Admin();
            var page = (await admin.Api.Put<BusinessCalendarDto>("api/BusinessCalendar/Week", Week(Istanbul, "18:00-00:00"))).Ok();
            Assert.Equal(30, page.WeekHours);
            (await admin.Api.Put<BusinessCalendarDto>("api/BusinessCalendar/Week", Week(Istanbul, "09:00-18:00"))).Ok();
        }

        [Theory, ClassData(typeof(Engines))]
        public async Task A_week_that_cannot_be_counted_is_refused(string engine)
        {
            var host = await Hosts.For(engine);
            var admin = await host.Admin();
            Assert.NotEmpty((await admin.Api.Put<BusinessCalendarDto>("api/BusinessCalendar/Week", Week("Nowhere/Never", "09:00-18:00"))).Refused(HttpStatusCode.BadRequest));
            Assert.NotEmpty((await admin.Api.Put<BusinessCalendarDto>("api/BusinessCalendar/Week", Week(Istanbul, "18:00-09:00"))).Refused(HttpStatusCode.BadRequest));
            Assert.NotEmpty((await admin.Api.Put<BusinessCalendarDto>("api/BusinessCalendar/Week", Week(Istanbul, "09:00-13:00", "12:00-18:00"))).Refused(HttpStatusCode.BadRequest));
            Assert.NotEmpty((await admin.Api.Put<BusinessCalendarDto>("api/BusinessCalendar/Week", Week(Istanbul, "9-18:00"))).Refused(HttpStatusCode.BadRequest));
        }

        [Theory, ClassData(typeof(Engines))]
        public async Task A_holiday_needs_a_name_and_its_last_day_not_before_its_first(string engine)
        {
            var host = await Hosts.For(engine);
            var admin = await host.Admin();
            Assert.NotEmpty((await admin.Api.Post<BusinessCalendarDto>("api/BusinessCalendar/Holidays", Holiday("", "2026-05-01", "2026-05-01"))).Refused(HttpStatusCode.BadRequest));
            Assert.NotEmpty((await admin.Api.Post<BusinessCalendarDto>("api/BusinessCalendar/Holidays", Holiday("Backwards", "2026-05-02", "2026-05-01"))).Refused(HttpStatusCode.BadRequest));
        }

        [Theory, ClassData(typeof(Engines))]
        public async Task A_holiday_every_year_comes_back_in_the_next_years(string engine)
        {
            var host = await Hosts.For(engine);
            var admin = await host.Admin();
            var name = "Republic Day " + ApiHost.Unique();
            var page = (await admin.Api.Post<BusinessCalendarDto>("api/BusinessCalendar/Holidays", Holiday(name, "2026-10-29", "2026-10-29", everyYear: true))).Ok();
            Assert.Equal(2026, page.Year);
            Assert.Contains(page.Holidays, h => h.Name == name && h.From == new DateOnly(2026, 10, 29));

            var next = (await admin.Api.Get<BusinessCalendarDto>("api/BusinessCalendar?year=2027")).Ok();
            Assert.Contains(next.Holidays, h => h.Name == name && h.From == new DateOnly(2027, 10, 29) && h.FirstDay == new DateOnly(2026, 10, 29));
            Assert.Contains(next.Days, d => d.Day == new DateOnly(2027, 10, 29) && d.State == "Holiday" && d.Names!.Contains(name));

            var before = (await admin.Api.Get<BusinessCalendarDto>("api/BusinessCalendar?year=2025")).Ok();
            Assert.DoesNotContain(before.Holidays, h => h.Name == name);
        }

        [Theory, ClassData(typeof(Engines))]
        public async Task An_eve_is_off_from_its_time_and_a_holiday_is_changed_and_deleted_for_good(string engine)
        {
            var host = await Hosts.For(engine);
            var admin = await host.Admin();
            var name = "Feast " + ApiHost.Unique();
            var page = (await admin.Api.Post<BusinessCalendarDto>("api/BusinessCalendar/Holidays", Holiday(name, "2026-03-19", "2026-03-22", "13:00"))).Ok();
            var holiday = Assert.Single(page.Holidays, h => h.Name == name);
            Assert.Equal("13:00", holiday.OffFrom);
            Assert.Contains(page.Days, d => d.Day == new DateOnly(2026, 3, 19) && d.State == "Eve" && d.OffFrom == "13:00");
            Assert.Contains(page.Days, d => d.Day == new DateOnly(2026, 3, 20) && d.State == "Holiday");

            var renamed = name + " (changed)";
            page = (await admin.Api.Put<BusinessCalendarDto>($"api/BusinessCalendar/Holidays/{holiday.Id}?year=2026", Holiday(renamed, "2026-03-19", "2026-03-20"))).Ok();
            Assert.Contains(page.Holidays, h => h.Id == holiday.Id && h.Name == renamed && h.OffFrom is null);
            Assert.Contains(page.Days, d => d.Day == new DateOnly(2026, 3, 19) && d.State == "Holiday");

            page = (await admin.Api.Delete<BusinessCalendarDto>($"api/BusinessCalendar/Holidays/{holiday.Id}?year=2026")).Ok();
            Assert.DoesNotContain(page.Holidays, h => h.Id == holiday.Id);
            (await admin.Api.Delete<BusinessCalendarDto>($"api/BusinessCalendar/Holidays/{holiday.Id}")).Refused(HttpStatusCode.NotFound);
        }

        [Theory, ClassData(typeof(Engines))]
        public async Task Try_counts_working_time_on_the_calendars_own_clock(string engine)
        {
            var host = await Hosts.For(engine);
            var admin = await host.Admin();
            (await admin.Api.Put<BusinessCalendarDto>("api/BusinessCalendar/Week", Week(Istanbul, "09:00-18:00"))).Ok();
            // Friday 20 November 2026, 16:00 in Istanbul: Friday 2 h, Monday 9 h, Tuesday 5 h → Tuesday 14:00 (11:00 UTC).
            var answer = (await admin.Api.Get<WorkingTimeTryDto>("api/BusinessCalendar/Try?minutes=960&at=2026-11-20T16:00")).Ok();
            Assert.Equal(Istanbul, answer.TimeZone);
            Assert.Equal(new DateTime(2026, 11, 20, 13, 0, 0, DateTimeKind.Utc), answer.From);
            Assert.Equal(new DateTime(2026, 11, 24, 11, 0, 0, DateTimeKind.Utc), answer.Ends);
            (await admin.Api.Get<WorkingTimeTryDto>("api/BusinessCalendar/Try?minutes=0")).Refused(HttpStatusCode.BadRequest);
        }
    }
}
