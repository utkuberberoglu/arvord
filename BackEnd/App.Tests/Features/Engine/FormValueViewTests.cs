using App.Application.Features.Engine;
using App.Repositories;
using App.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using System.Text.Json;

namespace App.Tests.Features.Engine
{
    /// <summary>
    /// Form values readable by name (owner's decision 2026-12-02; db/README.md "Reading form data by name"): values stay
    /// stored by field GUID, and the database's views WorkflowInstanceValues, WorkflowStepValues and
    /// WorkflowInstanceTableValues show each with its field's code and label - made by the API's migration, so a new
    /// installation has them. Value is one text on both databases: a string as its text, a number as written, true / false,
    /// a JSON null as NULL, an object or array as its JSON text as stored; a deleted field's value still shows, marked.
    /// </summary>
    public sealed class FormValueViewTests
    {
        private sealed record Fields(Guid Title, Guid Count, Guid Amount, Guid Day, Guid Urgent, Guid Owner, Guid Comment, Guid Note,
            Guid Lines, Guid Item, Guid Qty, Guid Supplier);

        private sealed record ValueRow(string Code, string Label, string DataType, bool IsDeleted, string? Value);

        private static async Task<(ProcessDesign Design, Fields Fields)> OrderAsync(ApiHost host)
        {
            var admin = await host.Admin();
            var design = await (await ProcessDesign.CreateAsync(admin, "Order by name")).AddActionAsync("Start", "Send");
            await design.AddPathToNewStepAsync("Start", "Send", "Check", Who.Initiator);
            await design.AddActionAsync("Check", "Done");
            var f = new Fields(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(),
                Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());
            await design.AddFieldWithIdAsync(host, f.Title, "Title", "Order title", FieldDataTypes.Text);
            await design.AddFieldWithIdAsync(host, f.Count, "Count", "How many", FieldDataTypes.Number);
            await design.AddFieldWithIdAsync(host, f.Amount, "Amount", "Amount", FieldDataTypes.Decimal);
            await design.AddFieldWithIdAsync(host, f.Day, "Day", "Delivery day", FieldDataTypes.Date);
            await design.AddFieldWithIdAsync(host, f.Urgent, "Urgent", "Urgent?", FieldDataTypes.Bool);
            await design.AddFieldWithIdAsync(host, f.Owner, "Owner", "Owner", FieldDataTypes.Reference);
            await design.AddFieldWithIdAsync(host, f.Comment, "Comment", "Comment", FieldDataTypes.Text);
            await design.AddFieldWithIdAsync(host, f.Note, "Note", "Note", FieldDataTypes.Text);
            await design.AddFieldWithIdAsync(host, f.Lines, "Lines", "Lines", FieldDataTypes.Table);
            await design.AddFieldWithIdAsync(host, f.Item, "Item", "Item", FieldDataTypes.Text, f.Lines);
            await design.AddFieldWithIdAsync(host, f.Qty, "Qty", "Quantity", FieldDataTypes.Number, f.Lines);
            await design.AddFieldWithIdAsync(host, f.Supplier, "Supplier", "Supplier", FieldDataTypes.Reference, f.Lines);
            await design.GoLiveAsync();
            return (design, f);
        }

        // The view's rows through the test API's own database connection, as a report in SQL reads them.
        private static async Task<List<object?[]>> ReadAsync(ApiHost host, string sql, Guid instanceId)
        {
            using var scope = host.Services.CreateScope();
            var connection = scope.ServiceProvider.GetRequiredService<AppDbContext>().Database.GetDbConnection();
            await connection.OpenAsync();
            await using var command = connection.CreateCommand();
            command.CommandText = sql;
            var parameter = command.CreateParameter();
            parameter.ParameterName = "@p0";
            parameter.Value = instanceId;
            command.Parameters.Add(parameter);
            var rows = new List<object?[]>();
            await using var reader = await command.ExecuteReaderAsync();
            while (await reader.ReadAsync())
                rows.Add(Enumerable.Range(0, reader.FieldCount).Select(i => reader.IsDBNull(i) ? null : reader.GetValue(i)).ToArray());
            return rows;
        }

        private static async Task<Dictionary<string, ValueRow>> ValuesAsync(ApiHost host, Guid instanceId) =>
            (await ReadAsync(host, "SELECT \"Code\", \"Label\", \"DataType\", \"IsDeleted\", \"Value\" FROM \"WorkflowInstanceValues\" "
                + "WHERE \"WorkflowInstanceId\" = @p0", instanceId))
            .Select(r => new ValueRow((string)r[0]!, (string)r[1]!, (string)r[2]!, (bool)r[3]!, (string?)r[4]))
            .ToDictionary(r => r.Code);

        [Theory, ClassData(typeof(Engines))]
        public async Task Every_value_reads_by_its_fields_code_and_label(string engine)
        {
            var host = await Hosts.For(engine);
            var (design, f) = await OrderAsync(host);
            var owner = Guid.NewGuid();
            var person = await host.NewPersonAsync(null);
            var started = await person.StartAsync(design, "Send", new()
            {
                [f.Title] = "Çağrı's order",
                [f.Count] = 42,
                [f.Amount] = 12.50m,
                [f.Day] = "2026-12-02",
                [f.Urgent] = true,
                [f.Owner] = new { id = owner, text = "Annual leave" },
                [f.Comment] = null,
                [f.Lines] = new[]
                {
                    new Dictionary<string, object?> { [f.Item.ToString()] = "Pen", [f.Qty.ToString()] = 2, [f.Supplier.ToString()] = new { id = owner, text = "Acme" } },
                    new Dictionary<string, object?> { [f.Item.ToString()] = "Ink", [f.Qty.ToString()] = 5 }
                }
            });

            // The process's values: each by its field's code and label, the same text on both databases.
            var values = await ValuesAsync(host, started.InstanceId);
            Assert.Equal(new ValueRow("Title", "Order title", "Text", false, "Çağrı's order"), values["Title"]);
            Assert.Equal("42", values["Count"].Value);
            Assert.Equal("12.50", values["Amount"].Value);
            Assert.Equal("2026-12-02", values["Day"].Value);
            Assert.Equal("true", values["Urgent"].Value);
            Assert.Equal($$"""{"id":"{{owner:D}}","text":"Annual leave"}""", values["Owner"].Value);
            Assert.Equal(new ValueRow("Comment", "Comment", "Text", false, null), values["Comment"]);
            Assert.StartsWith("[{", values["Lines"].Value);
            Assert.Equal(2, JsonDocument.Parse(values["Lines"].Value!).RootElement.GetArrayLength());

            // A table's cells: row by row, by the column's code - a Dropdown column's record as its JSON text, as a top-level one's.
            var cells = (await ReadAsync(host, "SELECT \"TableCode\", \"RowNumber\", \"Code\", \"Label\", \"Value\" FROM \"WorkflowInstanceTableValues\" "
                    + "WHERE \"WorkflowInstanceId\" = @p0", started.InstanceId))
                .Select(r => $"{r[0]} {r[1]} {r[2]} ({r[3]}) = {r[4]}").Order(StringComparer.Ordinal);
            Assert.Equal(new[] { "Lines 1 Item (Item) = Pen", "Lines 1 Qty (Quantity) = 2", $$"""Lines 1 Supplier (Supplier) = {"id":"{{owner:D}}","text":"Acme"}""",
                "Lines 2 Item (Item) = Ink", "Lines 2 Qty (Quantity) = 5" }, cells);

            // The done start's own copy, with its step's name and the process's number.
            var number = await host.NumberOfAsync(started.InstanceId);
            var copy = (await ReadAsync(host, "SELECT \"StepName\", \"RequestNumber\", \"Code\", \"Value\" FROM \"WorkflowStepValues\" "
                    + "WHERE \"WorkflowInstanceId\" = @p0", started.InstanceId))
                .Select(r => $"{r[0]} No. {r[1]}: {r[2]} = {r[3]}").ToList();
            Assert.Contains($"Start No. {number}: Title = Çağrı's order", copy);
            Assert.Contains($"Start No. {number}: Owner = {values["Owner"].Value}", copy);
            Assert.All(copy, r => Assert.StartsWith("Start ", r)); // the Check step is not done: it has no copy yet
        }

        [Theory, ClassData(typeof(Engines))]
        public async Task A_deleted_fields_value_still_shows_marked_deleted(string engine)
        {
            var host = await Hosts.For(engine);
            var (design, f) = await OrderAsync(host);
            var started = await (await host.NewPersonAsync(null)).StartAsync(design, "Send", new() { [f.Title] = "Kept", [f.Note] = "Written before" });

            (await (await host.Admin()).Api.Delete<JsonElement>($"api/PageDesign/Fields/{f.Note}")).Ok();

            var values = await ValuesAsync(host, started.InstanceId);
            Assert.Equal(new ValueRow("Note", "Note", "Text", true, "Written before"), values["Note"]);
            Assert.False(values["Title"].IsDeleted);
        }
    }
}
