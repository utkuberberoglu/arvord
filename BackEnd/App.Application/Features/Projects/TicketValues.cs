using App.Application.Texts;
using App.Domain.Entities;
using App.Domain.Enums;
using System.Globalization;
using System.Text.RegularExpressions;

namespace App.Application.Features.Projects
{
    /// <summary>
    /// The one place for how a ticket's values read as text: a custom field's value (the typed column its type uses,
    /// as the screen sends it and the history keeps it) and a duration ("1h 30m" ↔ minutes: an estimate, a work log).
    /// </summary>
    public static class TicketValues
    {
        /// <summary>A custom field's value as text: the text, a number, a day (yyyy-MM-dd), true/false, an option's or person's Id; null: none.</summary>
        public static string? Raw(ProjectTicketFieldValue? value, TicketFieldType type) => value is null ? null : type switch
        {
            TicketFieldType.Text => value.Textvalue,
            TicketFieldType.Number => value.Numbervalue?.ToString("0.####", CultureInfo.InvariantCulture),
            TicketFieldType.Date => value.Datevalue?.ToString(TicketColumns.DayFormat, CultureInfo.InvariantCulture),
            TicketFieldType.Bool => value.Boolvalue is bool b ? (b ? "true" : "false") : null,
            TicketFieldType.Option => value.Ticketfieldoptionid?.ToString(),
            _ => value.Userid?.ToString()
        };

        /// <summary>
        /// Reads a value sent for a field into its typed column; empty: null (no value). The option must be the field's,
        /// the person must exist (checked by the caller's lists). Problem: why it cannot be read.
        /// </summary>
        public static (ProjectTicketFieldValue? Value, string? Problem) Read(TicketField field, string? text,
            IReadOnlyCollection<Guid> options, Func<Guid, bool> personExists)
        {
            if (string.IsNullOrWhiteSpace(text))
                return (null, null);
            var value = text.Trim();
            var row = new ProjectTicketFieldValue { Ticketfieldid = field.Id };
            switch (field.Datatype)
            {
                case TicketFieldType.Text:
                    if (value.Length > 4000)
                        return (null, Text.Of("tickets.valueTooLong", new { field = field.Name }));
                    row.Textvalue = value;
                    break;
                case TicketFieldType.Number:
                    if (!decimal.TryParse(value, NumberStyles.Number, CultureInfo.InvariantCulture, out var number) || Math.Abs(number) >= 1_000_000_000_000_000m)
                        return (null, Text.Of("tickets.valueNumber", new { field = field.Name }));
                    row.Numbervalue = Math.Round(number, 4);
                    break;
                case TicketFieldType.Date:
                    if (!DateTime.TryParseExact(value, TicketColumns.DayFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out var day))
                        return (null, Text.Of("tickets.valueDay", new { field = field.Name }));
                    row.Datevalue = day;
                    break;
                case TicketFieldType.Bool:
                    if (!bool.TryParse(value, out var yes))
                        return (null, Text.Of("tickets.valueYesNo", new { field = field.Name }));
                    row.Boolvalue = yes;
                    break;
                case TicketFieldType.Option:
                    if (!Guid.TryParse(value, out var option) || !options.Contains(option))
                        return (null, Text.Of("tickets.valueChoice", new { field = field.Name }));
                    row.Ticketfieldoptionid = option;
                    break;
                default:
                    if (!Guid.TryParse(value, out var person) || !personExists(person))
                        return (null, Text.Of("tickets.valuePerson", new { field = field.Name }));
                    row.Userid = person;
                    break;
            }
            return (row, null);
        }

        private static readonly Regex DurationPattern = new(@"^\s*(?:(\d+(?:[.,]\d+)?)\s*h)?\s*(?:(\d+)\s*m)?\s*$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        /// <summary>A duration as people write it: "90" (minutes), "1h 30m", "2h", "45m", "1.5h"; at most a year of minutes.</summary>
        public static bool TryMinutes(string? text, out int minutes)
        {
            minutes = 0;
            var value = text?.Trim() ?? string.Empty;
            if (value.Length == 0)
                return false;
            if (int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var plain))
                minutes = plain;
            else if (DurationPattern.Match(value) is { Success: true } match && (match.Groups[1].Success || match.Groups[2].Success))
            {
                var hours = match.Groups[1].Success ? decimal.Parse(match.Groups[1].Value.Replace(',', '.'), CultureInfo.InvariantCulture) : 0;
                var rest = match.Groups[2].Success ? int.Parse(match.Groups[2].Value, CultureInfo.InvariantCulture) : 0;
                minutes = (int)Math.Round(hours * 60) + rest;
            }
            else
                return false;
            return minutes > 0 && minutes <= 525_600;
        }

        /// <summary>Minutes as people read them: "1h 30m", "2h", "45m".</summary>
        public static string Duration(int minutes) =>
            minutes >= 60 ? (minutes % 60 == 0 ? $"{minutes / 60}h" : $"{minutes / 60}h {minutes % 60}m") : $"{minutes}m";
    }
}
