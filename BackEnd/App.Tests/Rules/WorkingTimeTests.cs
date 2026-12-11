using App.Application.Features.Calendar;
using App.Domain.Entities;
using System.Globalization;

namespace App.Tests.Rules
{
    /// <summary>
    /// The business calendar (BackEnd/CLAUDE.md "Business calendar"): working time is the week's ranges on the calendar's own
    /// wall clock - a day can have several, a day without one is not a working day, an end of 00:00 is midnight -, less the
    /// holidays: a holiday takes its days, an eve is off from its time on its first day, one every year comes back on the same
    /// dates from its own year on (over New Year too; 29 February only in a leap year), a whole day off wins over an eve. Add
    /// counts a length of working time from a moment (a start outside working time waits), Between the working time between
    /// two, NextStart the next working moment; a calendar without working time counts none. Its time zone is its own, never
    /// the server's; a change of the clocks is counted in real time. 16 November 2026 is a Monday.
    /// </summary>
    public sealed class WorkingTimeTests
    {
        private static readonly TimeZoneInfo Istanbul = TimeZoneInfo.FindSystemTimeZoneById("Europe/Istanbul");
        private static readonly TimeZoneInfo Berlin = TimeZoneInfo.FindSystemTimeZoneById("Europe/Berlin");
        private static readonly TimeZoneInfo Tokyo = TimeZoneInfo.FindSystemTimeZoneById("Asia/Tokyo");

        private static readonly DayOfWeek[] Weekdays = [DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday, DayOfWeek.Thursday, DayOfWeek.Friday];

        // Monday to Friday, the given ranges each day ("09:00-18:00").
        private static WorkingTime Week(TimeZoneInfo zone, IEnumerable<HolidayDays>? holidays, params string[] ranges) =>
            new(zone, Weekdays.SelectMany(day => ranges.Select(r => Range(day, r))), holidays ?? []);

        private static WorkingTime Office(params HolidayDays[] holidays) => Week(Istanbul, holidays, "09:00-18:00");

        private static WorkingRange Range(DayOfWeek day, string range)
        {
            var parts = range.Split('-');
            return new WorkingRange(day, TimeOnly.Parse(parts[0], CultureInfo.InvariantCulture), TimeOnly.Parse(parts[1], CultureInfo.InvariantCulture));
        }

        // A moment on a zone's wall clock, as UTC.
        private static DateTime At(TimeZoneInfo zone, int year, int month, int day, int hour, int minute = 0) =>
            TimeZoneInfo.ConvertTimeToUtc(new DateTime(year, month, day, hour, minute, 0, DateTimeKind.Unspecified), zone);

        private static DateTime At(int year, int month, int day, int hour, int minute = 0) => At(Istanbul, year, month, day, hour, minute);

        private static DateOnly Day(int year, int month, int day) => new(year, month, day);

        [Fact]
        public void Working_time_inside_a_day_is_counted_on_the_clock()
        {
            Assert.Equal(At(2026, 11, 16, 13), Office().Add(At(2026, 11, 16, 10), TimeSpan.FromHours(3)));
        }

        [Fact]
        public void Nights_and_weekends_are_not_working_time()
        {
            var calendar = Office();
            // Friday 16:00-18:00 (2 h), Monday 09:00-18:00 (9 h), Tuesday 09:00-14:00 (5 h).
            Assert.Equal(At(2026, 11, 24, 14), calendar.Add(At(2026, 11, 20, 16), TimeSpan.FromHours(16)));
            Assert.Equal(TimeSpan.FromHours(16), calendar.Between(At(2026, 11, 20, 16), At(2026, 11, 24, 14)));
            Assert.False(calendar.IsWorking(At(2026, 11, 21, 11)));
            Assert.False(calendar.IsWorking(At(2026, 11, 17, 20)));
        }

        [Fact]
        public void A_lunch_break_between_two_ranges_is_not_working_time()
        {
            var calendar = Week(Istanbul, null, "09:00-12:00", "13:00-18:00");
            Assert.Equal(At(2026, 11, 16, 14), calendar.Add(At(2026, 11, 16, 11), TimeSpan.FromHours(2)));
            Assert.False(calendar.IsWorking(At(2026, 11, 16, 12, 30)));
            Assert.True(calendar.IsWorking(At(2026, 11, 16, 13)));
            Assert.Equal(TimeSpan.FromHours(8), calendar.Between(At(2026, 11, 16, 0), At(2026, 11, 17, 0)));
        }

        [Fact]
        public void A_start_outside_working_time_waits_for_the_next_working_moment()
        {
            var calendar = Office();
            Assert.Equal(At(2026, 11, 23, 10), calendar.Add(At(2026, 11, 21, 10), TimeSpan.FromHours(1)));
            Assert.Equal(At(2026, 11, 23, 9), calendar.NextStart(At(2026, 11, 21, 10)));
            Assert.Equal(At(2026, 11, 23, 10), calendar.NextStart(At(2026, 11, 23, 10)));
            Assert.Equal(At(2026, 11, 17, 9), calendar.NextStart(At(2026, 11, 16, 18)));
        }

        [Fact]
        public void A_holiday_takes_its_days_out_of_the_working_week()
        {
            var calendar = Office(new HolidayDays(Day(2026, 11, 18), Day(2026, 11, 18)));
            // Tuesday 17:00-18:00 (1 h); Wednesday is off; Thursday 09:00-10:00.
            Assert.Equal(At(2026, 11, 19, 10), calendar.Add(At(2026, 11, 17, 17), TimeSpan.FromHours(2)));
            Assert.False(calendar.IsWorkingDay(Day(2026, 11, 18)));
            Assert.True(calendar.IsWorkingDay(Day(2026, 11, 19)));
        }

        [Fact]
        public void An_eve_is_off_from_its_time_on_its_first_day_and_its_other_days_are_off_whole()
        {
            var calendar = Office(new HolidayDays(Day(2026, 11, 18), Day(2026, 11, 19), new TimeOnly(13, 0)));
            Assert.Equal(new[] { (new TimeOnly(9, 0), new TimeOnly(13, 0)) }, calendar.RangesOn(Day(2026, 11, 18)));
            Assert.Empty(calendar.RangesOn(Day(2026, 11, 19)));
            // Wednesday 11:00-13:00 (2 h); Thursday is off; Friday 09:00-10:00.
            Assert.Equal(At(2026, 11, 20, 10), calendar.Add(At(2026, 11, 18, 11), TimeSpan.FromHours(3)));
        }

        [Fact]
        public void A_whole_day_off_wins_over_an_eve_on_the_same_day()
        {
            var calendar = Office(
                new HolidayDays(Day(2026, 11, 18), Day(2026, 11, 18), new TimeOnly(13, 0)),
                new HolidayDays(Day(2026, 11, 17), Day(2026, 11, 18)));
            Assert.Empty(calendar.RangesOn(Day(2026, 11, 18)));
        }

        [Fact]
        public void A_holiday_every_year_comes_back_on_its_dates_from_its_own_year_on()
        {
            var calendar = Office(new HolidayDays(Day(2026, 1, 1), Day(2026, 1, 1), EveryYear: true));
            Assert.False(calendar.IsWorkingDay(Day(2027, 1, 1)));   // a Friday
            Assert.True(calendar.IsWorkingDay(Day(2025, 1, 1)));    // a Wednesday, before its first year
            var once = Office(new HolidayDays(Day(2026, 1, 1), Day(2026, 1, 1)));
            Assert.True(once.IsWorkingDay(Day(2027, 1, 1)));
        }

        [Fact]
        public void A_holiday_every_year_over_New_Year_takes_both_years_days()
        {
            var calendar = Office(new HolidayDays(Day(2026, 12, 31), Day(2027, 1, 2), EveryYear: true));
            Assert.True(calendar.IsWorkingDay(Day(2028, 12, 29)));   // the Friday before it
            Assert.False(calendar.IsWorkingDay(Day(2029, 1, 1)));    // a Monday
            Assert.False(calendar.IsWorkingDay(Day(2029, 1, 2)));    // a Tuesday
            Assert.True(calendar.IsWorkingDay(Day(2029, 1, 3)));
        }

        [Fact]
        public void The_29th_of_February_every_year_is_off_only_in_a_leap_year()
        {
            var calendar = Office(new HolidayDays(Day(2024, 2, 29), Day(2024, 2, 29), EveryYear: true));
            Assert.False(calendar.IsWorkingDay(Day(2028, 2, 29)));   // a Tuesday
            Assert.True(calendar.IsWorkingDay(Day(2027, 2, 26)));    // the last Friday of a common February
            Assert.True(calendar.IsWorkingDay(Day(2027, 3, 1)));     // a Monday: not moved to the 1st of March
        }

        [Fact]
        public void A_range_ending_at_00_00_runs_to_midnight()
        {
            var calendar = Week(Istanbul, null, "18:00-00:00");
            // Monday 23:00-24:00 (1 h), Tuesday 18:00-19:00.
            Assert.Equal(At(2026, 11, 17, 19), calendar.Add(At(2026, 11, 16, 23), TimeSpan.FromHours(2)));
            Assert.True(calendar.IsWorking(At(2026, 11, 16, 23, 59)));
        }

        [Fact]
        public void The_calendars_own_time_zone_counts_never_the_servers()
        {
            var istanbul = Office();
            var tokyo = Week(Tokyo, null, "09:00-18:00");
            var monday = new DateTime(2026, 11, 16, 6, 30, 0, DateTimeKind.Utc);   // 09:30 in Istanbul, 15:30 in Tokyo
            Assert.True(istanbul.IsWorking(monday));
            Assert.True(tokyo.IsWorking(monday));
            var later = new DateTime(2026, 11, 16, 10, 0, 0, DateTimeKind.Utc);    // 13:00 in Istanbul, 19:00 in Tokyo
            Assert.True(istanbul.IsWorking(later));
            Assert.False(tokyo.IsWorking(later));
        }

        [Fact]
        public void A_time_zone_the_computer_does_not_know_is_read_as_UTC()
        {
            Assert.Equal(TimeZoneInfo.Utc, WorkingTime.ZoneOf("Nowhere/Never"));
            Assert.Null(WorkingTime.FindZone("Nowhere/Never"));
        }

        [Fact]
        public void A_change_of_the_clocks_is_counted_in_real_time()
        {
            // Every day, all day; Berlin moves its clocks forward on Sunday 29 March 2026, 02:00 → 03:00.
            var allDay = new WorkingTime(Berlin, Enum.GetValues<DayOfWeek>().Select(d => new WorkingRange(d, TimeOnly.MinValue, TimeOnly.MinValue)), []);
            var saturdayNight = At(Berlin, 2026, 3, 28, 22);
            Assert.Equal(saturdayNight.AddHours(5), allDay.Add(saturdayNight, TimeSpan.FromHours(5)));
            Assert.Equal(TimeSpan.FromHours(23), allDay.Between(At(Berlin, 2026, 3, 29, 0), At(Berlin, 2026, 3, 30, 0)));

            // The office on the Monday after: 09:00 on the summer clock.
            var office = Week(Berlin, null, "09:00-18:00");
            Assert.Equal(At(Berlin, 2026, 3, 30, 9), office.NextStart(At(Berlin, 2026, 3, 30, 8)));
        }

        [Fact]
        public void A_calendar_without_working_time_counts_none()
        {
            var none = new WorkingTime(Istanbul, [], []);
            Assert.Null(none.Add(At(2026, 11, 16, 10), TimeSpan.FromHours(1)));
            Assert.Null(none.NextStart(At(2026, 11, 16, 10)));
            Assert.Equal(TimeSpan.Zero, none.Between(At(2026, 11, 16, 0), At(2026, 11, 23, 0)));
        }

        [Fact]
        public void The_company_calendar_is_read_from_its_tables()
        {
            var calendar = WorkingTime.Of(
                new BusinessCalendar { Timezone = "Europe/Istanbul" },
                [new BusinessCalendarHour { Weekday = DayOfWeek.Monday, Starttime = new TimeOnly(9, 0), Endtime = new TimeOnly(18, 0) }],
                [new BusinessCalendarHoliday { Firstday = Day(2026, 11, 23), Lastday = Day(2026, 11, 23), Everyyear = false }]);
            Assert.Equal(Istanbul.Id, calendar.TimeZone.Id);
            Assert.True(calendar.IsWorkingDay(Day(2026, 11, 16)));
            Assert.False(calendar.IsWorkingDay(Day(2026, 11, 17)));   // Tuesday has no range
            Assert.False(calendar.IsWorkingDay(Day(2026, 11, 23)));   // a holiday Monday
        }
    }
}
