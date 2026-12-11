using System.Linq.Expressions;
using App.Sdk;

namespace App.Processes.Inventory
{
    /// <summary>
    /// The one "Period" choice of the package's reports' Find rows (EXPERIENCE.md "Find row", Decided Q7), the same choices and
    /// words on every report (Purchase report, Sales report, Production report, Item history): Last 30 days, Last 3 months, This
    /// year, All time, Custom - Custom alone shows From and To (both days included), any other choice hides them and they do
    /// not count. Each report keeps its own default (it sets it in its [Defaults]). The days are the company's (its clock,
    /// <see cref="CompanyClock"/>): every report reads its records through <see cref="Bounds"/>, so "Last 30 days" is the same
    /// days on every page. Pure rules, no data.
    ///
    ///   [Lookup("&lt;period-field-guid&gt;")] ... => ReportPeriod.Items&lt;MyFormData&gt;();
    ///   [FieldStates] ... => ReportPeriod.ShowDays(request, request.Form.Period, f => f.From, f => f.To);
    ///   var clock = CompanyClock.Of(context);
    ///   var (from, before) = ReportPeriod.Bounds(form.Period, clock, context.UtcNow, form.From, form.To);
    /// </summary>
    public static class ReportPeriod
    {
        public const string Last30Days = "Last 30 days";
        public const string Last3Months = "Last 3 months";
        public const string ThisYear = "This year";
        public const string AllTime = "All time";
        public const string Custom = "Custom";

        /// <summary>The choices, in the order offered.</summary>
        public static readonly string[] Choices = [Last30Days, Last3Months, ThisYear, AllTime, Custom];

        /// <summary>The choices as a Period field's lookup lists them.</summary>
        public static List<LookupItem<TForm>> Items<TForm>() where TForm : class =>
            Choices.Select(p => new LookupItem<TForm>(p, p)).ToList();

        /// <summary>Whether the period is Custom (case and spaces do not matter): From and To are shown and count.</summary>
        public static bool IsCustom(string? period) => Is(period, Custom);

        /// <summary>From and To on the page: shown for a Custom period, hidden for any other choice (and then they do not count).</summary>
        public static void ShowDays<TForm>(PageRequest<TForm> request, string? period, Expression<Func<TForm, object?>> from,
            Expression<Func<TForm, object?>> to) where TForm : class
        {
            if (IsCustom(period))
                return;
            request.Hide(from);
            request.Hide(to);
        }

        /// <summary>
        /// The days a period means: a record counts when it falls on or after From and before Before (null: no bound). Last 30
        /// days and Last 3 months reach back from today (its day); This year starts on 1 January; Custom is its From to its To,
        /// both days included (either may be left empty); All time - and an empty or unknown choice - has no bound. today: the
        /// company's today (<see cref="CompanyClock.Today"/>); the days are on its clock.
        /// </summary>
        public static (DateTime? From, DateTime? Before) Days(string? period, DateTime today, DateTime? from, DateTime? to)
        {
            var day = today.Date;
            if (Is(period, Last30Days))
                return (day.AddDays(-30), null);
            if (Is(period, Last3Months))
                return (day.AddMonths(-3), null);
            if (Is(period, ThisYear))
                return (new DateTime(day.Year, 1, 1, 0, 0, 0, day.Kind), null);
            if (Is(period, Custom))
                return (from?.Date, to?.Date.AddDays(1));
            return (null, null);
        }

        /// <summary>
        /// The period as stored moments (UTC), the one way every report of the package reads its records: the
        /// <see cref="Days"/> of the company's today, each day from midnight on the company's clock - a record counts when its
        /// stored time is on or after From and before Before (null: no bound).
        /// </summary>
        public static (DateTime? From, DateTime? Before) Bounds(string? period, CompanyClock clock, DateTime utcNow, DateTime? from, DateTime? to)
        {
            var (first, before) = Days(period, clock.Today(utcNow), from, to);
            return (first is DateTime day ? clock.Utc(day) : (DateTime?)null, before is DateTime end ? clock.Utc(end) : (DateTime?)null);
        }

        private static bool Is(string? value, string choice) => string.Equals(value?.Trim(), choice, StringComparison.OrdinalIgnoreCase);
    }
}
