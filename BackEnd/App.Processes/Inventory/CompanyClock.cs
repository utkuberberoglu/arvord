using System.Globalization;
using App.Sdk;
using App.Sdk.Tables;

namespace App.Processes.Inventory
{
    /// <summary>
    /// The company's clock: the business calendar's time zone (UTC when none is set or this computer does not know it). The
    /// times a page writes as words - when a run started and finished, the day an order started - are read on it, as people
    /// read a clock; what is stored stays UTC. "Today" is the company's everywhere in the package: Produce, every report's
    /// Period and days (<see cref="ReportPeriod.Bounds"/>), and the day a price's "valid until" is compared with
    /// (<see cref="TodayOf"/>: Prices, Buy's prices, Reorder suggestions).
    /// </summary>
    public sealed class CompanyClock(TimeZoneInfo zone)
    {
        public TimeZoneInfo Zone { get; } = zone;

        /// <summary>The clock of the company's business calendar.</summary>
        public static CompanyClock Of(IFlowContext context)
        {
            var id = context.Query<BusinessCalendar>().Select(c => c.TimeZone).ToList().FirstOrDefault();
            return new CompanyClock(!string.IsNullOrWhiteSpace(id) && TimeZoneInfo.TryFindSystemTimeZoneById(id, out var found) ? found : TimeZoneInfo.Utc);
        }

        /// <summary>A stored (UTC) moment on the company's clock.</summary>
        public DateTime Local(DateTime utc) => TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utc, DateTimeKind.Utc), Zone);

        /// <summary>A moment on the company's clock as stored (UTC); a time a clock change skips counts from just after it.</summary>
        public DateTime Utc(DateTime local)
        {
            var wall = DateTime.SpecifyKind(local, DateTimeKind.Unspecified);
            while (Zone.IsInvalidTime(wall))
                wall = wall.AddMinutes(30);
            return TimeZoneInfo.ConvertTimeToUtc(wall, Zone);
        }

        /// <summary>Today on the company's clock.</summary>
        public DateTime Today(DateTime utcNow) => Local(utcNow).Date;

        /// <summary>Today on the company's clock, with one read of the business calendar - read it once per call, not per row.</summary>
        public static DateTime TodayOf(IFlowContext context) => Of(context).Today(context.UtcNow);

        /// <summary>The day of a stored moment, as the package writes days: "21 Nov 2026".</summary>
        public string Day(DateTime utc) => TradeState.Day(Local(utc));

        /// <summary>A stored moment with its time, where the order of events matters (runs): "21 Nov 2026 09:05".</summary>
        public string Moment(DateTime utc) => Local(utc).ToString("d MMM yyyy HH:mm", CultureInfo.InvariantCulture);
    }
}
