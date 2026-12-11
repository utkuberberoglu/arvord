# Dates and times

**I want to:** handle days and moments without time-zone mistakes.

Every time the product keeps is UTC. A person always sees a moment in their own clock; only UTC compares the same
everywhere.

## Two field types

| Field | Means | Kept as | In C# |
| --- | --- | --- | --- |
| **Date** | a day, with no time and no time zone | `yyyy-MM-dd` | `DateTime?` at 00:00 (Kind Unspecified) |
| **Date & time** | a moment | UTC, `yyyy-MM-ddTHH:mm:ssZ`, to the second | `DateTime?` in UTC (Kind Utc) |

A **Date** is the same day for everyone: "the leave starts on 3 March". Compare and subtract Dates freely.

A **Date & time** is typed and shown in each person's own clock (their browser's) and reaches your code in UTC. When your
code sets one, give it a UTC value: a value without a Kind is taken as UTC, a local one is turned to UTC.

```csharp
using App.Sdk;

namespace App.Processes.LeaveRequest
{
    public static class LeaveDays
    {
        /// <summary>Calendar days from the start date to the end date, both included; null while one is missing.</summary>
        public static decimal? CalendarDays(DateTime? start, DateTime? end) =>
            start is { } from && end is { } to && to >= from ? (decimal)(to - from).TotalDays + 1 : null;
    }
}
```

## Now and today

`Context.UtcNow` is the moment of the call, in UTC. Its `.Date` is today **in UTC**, which near midnight is not the company's
today. The company's clock is the business calendar's time zone (Administration → Business calendar), an IANA id in the
product table `BusinessCalendar`. There is no SDK method for the company's today; read the time zone yourself:

```csharp
using App.Sdk;
using App.Sdk.Tables;

namespace App.Processes.LeaveRequest
{
    public static class CompanyDay
    {
        /// <summary>Today on the company's clock (UTC when no time zone is set or this computer does not know it).</summary>
        public static DateTime Today(IFlowContext context)
        {
            var id = context.Query<BusinessCalendar>().Select(c => c.TimeZone).ToList().FirstOrDefault();
            var zone = !string.IsNullOrWhiteSpace(id) && TimeZoneInfo.TryFindSystemTimeZoneById(id, out var found) ? found : TimeZoneInfo.Utc;
            return TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(context.UtcNow, DateTimeKind.Utc), zone).Date;
        }
    }
}
```

## In tables

A `DateTime` column keeps whole seconds and no time zone. Store a moment as UTC, or a day as its date at 00:00. Read back, a
value has no Kind; you know which of the two the column holds.

## In lists and in page.js

A command's answer goes to the browser as JSON. A `DateTime` with Kind Utc goes out with a `Z`, and lists show it in the
viewer's own clock. A `DateTime` without a Kind - every value read from a table - goes out without a zone, and the browser
reads it as its own local time, which is wrong for a UTC moment. So:

- a moment: `DateTime.SpecifyKind(value, DateTimeKind.Utc)` before you return it;
- a day: return text you format yourself (`value.ToString("d MMM yyyy", CultureInfo.InvariantCulture)`), or a `DateOnly`
  (shown as `yyyy-MM-dd`).

```csharp
using App.Sdk;

namespace App.Processes.LeaveRequest
{
    public sealed partial class LeaveRequestProcess
    {
        /// <summary>The initiator's leaves: when each was saved (a moment) and its first day (a day).</summary>
        [Command("leaveTimes", ReadOnly = true)]
        public object LeaveTimes(CommandRequest<LeaveRequestFormData> request)
        {
            var person = request.Context.Initiator.Id;
            return (from l in request.Context.Data.Query<Leave>()
                    join i in request.Context.Query<App.Sdk.Tables.WorkflowInstance>() on l.Id equals i.Id
                    where i.InitiatorUserId == person
                    select new { l.Id, i.StartedAt, l.StartDate })
                .ToList()
                .Select(r => new { r.Id, Sent = DateTime.SpecifyKind(r.StartedAt, DateTimeKind.Utc), From = DateOnly.FromDateTime(r.StartDate) });
        }
    }
}
```

## Giving a Date field a value from a choice or a read-only value

A `[Lookup]` choice's `Fill` and a `[FieldDefault]` answer are taken in the field's stored form. For a **Date** field give a
`DateTime` - the form property's type, what the Page designer's code gives - or a `DateOnly` (or the text `yyyy-MM-dd`):
only its day is kept, whatever the time of day, as when you set `request.Form.StartDate` directly in `[Defaults]`, a
computed field, an action or step code.

## Working days

There is no SDK method that counts working days between two dates. The business calendar is readable - `BusinessCalendar`
(its time zone), `BusinessCalendarHour` (the working hours of each weekday) and `BusinessCalendarHoliday` (holidays, an eve
off from a time, every-year holidays) through `Context.Query<T>()` - and the count is yours to write. A step timer can count
working time without code (Flow designer → Timer → "of working time").
