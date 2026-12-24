using System.ComponentModel.DataAnnotations;

namespace App.Domain.Entities
{
    /// <summary>
    /// The company's business calendar (user decision 2026-11-15: one calendar for the company; every count of working time
    /// comes from it). One row, CompanyId, made at start when missing and never deleted; its working week is
    /// BusinessCalendarHours, its holidays BusinessCalendarHolidays. Timezone: the IANA id ("Europe/Istanbul") the week and
    /// the holidays are read in - its wall clock, never the server's. The rules: App.Application Calendar/WorkingTime.
    /// </summary>
    public class BusinessCalendar
    {
        /// <summary>The company's calendar: the only row.</summary>
        public static readonly Guid CompanyId = new("6b2f4c1e-8d3a-4f5b-9c7e-2a1d0e9f8b34");

        [Key]
        public Guid Id { get; set; }
        public string Timezone { get; set; } = string.Empty;
        /// <summary>When the row was last changed (null: never). Kept when it is saved (TimestampInterceptor); services do not set it.</summary>
        public DateTime? Updatedat { get; set; }
    }

    /// <summary>
    /// A range of the working week: on Weekday from Starttime to Endtime, on the calendar's wall clock. A day can have
    /// several (a lunch break is the gap between two); a day without one is not a working day. Endtime 00:00 is midnight,
    /// the end of the day. The week is saved whole, its rows replaced - a row never changes in place.
    /// </summary>
    public class BusinessCalendarHour
    {
        [Key]
        public Guid Id { get; set; }
        public DayOfWeek Weekday { get; set; }
        public TimeOnly Starttime { get; set; }
        public TimeOnly Endtime { get; set; }
        public DateTime Createdat { get; set; }
    }

    /// <summary>
    /// A holiday: its days Firstday to Lastday are not working time. Offfrom: its first day is off only from that time (an
    /// eve; null = the whole day). Everyyear: it comes back on the same dates every year from its own year on.
    /// </summary>
    public class BusinessCalendarHoliday
    {
        [Key]
        public Guid Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public DateOnly Firstday { get; set; }
        public DateOnly Lastday { get; set; }
        public TimeOnly? Offfrom { get; set; }
        public bool Everyyear { get; set; }
        public DateTime Createdat { get; set; }
        /// <summary>When the row was last changed (null: never). Kept when it is saved (TimestampInterceptor); services do not set it.</summary>
        public DateTime? Updatedat { get; set; }
    }
}
