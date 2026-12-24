using App.Application.Features.Designer;
using App.Application.Features.Engine;
using App.Application.Features.PageDesigner;
using App.Testing;
using App.Tests.Code;
using App.Tests.Code.Decisions;
using System.Net;
using System.Text.RegularExpressions;

namespace App.Tests.Features.PageDesign
{
    /// <summary>
    /// A grid's rows written to one of the process's tables (SDK 1.18; right click a grid → Write to a table…; FrontEnd/CLAUDE.md
    /// "Data panel", docs/processes/writing-to-a-table.md "A grid's rows"): each grid column into a table column that fits it, on
    /// the steps ticked - Saves/&lt;Table&gt;Rows.cs once, the grid's loop in each step's Post-work, [RowId] on the grid's row class.
    /// The binding is the code: the grid says where its rows go and on which steps, each column its table column, the table which
    /// grids write it, Go to code lists a column's lines. A step added gets the loop, one taken off loses it, a column no longer
    /// written its line; an action's ready code sets every row and leaves the saving to the step's Post-work; "Edit table…"'s rename
    /// follows into the loop and the rows file; a deleted column takes its lines, a deleted grid its loops, and what still names
    /// it is named. Refused in a sentence: a table that does not hold whose rows these are, a column that does not fit, a second
    /// grid into one table, a field into a table taking a grid's rows, a grid into a table holding this process's one row. On a
    /// host whose designers write code (CodeWritingHosts).
    /// </summary>
    public sealed class GridToTableTests(CodeWritingHosts hosts) : IClassFixture<CodeWritingHosts>
    {
        private static async Task<PageDesignFieldDto> AddFieldAsync(Person admin, ProcessDesign process, string label, string type, Guid? grid = null) =>
            (await admin.Api.Post<PageDesignDto>($"api/PageDesign/{process.Id}/Fields", new SaveFieldRequest(label, type, grid))).Ok()
                .Fields.Single(f => f.Label == label && f.ParentFieldId == grid);

        private static Task<Answer<PageDesignDto>> WriteGridAsync(Person admin, PageDesignFieldDto grid, WriteGridRequest request) =>
            admin.Api.Post<PageDesignDto>($"api/PageDesign/Fields/{grid.Id}/Rows", request);

        private static List<string> Lines(string path) => File.ReadAllLines(path).Select(l => l.Trim()).ToList();

        private static List<string> PostWorkFiles(ApiHost host, Guid step) =>
            Directory.EnumerateFiles(host.ProcessCodeFolder!, "*.cs", SearchOption.AllDirectories)
                .Where(f => File.ReadAllText(f).Contains($"[StepExit(\"{step}\")]", StringComparison.OrdinalIgnoreCase)).ToList();

        private static string SavesFile(ApiHost host, string name) =>
            Directory.EnumerateFiles(host.ProcessCodeFolder!, name + ".cs", SearchOption.AllDirectories).Single();

        [Theory, ClassData(typeof(Engines))]
        public async Task A_grids_rows_are_written_on_the_steps_ticked_and_follow_the_steps_the_columns_and_the_table(string engine)
        {
            var host = await hosts.For(engine);
            var process = await CodedDesigns.DecisionsAsync(host);
            var admin = await host.Admin();
            await process.AddPathToNewStepAsync("Archive", "Close", "Pack", Who.Initiator);
            await process.AddActionAsync("Pack", "Packed");
            await process.AddPathToNewStepAsync("Pack", "Packed", "Ship", Who.Initiator);
            await process.AddActionAsync("Ship", "Shipped");
            var (pack, ship) = (process.Step("Pack").TemplateStepId, process.Step("Ship").TemplateStepId);
            var grid = await AddFieldAsync(admin, process, "Lines", FieldDataTypes.Table);
            var item = await AddFieldAsync(admin, process, "Item", FieldDataTypes.Text, grid.Id);
            var qty = await AddFieldAsync(admin, process, "Qty", FieldDataTypes.Number, grid.Id);
            var remark = await AddFieldAsync(admin, process, "Remark", FieldDataTypes.Text, grid.Id);
            WriteGridRequest Request(string? remarkInto, params Guid[] steps) =>
                new(nameof(DecisionLine), [new(item.Id, nameof(DecisionLine.Item)), new(qty.Id, nameof(DecisionLine.Quantity)), new(remark.Id, remarkInto)], [.. steps]);

            var page = (await WriteGridAsync(admin, grid, Request(nameof(DecisionLine.Note), pack))).Ok();

            // Read back from the code: the grid's rows into the table's rows (its Id), each column into its table column.
            var rows = Assert.Single(page.Fields.Single(f => f.Id == grid.Id).WritesTo);
            Assert.Equal((nameof(DecisionLine), "Id"), (rows.Table, rows.Column));
            Assert.Equal(new[] { pack }, rows.Steps);
            var cell = Assert.Single(page.Fields.Single(f => f.Id == item.Id).WritesTo);
            Assert.Equal((nameof(DecisionLine), nameof(DecisionLine.Item)), (cell.Table, cell.Column));
            Assert.Equal(new[] { pack }, cell.Steps);
            Assert.Contains("Lines", page.ProcessTables.Single(t => t.Name == nameof(DecisionLine)).WrittenBy);
            // The shared part, the grid's row Id, Pack's loop.
            var rowsFile = Lines(SavesFile(host, DataCode.RowsFile(nameof(DecisionLine))));
            Assert.Contains("public static class DecisionLineRows", rowsFile);
            Assert.Contains("if (string.IsNullOrEmpty(decisionLine.Item)) return NotSaved(number, \"Item must be filled.\");", rowsFile);
            Assert.Contains("[RowId]", Lines(Directory.EnumerateFiles(host.ProcessCodeFolder!, "*FormData.cs", SearchOption.AllDirectories)
                .Single(f => File.ReadAllText(f).Contains(grid.Id.ToString(), StringComparison.OrdinalIgnoreCase))));
            var packed = Lines(Assert.Single(PostWorkFiles(host, pack)));
            Assert.Contains(DataCode.ForeachLine("row", grid.Code), packed);
            Assert.Contains($"decisionLine.Item = row.{item.Code} ?? decisionLine.Item;", packed);
            Assert.Contains($"decisionLine.Quantity = (int?)row.{qty.Code};", packed);
            Assert.Contains($"decisionLine.Note = row.{remark.Code};", packed);
            Assert.Contains(DataCode.RemoveGoneLine(nameof(DecisionLine), grid.Code, "row"), packed);
            var goTo = (await admin.Api.Get<List<FieldCodeDto>>($"api/PageDesign/Fields/{item.Id}/Code")).Ok();
            Assert.Contains(goTo, c => c.Kind == "Write" && c.Path == PostWorkFiles(host, pack).Single());

            // A step added gets the loop; a step taken off loses it; a column no longer written loses its line, the loop stays.
            page = (await WriteGridAsync(admin, grid, Request(nameof(DecisionLine.Note), pack, ship))).Ok();
            Assert.Equal(new[] { pack, ship }.Order(), page.Fields.Single(f => f.Id == grid.Id).WritesTo.Single().Steps.Order());
            page = (await WriteGridAsync(admin, grid, Request(null, ship))).Ok();
            Assert.Equal(new[] { ship }, page.Fields.Single(f => f.Id == grid.Id).WritesTo.Single().Steps);
            Assert.DoesNotContain(Lines(PostWorkFiles(host, pack).Single()), l => l.Contains("DecisionLineRows", StringComparison.Ordinal));
            Assert.Empty(page.Fields.Single(f => f.Id == remark.Id).WritesTo);
            var shipFile = PostWorkFiles(host, ship).Single();
            Assert.DoesNotContain($"decisionLine.Note = row.{remark.Code};", Lines(shipFile));
            Assert.Contains($"decisionLine.Item = row.{item.Code} ?? decisionLine.Item;", Lines(shipFile));

            // An action's ready code on Ship: the same on every row, the saving left to Ship's Post-work.
            var action = (await admin.Api.Post<ConditionFileDto>($"api/Design/Actions/{process.Action("Ship", "Shipped").ActionId}/Code")).Ok().Path;
            var actionLines = Lines(action);
            Assert.Contains($"foreach (var row in request.Form.{grid.Code} ?? [])", actionLines);
            Assert.Contains("var decisionLine = DecisionLineRows.Open(request.Context, row.RowId);", actionLines);
            Assert.Contains(DataCode.PostWorkSavesRows(nameof(DecisionLine), "Steps/" + Path.GetFileName(shipFile)), actionLines);
            Assert.DoesNotContain(actionLines, l => l.Contains("DecisionLineRows.Save", StringComparison.Ordinal));

            // "Edit table…": Item renamed - the loop's line and the rows file's check follow.
            await DecisionLineClassAsync(host, admin, process);
            var columns = (await admin.Api.Get<PageDesignDto>($"api/PageDesign/{process.Id}")).Ok().DataTables.Single(t => t.IsOwn && t.Name == nameof(DecisionLine)).Columns
                .Where(c => c.Name != "Id")
                .Select(c => new EditColumnRequest(c.Name, c.Name == nameof(DecisionLine.Item) ? "Article" : c.Name, DialogType(c), c.IsRequired, c.Length, c.References))
                .ToList();
            (await admin.Api.Post<PageDesignDto>($"api/PageDesign/{process.Id}/Tables/{nameof(DecisionLine)}/Edit", new EditTableRequest(columns))).Ok();
            Assert.Contains($"decisionLine.Article = row.{item.Code} ?? decisionLine.Article;", Lines(shipFile));
            Assert.Contains("if (string.IsNullOrEmpty(decisionLine.Article)) return NotSaved(number, \"Article must be filled.\");",
                Lines(SavesFile(host, DataCode.RowsFile(nameof(DecisionLine)))));

            // A column deleted takes its line; the grid deleted takes its loop, and the action's code naming it is named.
            (await admin.Api.Delete<PageDesignDto>($"api/PageDesign/Fields/{qty.Id}")).Ok();
            Assert.DoesNotContain(Lines(shipFile), l => l.Contains($"row.{qty.Code}", StringComparison.Ordinal));
            Assert.Contains($"decisionLine.Article = row.{item.Code} ?? decisionLine.Article;", Lines(shipFile));
            page = (await admin.Api.Delete<PageDesignDto>($"api/PageDesign/Fields/{grid.Id}")).Ok();
            Assert.DoesNotContain(Lines(shipFile), l => l.Contains("DecisionLineRows", StringComparison.Ordinal) || l.Contains("bpm:fields", StringComparison.Ordinal));
            Assert.Contains("return StepResult.Continue();", Lines(shipFile));
            Assert.Contains(page.CodeToFix, l => l.StartsWith(Path.GetRelativePath(host.ProcessCodeFolder!, action).Replace('\\', '/') + ":", StringComparison.Ordinal));
        }

        [Theory, ClassData(typeof(Engines))]
        public async Task What_cannot_be_written_is_refused_in_a_sentence(string engine)
        {
            var host = await hosts.For(engine);
            var process = await CodedDesigns.DecisionsAsync(host);
            var admin = await host.Admin();
            var check = process.Step("Check").TemplateStepId;
            var parts = await AddFieldAsync(admin, process, "Parts", FieldDataTypes.Table);
            var count = await AddFieldAsync(admin, process, "Count", FieldDataTypes.Number, parts.Id);
            var text = await AddFieldAsync(admin, process, "Text", FieldDataTypes.Text, parts.Id);

            // A table that does not hold whose rows these are: what to add.
            var noProcess = Assert.Single((await WriteGridAsync(admin, parts, new(nameof(Remark), [new(text.Id, nameof(Remark.Text))], [check])))
                .Refused(HttpStatusCode.BadRequest));
            Assert.StartsWith("Remark has no column that holds its process.", noProcess, StringComparison.Ordinal);
            // A column that cannot hold the cell.
            var misfit = Assert.Single((await WriteGridAsync(admin, parts, new(nameof(DecisionPart), [new(text.Id, nameof(DecisionPart.Quantity))], [check])))
                .Refused(HttpStatusCode.BadRequest));
            Assert.Equal("\"Text\": DecisionPart.Quantity cannot hold this value.", misfit);

            (await WriteGridAsync(admin, parts, new(nameof(DecisionPart), [new(count.Id, nameof(DecisionPart.Quantity)), new(text.Id, nameof(DecisionPart.Note))], [check]))).Ok();

            // A second grid into the same table.
            var pieces = await AddFieldAsync(admin, process, "Pieces", FieldDataTypes.Table);
            var piece = await AddFieldAsync(admin, process, "Piece", FieldDataTypes.Text, pieces.Id);
            var second = Assert.Single((await WriteGridAsync(admin, pieces, new(nameof(DecisionPart), [new(piece.Id, nameof(DecisionPart.Note))], [check])))
                .Refused(HttpStatusCode.BadRequest));
            Assert.Equal("DecisionPart takes the rows of the grid \"Parts\" already: a table takes one grid's rows.", second);
            // A field into a table that takes a grid's rows.
            var note = (await admin.Api.Post<PageDesignDto>($"api/PageDesign/{process.Id}/Fields", new SaveFieldRequest("Part note", FieldDataTypes.Text))).Ok()
                .Fields.Single(f => f.Label == "Part note");
            var field = Assert.Single((await admin.Api.Post<PageDesignDto>($"api/PageDesign/Fields/{note.Id}/Write",
                new WriteToRequest(nameof(DecisionPart), nameof(DecisionPart.Note), null, false, false, [check]))).Refused(HttpStatusCode.BadRequest));
            Assert.StartsWith("DecisionPart takes the rows of the grid \"Parts\"", field, StringComparison.Ordinal);
            // A grid into a table that holds this process's one row.
            var days = (await admin.Api.Post<PageDesignDto>($"api/PageDesign/{process.Id}/Fields", new SaveFieldRequest("Part days", FieldDataTypes.Number))).Ok()
                .Fields.Single(f => f.Label == "Part days");
            (await admin.Api.Post<PageDesignDto>($"api/PageDesign/Fields/{days.Id}/Write",
                new WriteToRequest(nameof(Decision), nameof(Decision.DayCount), null, false, false, [check]))).Ok();
            var single = Assert.Single((await WriteGridAsync(admin, pieces, new(nameof(Decision), [new(piece.Id, nameof(Decision.Note))], [check])))
                .Refused(HttpStatusCode.BadRequest));
            Assert.StartsWith("Decision holds other rows of this process already (", single, StringComparison.Ordinal);
        }

        // The DecisionLine table's class in the process's folder, as its code compiled (Code/Decisions.cs) - "Edit table…" changes it there.
        private static async Task DecisionLineClassAsync(ApiHost host, Person admin, ProcessDesign process)
        {
            await admin.Api.Post<object>($"api/PageDesign/{process.Id}/Code/Open", new OpenCodeRequest(FakeCodeEditors.Name, ProcessCodeKinds.Process, null));
            var processFile = Directory.EnumerateFiles(host.ProcessCodeFolder!, "*.cs", SearchOption.AllDirectories)
                .Single(f => File.ReadAllText(f).Contains($"[Process(\"{DecisionsProcess.Id}\")]", StringComparison.OrdinalIgnoreCase));
            var space = Regex.Match(File.ReadAllText(processFile), @"namespace\s+([\w.]+)").Groups[1].Value;
            var model = Path.Combine(Path.GetDirectoryName(processFile)!, "Models", "DecisionLine.cs");
            Directory.CreateDirectory(Path.GetDirectoryName(model)!);
            File.WriteAllText(model, $$"""
                using App.Sdk;

                namespace {{space}}
                {
                    [DataModel("3f8a2c61-7d4e-4b9a-8e1c-5a6b7c8d9e0f")]
                    public sealed class DecisionLine
                    {
                        public Guid Id { get; set; }
                        [References(typeof(App.Sdk.Tables.WorkflowInstance))] public Guid RequestId { get; set; }
                        [MaxLength(100)] public string Item { get; set; } = "";
                        public int? Quantity { get; set; }
                        [MaxLength(200)] public string? Note { get; set; }
                    }
                }

                """);
        }

        private static string? DialogType(DataColumnDto column) => column.Type.TrimEnd('?') switch
        {
            "String" => "Text",
            "Int32" => "Number",
            "Decimal" => "Decimal",
            "DateTime" => "Date",
            "Boolean" => "YesNo",
            "Guid" => "Reference",
            _ => null
        };
    }
}
