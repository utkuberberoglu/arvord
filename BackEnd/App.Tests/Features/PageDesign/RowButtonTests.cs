using App.Application.Features.Pages;
using App.Application.Features.ProcessStart;
using App.Testing;
using App.Tests.Code;
using App.Tests.Code.KindLists;
using App.Tests.Code.Kinds;
using System.Text.Json;

namespace App.Tests.Features.PageDesign
{
    /// <summary>
    /// A list's row button and a page's start button as the page designer writes them (2026-12-05; "Add a row button…" / "Add a start
    /// button…" - the tests' process code Code/KindLists.cs on the shared AbsenceKind table): the list page gives the buttons only to
    /// whoever may start the process they start, and the row button followed - its fill from the row as the page builds it - opens that
    /// process's start form with its Dropdown on the row's record and the record's fields filled by the Dropdown.
    /// </summary>
    public sealed class RowButtonTests
    {
        [Theory, ClassData(typeof(Engines))]
        public async Task A_row_button_shows_to_whoever_may_start_its_process_and_opens_its_form_on_the_rows_record(string engine)
        {
            var host = await Hosts.For(engine);
            await CodedDesigns.KindsAsync(host); // its "add" command puts a record into the table
            var lists = await CodedDesigns.KindListsAsync(host);
            var someone = await host.NewPersonAsync(null);
            var name = $"Card {Guid.NewGuid():N}"[..30];
            var id = (await someone.Api.Post<Guid>($"api/Processes/{KindEditProcess.Id}/Commands/add",
                new PageCallRequest(null, new() { ["name"] = JsonSerializer.SerializeToElement(name) }))).Ok();

            // The buttons, for the person who may start Kind card; nobody else's.
            var form = (await lists.Starter.Api.Get<StartFormDto>($"api/Processes/{lists.List.Id}/StartForm")).Ok();
            var button = Assert.Single(form.RowActions["kindList"]);
            Assert.Equal(("Edit", lists.Card.Id), (button.Label, button.ProcessId));
            var fill = Assert.Single(button.Fills);
            Assert.Equal((Guid.Parse(KindCardProcess.KindId), (Guid?)null, "AbsenceKind"), (fill.FieldId, fill.ColumnId, fill.From));
            Assert.Equal(("New kind card", lists.Card.Id), (Assert.Single(form.StartButtons).Label, form.StartButtons[0].ProcessId));
            var other = (await someone.Api.Get<StartFormDto>($"api/Processes/{lists.List.Id}/StartForm")).Ok();
            Assert.False(other.RowActions.ContainsKey("kindList"));
            Assert.Empty(other.StartButtons);

            // Followed from the record's row - the row's property the fill names goes into the field, as the page builds the address -:
            // Kind card's start form opens with Kind on the record and its Name and Days, which the Dropdown fills.
            var rows = (await lists.Starter.Api.Post<JsonElement>($"api/Processes/{lists.List.Id}/Commands/kindList", new PageCallRequest(null, null))).Ok();
            var row = rows.EnumerateArray().Single(r => r.GetProperty("id").GetGuid() == id);
            var record = row.GetProperty("absenceKind");
            Assert.Equal((id, name), (record.GetProperty("id").GetGuid(), record.GetProperty("text").GetString()));
            var values = JsonSerializer.Serialize(new Dictionary<string, JsonElement> { [KindCardProcess.KindId] = record });
            var opened = (await lists.Starter.Api.Get<StartFormDto>($"api/Processes/{lists.Card.Id}/StartForm?fill={Uri.EscapeDataString(values)}")).Ok();
            JsonElement Value(string field) => Assert.IsType<JsonElement>(Assert.Single(opened.Fields, f => f.FieldId == Guid.Parse(field)).Value);
            Assert.Equal(id, Value(KindCardProcess.KindId).GetProperty("id").GetGuid());
            Assert.Equal(name, Value(KindCardProcess.NameId).GetString());
            Assert.Equal(5, Value(KindCardProcess.DaysId).GetInt64());
        }
    }
}
