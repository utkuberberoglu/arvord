using App.Application.Features.PageDesigner;
using App.Testing;
using App.Tests.Code;
using App.Tests.Code.KindLists;
using App.Tests.Code.Shared;
using System.Net;

namespace App.Tests.Features.PageDesign
{
    /// <summary>
    /// "Edit list…" in the page designer (2026-12-06; owner: a list must change after it is added, as when it was added): what a list
    /// shows is read back from its command, and the command is written again with the columns, order and filter chosen - its row
    /// buttons and the rows' record staying as written. Refused in a sentence, nothing written: a column a row button fills from taken
    /// off, a command changed by hand, a command that is not there. On a host whose designers write code (CodeWritingHosts).
    /// </summary>
    public sealed class ListEditTests(CodeWritingHosts hosts) : IClassFixture<CodeWritingHosts>
    {
        [Theory, ClassData(typeof(Engines))]
        public async Task A_list_is_read_back_and_written_again_with_its_buttons(string engine)
        {
            var host = await hosts.For(engine);
            var lists = await CodedDesigns.KindListsAsync(host);
            var admin = await host.Admin();
            var process = await ProcessDesign.CreateAsync(admin, "Kinds edited");
            (await admin.Api.Post<PageDesignDto>($"api/PageDesign/{process.Id}/Lists",
                new AddListRequest(nameof(AbsenceKind), "kindRows", ["Name", "Days"], null, false, null, null))).Ok();
            var file = Directory.EnumerateFiles(host.ProcessCodeFolder!, "KindRows.cs", SearchOption.AllDirectories).Single();
            (await admin.Api.Post<PageDesignDto>($"api/PageDesign/{process.Id}/Lists/kindRows/Buttons",
                new AddButtonRequest(lists.Card.Id, "Edit", [new ButtonFillRequest("Kind", null, true)]))).Ok();
            (await admin.Api.Post<PageDesignDto>($"api/PageDesign/{process.Id}/Lists/kindRows/Buttons",
                new AddButtonRequest(lists.Card.Id, "Copy", [new ButtonFillRequest("Name", "Name")]))).Ok();
            var buttons = File.ReadAllLines(file).Where(l => l.TrimStart().StartsWith("[RowAction(", StringComparison.Ordinal)).ToList();

            var settings = (await admin.Api.Get<ListSettingsDto>($"api/PageDesign/{process.Id}/Lists/kindRows")).Ok();
            Assert.Equal((nameof(AbsenceKind), (string?)null, false, (string?)null), (settings.Table, settings.OrderBy, settings.Descending, settings.FilterColumn));
            Assert.Equal(["Name", "Days"], settings.Columns);

            // Days off, Note on, newest first by Name: the body only; the buttons and the rows' record stay.
            (await admin.Api.Put<PageDesignDto>($"api/PageDesign/{process.Id}/Lists/kindRows",
                new AddListRequest(null, null, ["Name", "Note"], "Name", true, null, null))).Ok();
            var lines = File.ReadAllLines(file).Select(l => l.Trim()).ToList();
            Assert.Contains(".OrderByDescending(r => r.Name)", lines);
            Assert.Contains(".Select(r => new { r.Id, r.Name, r.Note, AbsenceKind = new Reference(r.Id, r.Name) })", lines);
            Assert.Equal(buttons, File.ReadAllLines(file).Where(l => l.TrimStart().StartsWith("[RowAction(", StringComparison.Ordinal)));
            Assert.Equal(["Name", "Note"], (await admin.Api.Get<ListSettingsDto>($"api/PageDesign/{process.Id}/Lists/kindRows")).Ok().Columns);

            // Refused, nothing written.
            var written = File.ReadAllText(file);
            Assert.Equal(["The button \"Copy\" fills from the column Name: keep it, or take the button out first."],
                (await admin.Api.Put<PageDesignDto>($"api/PageDesign/{process.Id}/Lists/kindRows",
                    new AddListRequest(null, null, ["Note"], null, false, null, null))).Refused(HttpStatusCode.BadRequest));
            Assert.Equal(["Name does not point to a table this list can read."],
                (await admin.Api.Put<PageDesignDto>($"api/PageDesign/{process.Id}/Lists/kindRows",
                    new AddListRequest(null, null, ["Name"], null, false, null, null, [new RelatedColumnRequest("Name", "Name", "NameName")]))).Refused(HttpStatusCode.BadRequest));
            Assert.Equal(["This process's code has no list \"nope\"."],
                (await admin.Api.Get<ListSettingsDto>($"api/PageDesign/{process.Id}/Lists/nope")).Refused(HttpStatusCode.BadRequest));
            Assert.Equal(written, File.ReadAllText(file));
            File.WriteAllText(file, written.Replace(".ToList();", ".Take(5).ToList();"));
            Assert.StartsWith("The code of the list \"kindRows\" was changed by hand (",
                Assert.Single((await admin.Api.Put<PageDesignDto>($"api/PageDesign/{process.Id}/Lists/kindRows",
                    new AddListRequest(null, null, ["Name"], null, false, null, null))).Refused(HttpStatusCode.BadRequest)), StringComparison.Ordinal);
        }
    }
}
