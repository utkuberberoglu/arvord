using App.Application.Features.Designer;
using App.Application.Features.Engine;
using App.Application.Features.PageDesigner;
using App.Testing;
using System.Net;

namespace App.Tests.Features.PageDesign
{
    /// <summary>
    /// A grid's Dropdown column made in the page designer (2026-12-04; FrontEnd/CLAUDE.md "Data panel", docs/processes/
    /// form-and-fields.md "Grid columns"): added to a grid that has columns already, from a table and the columns its records are
    /// shown by - a Reference column that says the table it picks from, the form's row class holding it with its Id, its choices
    /// written once in Fields/&lt;Grid&gt;&lt;Column&gt;.cs bound to the column, without a read-only value. It fills no other field
    /// and is not written to a table. Deleted, its choices file goes with it. On a host whose designers write code.
    /// </summary>
    public sealed class GridDropdownTests(CodeWritingHosts hosts) : IClassFixture<CodeWritingHosts>
    {
        [Theory, ClassData(typeof(Engines))]
        public async Task A_grid_gets_a_dropdown_column_with_its_choices_and_loses_them_with_it(string engine)
        {
            var host = await hosts.For(engine);
            var admin = await host.Admin();
            var process = await (await ProcessDesign.CreateAsync(admin, "Grid dropdowns")).AddActionAsync("Start", "Send");
            // A grid as the Add list makes it, with a column already.
            var grid = (await admin.Api.Post<PageDesignDto>($"api/PageDesign/{process.Id}/Inputs", new AddInputRequest("Lines", FieldDataTypes.Table, null))).Ok()
                .Fields.Single(f => f.Label == "Lines");
            (await admin.Api.Post<PageDesignDto>($"api/PageDesign/{process.Id}/Fields", new SaveFieldRequest("Item", FieldDataTypes.Text, grid.Id))).Ok();
            Task<Answer<PageDesignDto>> ColumnAsync(AddPickerRequest request) => admin.Api.Post<PageDesignDto>($"api/PageDesign/Fields/{grid.Id}/Pickers", request);

            // A fill (or a write) is refused before anything is made.
            Assert.Contains("A grid's Dropdown column fills no other field and is not written to a table (yet).",
                (await ColumnAsync(new AddPickerRequest("User", "Buyer", ["FirstName", "LastName"], [new PickerFillRequest("Email", null, "Mail")])))
                    .Refused(HttpStatusCode.BadRequest));

            var page = (await ColumnAsync(new AddPickerRequest("User", "Buyer", ["FirstName", "LastName"], null))).Ok();

            var buyer = Assert.Single(page.Fields, f => f.Label == "Buyer");
            Assert.Equal((grid.Id, FieldDataTypes.Reference, "User"), (buyer.ParentFieldId, buyer.DataType, buyer.PicksFrom));
            Assert.Equal(new[] { "Item", "Buyer" }, page.Fields.Where(f => f.ParentFieldId == grid.Id).OrderBy(f => f.SortOrder).Select(f => f.Label));
            var folder = Path.GetDirectoryName(Directory.EnumerateFiles(host.ProcessCodeFolder!, "*.cs", SearchOption.AllDirectories)
                .Single(f => File.ReadAllText(f).Contains($"[Process(\"{process.Id}\")]", StringComparison.OrdinalIgnoreCase)))!;
            var choices = Path.Combine(folder, ProcessCodeFolders.Fields, ProcessCodeNames.Column(grid.Code, buyer.Code) + ".cs");
            var code = File.ReadAllText(choices);
            Assert.Contains($"[Lookup(\"{buyer.Id}\")] // the column's Id: \"Buyer\" in \"Lines\"", code, StringComparison.Ordinal);
            Assert.Contains($"{grid.Code}{buyer.Code}Choices(", code, StringComparison.Ordinal);
            Assert.DoesNotContain("FieldDefault", code, StringComparison.Ordinal);
            var formFile = Directory.EnumerateFiles(folder, "*FormData.cs").Single();
            Assert.Contains($"public Reference? {buyer.Code} {{ get; set; }}", File.ReadAllText(formFile), StringComparison.Ordinal);
            Assert.Contains($"public Guid? {buyer.Code}Id => {buyer.Code}?.Id;", File.ReadAllText(formFile), StringComparison.Ordinal);

            // Deleted: its choices go with it, and the row class loses it.
            page = (await admin.Api.Delete<PageDesignDto>($"api/PageDesign/Fields/{buyer.Id}")).Ok();

            Assert.False(File.Exists(choices));
            Assert.DoesNotContain(buyer.Code, File.ReadAllText(formFile), StringComparison.Ordinal);
            Assert.Empty(page.CodeToFix);
        }
    }
}
