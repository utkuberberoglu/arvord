using App.Application.Features.Engine;
using App.Application.Features.Pages;
using App.Application.Features.ProcessStart;
using App.Application.Features.Tasks;
using App.Testing;
using App.Tests.Code;
using App.Tests.Code.Lines;
using System.Text.Json;

namespace App.Tests.Features.PageDesign
{
    /// <summary>
    /// A table field that carries a document's lines (SDK 1.17; BackEnd/CLAUDE.md "Process data and product tables"): a
    /// column whose cell is chosen per row from the process code's list ([Lookup] on the column), the choice filling that
    /// row's other columns; and a column the code works out ([FieldStates] ComputedColumn), read-only inside the editable
    /// table - what is typed into it is ignored, the code's value is what the page shows and what is kept.
    /// </summary>
    public sealed class TableLinesTests
    {
        private static readonly Guid Table = Guid.Parse(LinesProcess.LinesId);

        private static Dictionary<Guid, object?> Line(string code, decimal quantity, decimal typedTotal) => new()
        {
            [Table] = new[]
            {
                new Dictionary<string, object?>
                {
                    [LinesProcess.ItemCodeId] = code,
                    [LinesProcess.QuantityId] = quantity,
                    [LinesProcess.TotalId] = typedTotal
                }
            }
        };

        private static JsonElement OnlyRow(List<PageFieldDto> fields) =>
            Assert.Single(Assert.IsType<JsonElement>(fields.Single(f => f.FieldId == Table).Value).EnumerateArray());

        [Theory, ClassData(typeof(Engines))]
        public async Task A_column_lists_its_choices_per_row_and_a_choice_fills_its_row(string engine)
        {
            var host = await Hosts.For(engine);
            var lines = await CodedDesigns.LinesAsync(host);
            var person = await host.NewPersonAsync(null);

            var form = (await person.Api.Get<StartFormDto>($"api/Processes/{lines.Id}/StartForm")).Ok();
            var columns = form.Fields.Single(f => f.FieldId == Table).Columns.ToDictionary(c => c.FieldId.ToString());
            Assert.True(columns[LinesProcess.ItemCodeId].HasLookup);
            Assert.False(columns[LinesProcess.ItemNameId].HasLookup);

            var choices = (await person.Api.Post<List<LookupItemDto>>($"api/Processes/{lines.Id}/Lookups/{LinesProcess.ItemCodeId}",
                new PageLookupRequest("bolt", null))).Ok();
            var bolt = Assert.Single(choices);
            Assert.Equal("A-1", Assert.IsType<JsonElement>(bolt.Value).GetString());
            var filled = Assert.Single(bolt.Fills);
            Assert.Equal(Guid.Parse(LinesProcess.ItemNameId), filled.Key);
            Assert.Equal("Bolt", Assert.IsType<JsonElement>(filled.Value).GetString());
        }

        [Theory, ClassData(typeof(Engines))]
        public async Task A_computed_column_shows_and_keeps_the_code_s_value_not_what_is_typed(string engine)
        {
            var host = await Hosts.For(engine);
            var lines = await CodedDesigns.LinesAsync(host);
            var person = await host.NewPersonAsync(null);

            var form = (await person.Api.Get<StartFormDto>($"api/Processes/{lines.Id}/StartForm")).Ok();
            var columns = form.Fields.Single(f => f.FieldId == Table).Columns.ToDictionary(c => c.FieldId.ToString());
            Assert.True(columns[LinesProcess.TotalId].IsComputed);
            Assert.False(columns[LinesProcess.QuantityId].IsComputed);

            var preview = (await person.Api.Post<PagePreviewDto>($"api/Processes/{lines.Id}/Preview", new PagePreviewRequest(Line("A-1", 3, 999)))).Ok();
            var row = OnlyRow(preview.Fields);
            Assert.Equal(6m, row.GetProperty(LinesProcess.TotalId).GetDecimal());
            Assert.Equal(3m, row.GetProperty(LinesProcess.QuantityId).GetDecimal());

            var started = await person.StartAsync(lines, "Send", Line("A-1", 4, 999));
            var check = await person.TaskAsync(started.InstanceId, "Check");
            var kept = OnlyRow((await person.Api.Get<TaskDto>($"api/Tasks/{check.StepId}")).Ok().Fields);
            Assert.Equal(8m, kept.GetProperty(LinesProcess.TotalId).GetDecimal());
            Assert.Equal("A-1", kept.GetProperty(LinesProcess.ItemCodeId).GetString());
        }

        // Two rows: the first with its supplier, a record as the page sends a choice ({ id, text }), or as typed text; the second
        // without one.
        private static Dictionary<Guid, object?> Supplied(object supplier) => new()
        {
            [Table] = new[]
            {
                new Dictionary<string, object?> { [LinesProcess.ItemCodeId] = "A-1", [LinesProcess.SupplierId] = supplier },
                new Dictionary<string, object?> { [LinesProcess.ItemCodeId] = "B-2" }
            }
        };

        private static object Sent(App.Sdk.Reference record) => new { id = record.Id, text = record.Text };

        [Theory, ClassData(typeof(Engines))]
        public async Task A_dropdown_column_keeps_each_rows_chosen_record_and_the_code_reads_its_id(string engine)
        {
            var host = await Hosts.For(engine);
            var lines = await CodedDesigns.LinesAsync(host);
            var person = await host.NewPersonAsync(null);
            var supplierId = Guid.Parse(LinesProcess.SupplierId);

            // A Dropdown column (2026-12-04): its choices are records; another column's choice may fill it with one (FillColumn).
            var form = (await person.Api.Get<StartFormDto>($"api/Processes/{lines.Id}/StartForm")).Ok();
            var column = form.Fields.Single(f => f.FieldId == Table).Columns.Single(c => c.FieldId == supplierId);
            Assert.Equal((FieldDataTypes.Reference, true), (column.DataType, column.HasLookup));
            var acme = Assert.Single((await person.Api.Post<List<LookupItemDto>>($"api/Processes/{lines.Id}/Lookups/{supplierId}",
                new PageLookupRequest("acm", null))).Ok());
            Assert.Equal(LinesProcess.Acme.Id, Assert.IsType<JsonElement>(acme.Value).GetProperty("id").GetGuid());
            var nut = Assert.Single((await person.Api.Post<List<LookupItemDto>>($"api/Processes/{lines.Id}/Lookups/{LinesProcess.ItemCodeId}",
                new PageLookupRequest("nut", null))).Ok());
            var filled = Assert.IsType<JsonElement>(nut.Fills[supplierId]);
            Assert.Equal((LinesProcess.Globex.Id, "Globex"), (filled.GetProperty("id").GetGuid(), filled.GetProperty("text").GetString()));

            // The code reads each row's record: request.Form.Lines[i].Supplier, its Id (none chosen: null) - as sent, and as kept on the
            // next step.
            var rows = Supplied(Sent(LinesProcess.Acme));
            Assert.Equal(new Guid?[] { LinesProcess.Acme.Id, null }, (await person.Api.Post<List<Guid?>>($"api/Processes/{lines.Id}/Commands/suppliers",
                new PageCallRequest(rows, null))).Ok());
            var started = await person.StartAsync(lines, "Send", rows);
            var check = await person.TaskAsync(started.InstanceId, "Check");
            Assert.Equal(new Guid?[] { LinesProcess.Acme.Id, null }, (await person.Api.Post<List<Guid?>>($"api/Tasks/{check.StepId}/Commands/suppliers",
                new PageCallRequest(null, null))).Ok());

            // The done step's page keeps the record as it was chosen: its Id and its text.
            await person.ActAsync(check.StepId, "Done");
            var done = Assert.IsType<JsonElement>((await person.Api.Get<TaskDto>($"api/Tasks/{check.StepId}")).Ok().Fields.Single(f => f.FieldId == Table).Value);
            var kept = done.EnumerateArray().First().GetProperty(LinesProcess.SupplierId);
            Assert.Equal((LinesProcess.Acme.Id, "Acme"), (kept.GetProperty("id").GetGuid(), kept.GetProperty("text").GetString()));

            // Text typed and not chosen is no record: refused, naming the row and the column.
            Assert.Contains("\"Lines\" row 1: \"Supplier\" must be chosen from the list.",
                string.Join(" ", (await person.TryStartAsync(lines, "Send", Supplied("Acme"))).Refused(System.Net.HttpStatusCode.BadRequest)), StringComparison.Ordinal);
        }
    }
}
