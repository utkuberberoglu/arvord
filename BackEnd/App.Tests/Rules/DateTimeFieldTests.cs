using App.Application.Features.Engine;
using App.Application.Features.Processes;
using App.Domain.Entities;
using System.Reflection;
using System.Text.Json;

namespace App.Tests.Rules
{
    /// <summary>
    /// A "Date &amp; time" field (FieldDataTypes.DateTime, user request 2026-11-28: hourly leave; BackEnd/CLAUDE.md "Process
    /// data", FormValues): its value is a moment kept in UTC as "yyyy-MM-ddTHH:mm:ssZ", to the second. What a page sends with
    /// its zone (the person's own clock) is turned to UTC; a time without a zone - process code's, a table's - is UTC already,
    /// as every time in the product. Text that is not a moment is refused with the field's name. A Date field stays a day,
    /// also when process code gives it a DateTime.
    /// </summary>
    public sealed class DateTimeFieldTests
    {
        private static readonly TemplateWorkflowField Starts = new() { Id = Guid.NewGuid(), Label = "Leave starts", Datatype = FieldDataTypes.DateTime };
        private static readonly TemplateWorkflowField Day = new() { Id = Guid.NewGuid(), Label = "Leave day", Datatype = FieldDataTypes.Date };

        private static (FormValues Values, List<string> Errors) Submit(TemplateWorkflowField field, string value)
        {
            var values = FormValues.Parse(null);
            var errors = values.Accept(new Dictionary<Guid, string> { [field.Id] = FieldModes.Editable },
                new Dictionary<Guid, TemplateWorkflowField> { [field.Id] = field },
                new Dictionary<Guid, JsonElement> { [field.Id] = JsonSerializer.SerializeToElement(value) });
            return (values, errors);
        }

        [Theory]
        [InlineData("2026-11-28T09:30:00+03:00", "2026-11-28T06:30:00Z")]
        [InlineData("2026-11-28T06:30:00Z", "2026-11-28T06:30:00Z")]
        [InlineData("2026-11-28T06:30:00.123Z", "2026-11-28T06:30:00Z")]
        [InlineData("2026-11-28T06:30", "2026-11-28T06:30:00Z")]
        public void A_moment_is_kept_in_UTC_to_the_second(string sent, string kept)
        {
            var (values, errors) = Submit(Starts, sent);

            Assert.Empty(errors);
            Assert.Equal(kept, values.Get(Starts.Id)!.Value.GetString());
        }

        [Fact]
        public void Text_that_is_not_a_moment_is_refused_with_the_fields_name()
        {
            var (_, errors) = Submit(Starts, "tomorrow");

            Assert.Equal(new[] { "\"Leave starts\" must be a date and a time." }, errors);
        }

        [Fact]
        public void A_Date_field_stays_a_day()
        {
            var (values, errors) = Submit(Day, "2026-11-28");

            Assert.Empty(errors);
            Assert.Equal("2026-11-28", values.Get(Day.Id)!.Value.GetString());
        }

        [Theory]
        [InlineData(DateTimeKind.Unspecified)]
        [InlineData(DateTimeKind.Utc)]
        public void A_moment_from_process_code_is_UTC(DateTimeKind kind)
        {
            var values = FormValues.Parse(null);

            Assert.True(values.TrySet(Starts, new DateTime(2026, 11, 28, 6, 30, 0, kind)));
            Assert.Equal("2026-11-28T06:30:00Z", values.Get(Starts.Id)!.Value.GetString());
        }

        // ---- A Date from process code: a [FieldDefault] answer, a [Lookup] choice's value and Fill (FormValues.TrySet) ----
        // The rule (App.Sdk Pages.cs, docs/processes/choices-and-values.md): the answer is the field's type - for a Date field
        // the form property's DateTime, or a DateOnly; a Date keeps its day, whatever the time of day. Null leaves it empty.

        [Theory]
        [InlineData(0, 0, DateTimeKind.Unspecified)]
        [InlineData(15, 45, DateTimeKind.Unspecified)]
        [InlineData(0, 0, DateTimeKind.Utc)]
        [InlineData(23, 30, DateTimeKind.Utc)]
        public void A_day_from_process_code_keeps_its_day(int hour, int minute, DateTimeKind kind)
        {
            var values = FormValues.Parse(null);

            Assert.True(values.TrySet(Day, new DateTime(2026, 11, 28, hour, minute, 0, kind)));
            Assert.Equal("2026-11-28", values.Get(Day.Id)!.Value.GetString());
        }

        [Fact]
        public void A_DateOnly_from_process_code_is_a_day()
        {
            var values = FormValues.Parse(null);

            Assert.True(values.TrySet(Day, new DateOnly(2026, 11, 28)));
            Assert.Equal("2026-11-28", values.Get(Day.Id)!.Value.GetString());
        }

        [Fact]
        public void Null_from_process_code_leaves_a_Date_empty()
        {
            var values = FormValues.Parse(null);

            Assert.True(values.TrySet(Day, null));
            Assert.Equal(JsonValueKind.Null, values.Get(Day.Id)!.Value.ValueKind);
        }

        public sealed class DayForm
        {
            public DateTime? Day { get; set; }
        }

        public sealed class DayOnlyForm
        {
            public DateOnly? Day { get; set; }
        }

        private static CompiledProcess FormOf(Type form) =>
            new() { FormType = form, Fields = new Dictionary<Guid, PropertyInfo> { [Day.Id] = form.GetProperty("Day")! } };

        [Fact]
        public void A_day_from_process_code_is_stored_as_the_form_writes_it_and_reads_back()
        {
            var values = FormValues.Parse(null);
            values.TrySet(Day, new DateTime(2026, 11, 28, 15, 45, 0));
            var written = FormValues.Parse(null);
            written.FromForm(FormOf(typeof(DayForm)), new DayForm { Day = new DateTime(2026, 11, 28, 15, 45, 0) },
                new Dictionary<Guid, TemplateWorkflowField> { [Day.Id] = Day });

            Assert.Equal(written.Get(Day.Id)!.Value.GetString(), values.Get(Day.Id)!.Value.GetString());
            Assert.Equal(new DateTime(2026, 11, 28), ((DayForm)values.ToForm(FormOf(typeof(DayForm)))).Day);
            Assert.Equal(new DateOnly(2026, 11, 28), ((DayOnlyForm)values.ToForm(FormOf(typeof(DayOnlyForm)))).Day);
        }
    }
}
