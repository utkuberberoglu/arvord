using App.Application.Features.Designer;
using App.Application.Features.Engine;
using App.Application.Features.PageDesigner;
using App.Application.Features.Pages;
using App.Testing;
using App.Tests.Code;
using App.Tests.Code.Decisions;
using CleanApp.API.Extensions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using System.Net;
using System.Text.RegularExpressions;

namespace App.Tests.Features.PageDesign
{
    /// <summary>
    /// A field written to a column of this process's row in the Post-work of the steps chosen for it (owner's decision 2026-12-01;
    /// FrontEnd/CLAUDE.md "Data panel", docs/processes/writing-to-a-table.md): the page designer writes Saves/&lt;Table&gt;Record.cs
    /// once - Open and Save, the shared part - and in each chosen step's Post-work (Steps/On&lt;Step&gt;Exit.cs) the field's line in
    /// that table's block, above "// bpm:fields &lt;Table&gt;": the block and the step's file the first time, an existing Post-work
    /// extended before its closing "return StepResult.Continue();", never a second [StepExit] for a step. A step taken off loses
    /// the line, and a block left with none goes whole. The binding is the code: the field says where it is written and on which
    /// steps, the table which fields write to it, Go to code lists each line. On a step, a column is written from one field. A
    /// Post-work the designer cannot change safely is refused with the lines to add by hand, nothing written. When a bound field
    /// is deleted, the lines the designer wrote for it go while they are still as it wrote them; a line changed by hand stays and
    /// is named with its file and line. When the designer wrote code for a field and an editor is given, the first chosen step's
    /// Post-work opens in it at the field's line - nothing opens when nothing was written. A ready value (the person who started,
    /// now) is written into a column the same way without any field, from the table (docs "Ready values"); a required column
    /// written later gets its check in a record file written before it; a Dropdown is written only into a column that points to
    /// the table it picks from, its choices leave deleted rows out and are capped, and its read-only value over people is the
    /// person who started. An action's own code written from the Flow designer comes ready to open and set this process's row -
    /// leaving the save to the step's Post-work that saves it (one row per press), else saving it itself - and compiles with the
    /// record file of either shape. A deleted field leaves nothing of the designer's anywhere - its place and style on every page,
    /// a Dropdown's line filling it - and what someone else wrote that names it is named (a grid's column of the same code takes
    /// nothing of it). On a host whose designers write code (CodeWritingHosts); each
    /// test works on steps of its own, the tests share the folder.
    /// </summary>
    public sealed class FieldToTableTests(CodeWritingHosts hosts) : IClassFixture<CodeWritingHosts>
    {
        private static WriteToRequest OnSteps(string table, string column, params Guid[] steps) => new(table, column, null, false, false, [.. steps]);

        private static async Task<PageDesignFieldDto> AddFieldAsync(Person admin, ProcessDesign process, string label, string type) =>
            (await admin.Api.Post<PageDesignDto>($"api/PageDesign/{process.Id}/Fields", new SaveFieldRequest(label, type))).Ok()
                .Fields.Single(f => f.Label == label);

        private static Task<Answer<PageDesignDto>> WriteAsync(Person admin, PageDesignFieldDto field, WriteToRequest request) =>
            admin.Api.Post<PageDesignDto>($"api/PageDesign/Fields/{field.Id}/Write", request);

        // Where Go to code says the field is written ("Write"): each file and line.
        private static async Task<List<FieldCodeDto>> WriteLinesAsync(Person admin, PageDesignFieldDto field) =>
            (await admin.Api.Get<List<FieldCodeDto>>($"api/PageDesign/Fields/{field.Id}/Code")).Ok().Where(c => c.Kind == "Write").ToList();

        private static List<string> Lines(string path) => File.ReadAllLines(path).Select(l => l.Trim()).ToList();

        // The step's Post-work files in the process's folder: those binding [StepExit("<step>")].
        private static List<string> PostWorkFiles(ApiHost host, Guid step) =>
            Directory.EnumerateFiles(host.ProcessCodeFolder!, "*.cs", SearchOption.AllDirectories)
                .Where(f => File.ReadAllText(f).Contains($"[StepExit(\"{step}\")]", StringComparison.OrdinalIgnoreCase)).ToList();

        private static string RecordPath(ApiHost host) =>
            Directory.EnumerateFiles(host.ProcessCodeFolder!, DataCode.RecordFile(nameof(Decision)) + ".cs", SearchOption.AllDirectories).Single();

        [Theory, ClassData(typeof(Engines))]
        public async Task A_field_is_written_in_the_post_work_of_the_steps_chosen_and_a_step_is_added_or_taken_off(string engine)
        {
            var host = await hosts.For(engine);
            var process = await CodedDesigns.DecisionsAsync(host);
            var admin = await host.Admin();
            var (check, review) = (process.Step("Check").TemplateStepId, process.Step("Review").TemplateStepId);
            var days = await AddFieldAsync(admin, process, "Days", FieldDataTypes.Number);

            var page = (await WriteAsync(admin, days, OnSteps(nameof(Decision), "DayCount", check))).Ok();

            var written = Assert.Single(page.Fields.Single(f => f.Id == days.Id).WritesTo);
            Assert.Equal((nameof(Decision), "DayCount"), (written.Table, written.Column));
            Assert.Equal(new[] { check }, written.Steps);
            Assert.Contains("Days", page.ProcessTables.Single(t => t.Name == nameof(Decision)).WrittenBy);
            // The shared part: open this process's row, save it - no field's line in it.
            var record = Lines(RecordPath(host));
            Assert.Contains("public static class DecisionRecord", record);
            Assert.Contains("context.Data.Set<Decision>().Find(context.InstanceId) ?? new Decision { Id = context.InstanceId, RequestId = context.InstanceId });", record);
            Assert.Contains("public static StepResult? Save(IFlowContext context, Decision decision)", record);
            Assert.Contains("if (decision.DayCount == default) return NotSaved(\"Day count must be filled.\");", record);
            Assert.DoesNotContain(DataCode.RecordReminder("DayCount"), record);
            Assert.DoesNotContain(record, l => l.Contains("request.Form", StringComparison.Ordinal));
            // Check's Post-work: its one [StepExit], the block - after an empty line - before its closing return.
            var file = Assert.Single(PostWorkFiles(host, check));
            Assert.EndsWith("OnCheckExit.cs", file, StringComparison.Ordinal);
            var line = DataCode.PostWorkLine(days.Code, FieldDataTypes.Number, typeof(Decision).GetProperty("DayCount")!, "decision");
            Assert.Equal("decision.DayCount = (int?)request.Form.Days ?? decision.DayCount;", line);
            var block = DataCode.PostWorkBlock(nameof(Decision), "decision", [line]).Select(l => l.Trim()).ToList();
            Assert.Equal("// Saves this step's fields to the Decision table (Saves/DecisionRecord.cs).", block[0]);
            var lines = Lines(file);
            var at = lines.IndexOf(block[0]);
            Assert.True(at > 0, "the block is in the Post-work");
            Assert.Equal("", lines[at - 1]);
            Assert.Equal(block, lines.Skip(at).Take(block.Count));
            Assert.Equal("if (DecisionRecord.Save(request.Context, decision) is StepResult notSaved) return notSaved;", lines[at + block.Count - 1]);
            Assert.Equal("return StepResult.Continue();", lines[at + block.Count]);
            Assert.Equal($"{file}", (await WriteLinesAsync(admin, days)).Single().Path);
            Assert.Equal(at + 3, (await WriteLinesAsync(admin, days)).Single().Line);

            // A step added: its own Post-work gets the line; the first keeps its one line.
            page = (await WriteAsync(admin, days, OnSteps(nameof(Decision), "DayCount", check, review))).Ok();

            Assert.Equal(new[] { check, review }.Order(), page.Fields.Single(f => f.Id == days.Id).WritesTo.Single().Steps.Order());
            Assert.Contains(line, Lines(Assert.Single(PostWorkFiles(host, review))));
            Assert.Single(Lines(file), l => l == line);
            Assert.Equal(2, (await WriteLinesAsync(admin, days)).Count);

            // A step taken off: its line goes, and its block - now empty, as the designer wrote it - with it.
            page = (await WriteAsync(admin, days, OnSteps(nameof(Decision), "DayCount", review))).Ok();

            Assert.Equal(new[] { review }, page.Fields.Single(f => f.Id == days.Id).WritesTo.Single().Steps);
            Assert.Empty(page.CodeToFix);
            Assert.DoesNotContain(Lines(file), l => l.Contains("DecisionRecord", StringComparison.Ordinal) || l == DataCode.PostWorkMarker(nameof(Decision)));
            Assert.Contains("return StepResult.Continue();", Lines(file));

            // On a step, a column is written from one field: refused where Days writes it, written where it does not.
            var other = await AddFieldAsync(admin, process, "Other days", FieldDataTypes.Number);
            var refused = (await WriteAsync(admin, other, OnSteps(nameof(Decision), "DayCount", review))).Refused(HttpStatusCode.BadRequest);
            Assert.Contains(refused, m => m.StartsWith("Decision.DayCount is written from \"Days\" on \"Review\" already", StringComparison.Ordinal));
            (await WriteAsync(admin, other, OnSteps(nameof(Decision), "DayCount", check))).Ok();
            // A value the column cannot hold is refused.
            var text = await AddFieldAsync(admin, process, "Days as text", FieldDataTypes.Text);
            Assert.NotEmpty((await WriteAsync(admin, text, OnSteps(nameof(Decision), "Hours", check))).Refused(HttpStatusCode.BadRequest));
        }

        [Theory, ClassData(typeof(Engines))]
        public async Task An_existing_post_work_is_extended_and_one_the_designer_cannot_change_is_refused(string engine)
        {
            var host = await hosts.For(engine);
            var process = await CodedDesigns.DecisionsAsync(host);
            var admin = await host.Admin();
            var archive = process.Step("Archive").TemplateStepId;
            // The developer's Post-work, as the Flow designer's ⚡ Post-work writes it.
            var path = (await admin.Api.Post<ConditionFileDto>($"api/Design/Steps/{archive}/Code/exit")).Ok().Path;
            var skeleton = File.ReadAllLines(path);
            var note = await AddFieldAsync(admin, process, "Archive note", FieldDataTypes.Text);
            var hours = await AddFieldAsync(admin, process, "Archive hours", FieldDataTypes.Number);

            (await WriteAsync(admin, note, OnSteps(nameof(Decision), "Note", archive))).Ok();
            (await WriteAsync(admin, hours, OnSteps(nameof(Decision), "Hours", archive))).Ok();

            // The same file, still its one [StepExit]; what it had is kept, the block - after an empty line - before its closing return.
            Assert.Equal(path, Assert.Single(PostWorkFiles(host, archive)));
            var lines = File.ReadAllLines(path);
            var body = Array.FindIndex(lines, l => l.Contains("// request.Form holds the fields", StringComparison.Ordinal));
            var end = Array.FindIndex(skeleton, l => l.Trim() == "return StepResult.Continue();"); // the skeleton's comments end there
            Assert.True(body >= 0 && body < end);
            Assert.Equal(skeleton[..end], lines[..end]); // up to the skeleton's comments, untouched
            var trimmed = lines.Select(l => l.Trim()).ToList();
            var block = DataCode.PostWorkBlock(nameof(Decision), "decision", [
                $"decision.Note = request.Form.{note.Code};",
                $"decision.Hours = (int?)request.Form.{hours.Code} ?? decision.Hours;"]);
            Assert.Equal("", lines[end]);
            Assert.Equal(block.Select(l => l.Trim()), trimmed.Skip(end + 1).Take(block.Count));
            Assert.Equal("return StepResult.Continue();", trimmed[end + 1 + block.Count]);
            // With the statements' indentation.
            Assert.Equal(lines[body].IndexOf('/'), lines[end + 2].IndexOf('v'));

            // A Post-work that returns before its end would skip a new block: refused with the lines to add, nothing written.
            var early = string.Join("\n", lines).Replace(lines[body], lines[body] + "\n" + new string(' ', lines[body].IndexOf('/'))
                + "if (request.IsRevisit) return StepResult.Continue();", StringComparison.Ordinal);
            File.WriteAllText(path, early);
            var remark = await AddFieldAsync(admin, process, "Remark text", FieldDataTypes.Text);

            var refused = Assert.Single((await WriteAsync(admin, remark, OnSteps(nameof(Remark), "Text", archive))).Refused(HttpStatusCode.BadRequest));

            Assert.Contains("returns before its end", refused, StringComparison.Ordinal);
            Assert.Contains("var remark = RemarkRecord.Open(request.Context);", refused, StringComparison.Ordinal);
            Assert.Contains($"remark.Text = request.Form.{remark.Code};", refused, StringComparison.Ordinal);
            Assert.Equal(early, File.ReadAllText(path));
            Assert.Empty(Directory.EnumerateFiles(host.ProcessCodeFolder!, "RemarkRecord.cs", SearchOption.AllDirectories));
            // A field's line still goes into a block that is there (above its marker): the developer placed the block.
            var more = await AddFieldAsync(admin, process, "Archive days", FieldDataTypes.Number);
            (await WriteAsync(admin, more, OnSteps(nameof(Decision), "DayCount", archive))).Ok();
            var after = Lines(path);
            Assert.Equal(after.IndexOf(DataCode.PostWorkMarker(nameof(Decision))) - 1,
                after.IndexOf($"decision.DayCount = (int?)request.Form.{more.Code} ?? decision.DayCount;"));
        }

        [Theory, ClassData(typeof(Engines))]
        public async Task The_first_chosen_steps_post_work_opens_in_the_editor_when_code_was_written(string engine)
        {
            var host = await hosts.For(engine);
            var process = await CodedDesigns.DecisionsAsync(host);
            var admin = await host.Admin();
            // Two steps of this test's own, after Archive.
            await process.AddPathToNewStepAsync("Archive", "Close", "Filed", Who.Initiator);
            await process.AddActionAsync("Filed", "Keep");
            await process.AddPathToNewStepAsync("Filed", "Keep", "Kept", Who.Initiator);
            var (filed, kept) = (process.Step("Filed").TemplateStepId, process.Step("Kept").TemplateStepId);
            var hours = await AddFieldAsync(admin, process, "Filed hours", FieldDataTypes.Number);
            var before = host.Editors.Opened.Count;
            List<(string Editor, string File, int? Line)> Opened() => host.Editors.Opened.Skip(before).ToList();
            WriteToRequest Hours(params Guid[] steps) => OnSteps(nameof(Decision), "Hours", steps) with { Editor = FakeCodeEditors.Name };

            // Written on two steps: the first one's Post-work opens at the field's line (the other's is named on the screen).
            var page = (await WriteAsync(admin, hours, Hours(filed, kept))).Ok();

            Assert.EndsWith("/Steps/OnFiledExit.cs", page.OpenedCode, StringComparison.Ordinal);
            var line = (await WriteLinesAsync(admin, hours)).Single(l => l.Path.EndsWith("OnFiledExit.cs", StringComparison.Ordinal));
            Assert.Equal((FakeCodeEditors.Name, line.Path, line.Line), Assert.Single(Opened()));
            Assert.Equal($"decision.Hours = (int?)request.Form.{hours.Code} ?? decision.Hours;", Lines(line.Path)[line.Line!.Value - 1]);

            // The same steps again: nothing written, nothing opens.
            page = (await WriteAsync(admin, hours, Hours(filed, kept))).Ok();
            Assert.Null(page.OpenedCode);
            Assert.Single(Opened());

            // A step taken off is a change: the first step still chosen opens.
            page = (await WriteAsync(admin, hours, Hours(kept))).Ok();
            Assert.EndsWith("/Steps/OnKeptExit.cs", page.OpenedCode, StringComparison.Ordinal);
            Assert.Equal(2, Opened().Count);

            // A field added with "Write to a table" (the Add dialog) opens the same way; without an editor nothing opens.
            var added = (await admin.Api.Post<PageDesignDto>($"api/PageDesign/{process.Id}/Inputs", new AddInputRequest("Filed days",
                FieldDataTypes.Number, null, OnSteps(nameof(Decision), "DayCount", filed) with { Editor = FakeCodeEditors.Name }))).Ok();
            Assert.EndsWith("/Steps/OnFiledExit.cs", added.OpenedCode, StringComparison.Ordinal);
            var note = await AddFieldAsync(admin, process, "Filed note", FieldDataTypes.Text);
            Assert.Null((await WriteAsync(admin, note, OnSteps(nameof(Decision), "Note", filed))).Ok().OpenedCode);
            // No step chosen: the field is taken off, nothing opens.
            Assert.Null((await WriteAsync(admin, hours, Hours())).Ok().OpenedCode);
            Assert.Equal(3, Opened().Count);
        }

        [Theory, ClassData(typeof(Engines))]
        public async Task Deleting_a_written_field_takes_out_its_lines_and_names_one_changed_by_hand(string engine)
        {
            var host = await hosts.For(engine);
            var process = await CodedDesigns.DecisionsAsync(host);
            var admin = await host.Admin();
            var start = process.Start.TemplateStepId;
            var remark = await AddFieldAsync(admin, process, "Remark", FieldDataTypes.Text);
            var hours = await AddFieldAsync(admin, process, "Hours", FieldDataTypes.Number);
            (await WriteAsync(admin, remark, OnSteps(nameof(Decision), "Note", start))).Ok();
            (await WriteAsync(admin, hours, OnSteps(nameof(Decision), "Hours", start))).Ok();
            var file = (await WriteLinesAsync(admin, hours)).Single().Path;
            // A column that allows NULL takes the value as it is.
            Assert.Contains($"decision.Note = request.Form.{remark.Code};", Lines(file));
            Assert.DoesNotContain(DataCode.RecordReminder("Hours"), Lines(RecordPath(host)));

            var withoutRemark = (await admin.Api.Delete<PageDesignDto>($"api/PageDesign/Fields/{remark.Id}")).Ok();

            Assert.Empty(withoutRemark.CodeToFix);
            Assert.DoesNotContain(Lines(file), l => l.Contains($"Form.{remark.Code}", StringComparison.Ordinal));
            Assert.Contains($"decision.Hours = (int?)request.Form.{hours.Code} ?? decision.Hours;", Lines(file));
            Assert.DoesNotContain("Remark", withoutRemark.ProcessTables.Single(t => t.Name == nameof(Decision)).WrittenBy);
            Assert.Contains("Hours", withoutRemark.ProcessTables.Single(t => t.Name == nameof(Decision)).WrittenBy);

            // The developer changes the line: it is theirs now - it stays, and the designer names it.
            var written = $"decision.Hours = (int?)request.Form.{hours.Code} ?? decision.Hours;";
            File.WriteAllText(file, File.ReadAllText(file).Replace(written, $"decision.Hours = (int?)request.Form.{hours.Code} ?? 8; // a day's hours by default"));

            var withoutHours = (await admin.Api.Delete<PageDesignDto>($"api/PageDesign/Fields/{hours.Id}")).Ok();

            var after = Lines(file);
            var changed = after.FindIndex(l => l.Contains("?? 8; // a day's hours by default", StringComparison.Ordinal));
            Assert.True(changed >= 0, "a line changed by hand stays");
            Assert.Contains(DataCode.PostWorkMarker(nameof(Decision)), after); // and the block around it
            var left = Assert.Single(withoutHours.CodeToFix);
            Assert.EndsWith($"/Steps/OnStartExit.cs:{changed + 1}", left, StringComparison.Ordinal);
        }

        // ---- Deleting a field: nothing of the designer's left anywhere, the rest named (owner, 2026-12-02) ------------------------

        [Theory, ClassData(typeof(Engines))]
        public async Task Deleting_a_field_takes_its_place_and_style_off_every_page_and_its_fill_out_of_a_dropdown_and_names_what_still_uses_it(string engine)
        {
            var host = await hosts.For(engine);
            var process = await CodedDesigns.DecisionsAsync(host);
            var admin = await host.Admin();
            await process.AddPathToNewStepAsync("Archive", "Close", "Lots", Who.Initiator);
            var lots = process.Step("Lots").TemplateStepId;
            var lot = await AddFieldAsync(admin, process, "Lot", FieldDataTypes.Text);
            var spare = await AddFieldAsync(admin, process, "Lot spare", FieldDataTypes.Text);
            (await WriteAsync(admin, lot, OnSteps(nameof(Decision), nameof(Decision.Note), lots))).Ok();
            // A Dropdown whose choices fill both, and a grid with a column of the same code as Lot.
            var owner = (await admin.Api.Post<PageDesignDto>($"api/PageDesign/{process.Id}/Pickers", new AddPickerRequest("User", "Lot owner",
                ["FirstName", "LastName"], [new PickerFillRequest("Email", lot.Id, null), new PickerFillRequest("Username", spare.Id, null)]))).Ok()
                .Fields.Single(f => f.Label == "Lot owner");
            var grid = await AddFieldAsync(admin, process, "Lot grid", FieldDataTypes.Table);
            var column = (await admin.Api.Post<PageDesignDto>($"api/PageDesign/{process.Id}/Fields", new SaveFieldRequest("Lot", FieldDataTypes.Text, grid.Id))).Ok()
                .Fields.Single(f => f.ParentFieldId == grid.Id);
            Assert.Equal(lot.Code, column.Code);
            var choices = Directory.EnumerateFiles(host.ProcessCodeFolder!, owner.Code + ".cs", SearchOption.AllDirectories).Single();
            var postWork = Assert.Single(PostWorkFiles(host, lots));
            var lotLine = $"decision.Note = request.Form.{lot.Code};";
            // The shared page and Check's own, as the page designer saves them; the author's rule and script name Lot too.
            var folder = Path.GetDirectoryName(Directory.EnumerateFiles(host.ProcessCodeFolder!, "*.cs", SearchOption.AllDirectories)
                .Single(f => File.ReadAllText(f).Contains($"[Process(\"{DecisionsProcess.Id}\")]", StringComparison.OrdinalIgnoreCase)))!;
            string PageFolder(string name, Guid? step)
            {
                var path = Path.Combine(folder, "Pages", name);
                Directory.CreateDirectory(path);
                File.WriteAllText(Path.Combine(path, "page.config.json"), new PageConfig { Process = process.Id, Step = step }.ToJson());
                return path;
            }
            var shared = PageFolder("LotsShared", null);
            var check = PageFolder("LotsCheck", process.Step("Check").TemplateStepId);
            var placed = $"    <bpm-field name=\"{lot.Code}\" data-bpm-id=\"lot1\"></bpm-field>\n";
            File.WriteAllText(Path.Combine(shared, "page.html"), "<section class=\"bpm-section\" data-bpm-section data-columns=\"1\">\n  <div class=\"bpm-grid\">\n"
                + placed + $"    <bpm-field name=\"{spare.Code}\" data-bpm-id=\"spr1\"></bpm-field>\n  </div>\n</section>\n");
            File.WriteAllText(Path.Combine(check, "page.html"), "<section class=\"bpm-section\" data-bpm-section data-columns=\"1\">\n  <div class=\"bpm-grid\">\n"
                + placed.Replace("lot1", "lot2", StringComparison.Ordinal) + "  </div>\n</section>\n");
            var authors = $".bpm-page-root bpm-field[name=\"{lot.Code}\"] {{ outline: 1px solid red; }}\n";
            File.WriteAllText(Path.Combine(shared, "page.css"), authors + "\n/* bpm:designer begin */\n.bpm-page-root [data-bpm-id=\"lot1\"] { color: red; }\n"
                + ".bpm-page-root [data-bpm-id=\"spr1\"] { color: blue; }\n/* bpm:designer end */\n");
            File.WriteAllText(Path.Combine(check, "page.css"), "/* bpm:designer begin */\n.bpm-page-root [data-bpm-id=\"lot2\"] { color: red; }\n/* bpm:designer end */\n");
            File.WriteAllText(Path.Combine(shared, "page.js"), $"export default function (page) {{\n  const lot = page.field(\"{lot.Code}\");\n}}\n");
            // Another process's button starting this one with Lot filled (a Fill the catalog reads by property name).
            var starts = Path.Combine(host.ProcessCodeFolder!, "LotsElsewhere", "Starts.cs");
            Directory.CreateDirectory(Path.GetDirectoryName(starts)!);
            File.WriteAllText(starts, $"[StartButton(typeof({ProcessNames(host).Owner}), \"New decision\", Fill = \"{lot.Code}=Name\")]\n");
            string[] Pages() => [.. new[] { shared, check }.SelectMany(p => new[] { "page.html", "page.css", "page.js" }.Select(f => Path.Combine(p, f)))
                .Where(File.Exists).Select(File.ReadAllText)];
            try
            {
                // The grid's column of the same code: only its own code goes - nothing of the field Lot.
                var page = (await admin.Api.Delete<PageDesignDto>($"api/PageDesign/Fields/{column.Id}")).Ok();
                Assert.Empty(page.CodeToFix);
                Assert.Contains(lotLine, Lines(postWork));
                Assert.Contains($".Fill(f => f.{lot.Code}, r.Email)", Lines(choices));
                var before = Pages();
                Assert.Contains(before, t => t.Contains($"name=\"{lot.Code}\"", StringComparison.Ordinal) && t.Contains("lot2", StringComparison.Ordinal));

                page = (await admin.Api.Delete<PageDesignDto>($"api/PageDesign/Fields/{lot.Id}")).Ok();

                // Every page: its element and its element's rule gone - Check's block whole -, the rest as it was.
                var sharedHtml = File.ReadAllText(Path.Combine(shared, "page.html"));
                Assert.DoesNotContain(PageHtml.Names(sharedHtml), n => n.Equals(lot.Code, StringComparison.OrdinalIgnoreCase));
                Assert.Contains(spare.Code, PageHtml.Names(sharedHtml));
                Assert.Equal("<section class=\"bpm-section\" data-bpm-section data-columns=\"1\">\n  <div class=\"bpm-grid\">\n  </div>\n</section>\n",
                    File.ReadAllText(Path.Combine(check, "page.html")));
                var sharedCss = File.ReadAllText(Path.Combine(shared, "page.css"));
                Assert.DoesNotContain("lot1", sharedCss, StringComparison.Ordinal);
                Assert.Contains("[data-bpm-id=\"spr1\"]", sharedCss, StringComparison.Ordinal);
                Assert.StartsWith(authors, sharedCss, StringComparison.Ordinal);
                Assert.Equal("", File.ReadAllText(Path.Combine(check, "page.css")));
                // Its line in the Post-work and the Dropdown's line filling it, gone; the choices still compile.
                Assert.DoesNotContain(lotLine, Lines(postWork));
                Assert.DoesNotContain(Lines(choices), l => l.Contains($"f.{lot.Code},", StringComparison.Ordinal));
                Assert.Empty(CompileErrors(host, choices));
                // What someone else wrote naming it: named, not changed.
                Assert.Equal(new[] { "LotsElsewhere/Starts.cs:1", $"{Shown(host, shared)}/page.css:1", $"{Shown(host, shared)}/page.js:2" }.Order(),
                    page.CodeToFix.Order());
                Assert.Contains($"page.field(\"{lot.Code}\")", File.ReadAllText(Path.Combine(shared, "page.js")), StringComparison.Ordinal);

                // The last fill of the Dropdown: its ");" moves up, and the choices still compile.
                (await admin.Api.Delete<PageDesignDto>($"api/PageDesign/Fields/{spare.Id}")).Ok();
                Assert.DoesNotContain(".Fill(", File.ReadAllText(choices), StringComparison.Ordinal);
                Assert.Empty(CompileErrors(host, choices));

                // A new field of the same code: no page places it where the old one was, and no rule of the old one styles it.
                var again = await AddFieldAsync(admin, process, "Lot", FieldDataTypes.Text);
                Assert.Equal(lot.Code, again.Code);
                Assert.DoesNotContain(Pages(), t => PageHtml.Names(t).Contains(again.Code, StringComparer.OrdinalIgnoreCase)
                    || t.Contains("lot1", StringComparison.Ordinal) || t.Contains("lot2", StringComparison.Ordinal));
            }
            finally
            {
                Directory.Delete(shared, recursive: true);
                Directory.Delete(check, recursive: true);
                Directory.Delete(Path.GetDirectoryName(starts)!, recursive: true);
            }
        }

        private static string Shown(ApiHost host, string path) => Path.GetRelativePath(host.ProcessCodeFolder!, path).Replace('\\', '/');

        // ---- Ready values, a required column written later, a Dropdown's column (owner's decisions 2026-12-01) --------------------

        private static WriteValueRequest Value(string column, string value, params Guid[] steps) => new(column, value, [.. steps]);

        private static Task<Answer<PageDesignDto>> WriteValueAsync(Person admin, ProcessDesign process, WriteValueRequest request) =>
            admin.Api.Post<PageDesignDto>($"api/PageDesign/{process.Id}/Tables/{nameof(Verdict)}/Values", request);

        // The ready value the Verdict table's row says a column gets (null: none).
        private static ReadyValueWriteDto? Ready(PageDesignDto page, string column) =>
            page.ProcessTables.Single(t => t.Name == nameof(Verdict)).ReadyValues.SingleOrDefault(r => r.Column == column);

        private static string VerdictRecordPath(ApiHost host) =>
            Directory.EnumerateFiles(host.ProcessCodeFolder!, DataCode.RecordFile(nameof(Verdict)) + ".cs", SearchOption.AllDirectories).Single();

        // Four steps of these tests' own after Review, made once per test API: Sign -> Seal -> Stamp -> Pick.
        private static async Task<(Guid Sign, Guid Seal, Guid Stamp, Guid Pick)> VerdictStepsAsync(ProcessDesign process)
        {
            if (!process.Design.Nodes.Any(n => n.Name == "Sign"))
            {
                await process.AddPathToNewStepAsync("Review", "Done", "Sign", Who.Initiator);
                await process.AddActionAsync("Sign", "Keep");
                await process.AddPathToNewStepAsync("Sign", "Keep", "Seal", Who.Initiator);
                await process.AddActionAsync("Seal", "Keep");
                await process.AddPathToNewStepAsync("Seal", "Keep", "Stamp", Who.Initiator);
                await process.AddActionAsync("Stamp", "Keep");
                await process.AddPathToNewStepAsync("Stamp", "Keep", "Pick", Who.Initiator);
            }
            return (process.Step("Sign").TemplateStepId, process.Step("Seal").TemplateStepId, process.Step("Stamp").TemplateStepId,
                process.Step("Pick").TemplateStepId);
        }

        [Theory, ClassData(typeof(Engines))]
        public async Task A_ready_value_is_written_on_the_steps_ticked_and_changed_and_taken_off_as_a_fields_line_is(string engine)
        {
            var host = await hosts.For(engine);
            var process = await CodedDesigns.DecisionsAsync(host);
            var admin = await host.Admin();
            var (sign, seal, _, _) = await VerdictStepsAsync(process);
            var before = host.Editors.Opened.Count;

            // The person who started, into an Id column that points to User, on Sign: the line in Sign's block for Verdict, above its
            // marker, opened in the editor; the record file has the column's check and no reminder for it.
            var page = (await WriteValueAsync(admin, process,
                Value(nameof(Verdict.DecidedById), ReadyValues.Initiator, sign) with { Editor = FakeCodeEditors.Name })).Ok();

            var ready = Ready(page, nameof(Verdict.DecidedById));
            Assert.NotNull(ready);
            Assert.Equal(ReadyValues.Initiator, ready.Value);
            Assert.Equal(new[] { sign }, ready.Steps);
            var place = Assert.Single(ready.Code);
            Assert.Equal("Write", place.Kind);
            Assert.EndsWith("/Steps/OnSignExit.cs", place.File, StringComparison.Ordinal);
            var signLines = Lines(place.Path);
            Assert.Equal("verdict.DecidedById = request.Context.Initiator.Id;", signLines[place.Line!.Value - 1]);
            Assert.Equal(DataCode.PostWorkMarker(nameof(Verdict)), signLines[place.Line.Value]);
            Assert.Equal(place.File, page.OpenedCode);
            Assert.Equal((FakeCodeEditors.Name, place.Path, place.Line), Assert.Single(host.Editors.Opened.Skip(before)));
            var record = Lines(VerdictRecordPath(host));
            Assert.DoesNotContain(DataCode.RecordReminder(nameof(Verdict.DecidedById)), record);
            Assert.Contains("if (verdict.DecidedById == default) return NotSaved(\"Decided by must be filled.\");", record);

            // Now, into a moment column on Sign: one more line of the same block; the column's reminder goes.
            (await WriteValueAsync(admin, process, Value(nameof(Verdict.DecidedAt), ReadyValues.Now, sign))).Ok();
            Assert.Contains("verdict.DecidedAt = request.Context.UtcNow;", Lines(place.Path));
            Assert.DoesNotContain(DataCode.RecordReminder(nameof(Verdict.DecidedAt)), Lines(VerdictRecordPath(host)));

            // A step added gets the line; a step taken off loses it, and the rest of its block stays.
            page = (await WriteValueAsync(admin, process, Value(nameof(Verdict.DecidedById), ReadyValues.Initiator, sign, seal))).Ok();
            Assert.Equal(new[] { sign, seal }.Order(), Ready(page, nameof(Verdict.DecidedById))!.Steps.Order());
            var sealFile = Assert.Single(PostWorkFiles(host, seal));
            Assert.Contains("verdict.DecidedById = request.Context.Initiator.Id;", Lines(sealFile));
            page = (await WriteValueAsync(admin, process, Value(nameof(Verdict.DecidedById), ReadyValues.Initiator, seal))).Ok();
            Assert.Equal(new[] { seal }, Ready(page, nameof(Verdict.DecidedById))!.Steps);
            Assert.DoesNotContain("verdict.DecidedById = request.Context.Initiator.Id;", Lines(place.Path));
            Assert.Contains("verdict.DecidedAt = request.Context.UtcNow;", Lines(place.Path));

            // The same steps again: nothing written, nothing opens.
            Assert.Null((await WriteValueAsync(admin, process,
                Value(nameof(Verdict.DecidedById), ReadyValues.Initiator, seal) with { Editor = FakeCodeEditors.Name })).Ok().OpenedCode);

            // None ticked: taken off - Seal's block, empty as the designer wrote it, goes whole; nothing is left to take off then.
            page = (await WriteValueAsync(admin, process, Value(nameof(Verdict.DecidedById), ReadyValues.Initiator))).Ok();
            Assert.Null(Ready(page, nameof(Verdict.DecidedById)));
            Assert.DoesNotContain(Lines(sealFile), l => l.Contains("VerdictRecord", StringComparison.Ordinal));
            Assert.Contains("return StepResult.Continue();", Lines(sealFile));
            Assert.Contains("Tick the steps whose Post-work writes it.",
                (await WriteValueAsync(admin, process, Value(nameof(Verdict.DecidedById), ReadyValues.Initiator))).Refused(HttpStatusCode.BadRequest));

            // A column the value does not fit is refused, saying why; the person acting is no ready value.
            Assert.Contains("Verdict.Note cannot hold the person who started: choose an Id column that points to User (or to no table).",
                (await WriteValueAsync(admin, process, Value(nameof(Verdict.Note), ReadyValues.Initiator, sign))).Refused(HttpStatusCode.BadRequest));
            Assert.Contains("Verdict.PositionId cannot hold the person who started: choose an Id column that points to User (or to no table).",
                (await WriteValueAsync(admin, process, Value(nameof(Verdict.PositionId), ReadyValues.Initiator, sign))).Refused(HttpStatusCode.BadRequest));
            Assert.Contains("Verdict.DecidedById cannot hold now: choose a date-time column.",
                (await WriteValueAsync(admin, process, Value(nameof(Verdict.DecidedById), ReadyValues.Now, sign))).Refused(HttpStatusCode.BadRequest));
            Assert.Contains("Choose the value: the person who started, or now.",
                (await WriteValueAsync(admin, process, Value(nameof(Verdict.DecidedById), "Actor", sign))).Refused(HttpStatusCode.BadRequest));
            // The data panel offers each column the values it takes.
            var columns = page.DataTables.Single(t => t.IsOwn && t.Name == nameof(Verdict)).Columns;
            Assert.Equal(new[] { ReadyValues.Initiator }, columns.Single(c => c.Name == nameof(Verdict.DecidedById)).ReadyValues);
            Assert.Equal(new[] { ReadyValues.Initiator }, columns.Single(c => c.Name == nameof(Verdict.TicketId)).ReadyValues);
            Assert.Equal(new[] { ReadyValues.Now }, columns.Single(c => c.Name == nameof(Verdict.DecidedAt)).ReadyValues);
            Assert.Empty(columns.Single(c => c.Name == nameof(Verdict.PositionId)).ReadyValues);
            Assert.Empty(columns.Single(c => c.Name == nameof(Verdict.Id)).ReadyValues);

            // An Id column that points to no table takes the person who started; on a step, a column is then written from it alone.
            (await WriteValueAsync(admin, process, Value(nameof(Verdict.TicketId), ReadyValues.Initiator, seal))).Ok();
            var ticket = await AddFieldAsync(admin, process, "Ticket", FieldDataTypes.Reference);
            var taken = (await WriteAsync(admin, ticket, OnSteps(nameof(Verdict), nameof(Verdict.TicketId), seal))).Refused(HttpStatusCode.BadRequest);
            Assert.Contains(taken, m => m.StartsWith("Verdict.TicketId gets the person who started on \"Seal\" already", StringComparison.Ordinal));
        }

        [Theory, ClassData(typeof(Engines))]
        public async Task A_required_column_written_later_gets_its_check_in_the_record_file_written_before(string engine)
        {
            var host = await hosts.For(engine);
            var process = await CodedDesigns.DecisionsAsync(host);
            var admin = await host.Admin();
            var (_, _, stamp, _) = await VerdictStepsAsync(process);
            var note = await AddFieldAsync(admin, process, "Verdict note", FieldDataTypes.Text);
            (await WriteAsync(admin, note, OnSteps(nameof(Verdict), nameof(Verdict.Note), stamp))).Ok();
            // The record file as it was before DecidedById was a column of the table: neither its check nor its reminder.
            var path = VerdictRecordPath(host);
            File.WriteAllLines(path, File.ReadAllLines(path).Where(l => !l.Contains(nameof(Verdict.DecidedById), StringComparison.Ordinal)));
            var without = Lines(path);
            var check = "if (verdict.DecidedById == default) return NotSaved(\"Decided by must be filled.\");";

            (await WriteValueAsync(admin, process, Value(nameof(Verdict.DecidedById), ReadyValues.Initiator, stamp))).Ok();

            // Its check is back, on a line of its own just above the line that adds a new row; nothing else in the file changed.
            var expected = without.ToList();
            expected.Insert(expected.IndexOf("rows.Add(verdict);"), check);
            Assert.Equal(expected, Lines(path));
            // Written on another step too: Save has its check, nothing is added twice.
            var (sign, _, _, _) = await VerdictStepsAsync(process);
            (await WriteValueAsync(admin, process, Value(nameof(Verdict.DecidedById), ReadyValues.Initiator, stamp, sign))).Ok();
            Assert.Single(Lines(path), l => l == check);
            // Taken off again, so the other tests' steps stay as they were.
            (await WriteValueAsync(admin, process, Value(nameof(Verdict.DecidedById), ReadyValues.Initiator))).Ok();
        }

        [Theory, ClassData(typeof(Engines))]
        public async Task A_dropdown_is_written_only_into_a_column_that_points_to_the_table_it_picks_from(string engine)
        {
            var host = await hosts.For(engine);
            var process = await CodedDesigns.DecisionsAsync(host);
            var admin = await host.Admin();
            var (sign, _, _, pick) = await VerdictStepsAsync(process);
            Task<Answer<PageDesignDto>> PickerAsync(string column) => admin.Api.Post<PageDesignDto>($"api/PageDesign/{process.Id}/Pickers",
                new AddPickerRequest("User", "Decider", ["FirstName", "LastName"], null, OnSteps(nameof(Verdict), column, pick)));

            // A column that points to another table, or to none, is refused saying which - before the field is made.
            Assert.Contains("Verdict.PositionId points to Position, but this Dropdown picks from User: choose a column that points to User.",
                (await PickerAsync(nameof(Verdict.PositionId))).Refused(HttpStatusCode.BadRequest));
            Assert.Contains("Verdict.TicketId points to no table, and this Dropdown picks from User: choose a column that points to User.",
                (await PickerAsync(nameof(Verdict.TicketId))).Refused(HttpStatusCode.BadRequest));
            Assert.DoesNotContain((await admin.Api.Get<PageDesignDto>($"api/PageDesign/{process.Id}")).Ok().Fields, f => f.Label == "Decider");

            // The column that points to User: written; the field says the table it picks from (read from its choices' code).
            var page = (await PickerAsync(nameof(Verdict.DecidedById))).Ok();
            var decider = page.Fields.Single(f => f.Label == "Decider");
            Assert.Equal("User", decider.PicksFrom);
            var written = Assert.Single(decider.WritesTo);
            Assert.Equal((nameof(Verdict), nameof(Verdict.DecidedById)), (written.Table, written.Column));
            // Right click → Write to a table…: another table's column is refused the same way.
            Assert.Contains("Verdict.PositionId points to Position, but this Dropdown picks from User: choose a column that points to User.",
                (await WriteAsync(admin, decider, OnSteps(nameof(Verdict), nameof(Verdict.PositionId), sign))).Refused(HttpStatusCode.BadRequest));

            // Its choices: the people not deleted, the first ones that match what is typed; read-only and empty, it is the person who
            // started - never the first one by name.
            var choices = File.ReadAllText(Directory.EnumerateFiles(host.ProcessCodeFolder!, decider.Code + ".cs", SearchOption.AllDirectories).Single());
            Assert.Contains("return request.Context.Query<User>()", choices, StringComparison.Ordinal);
            Assert.Contains(".Where(r => !r.IsDeleted)", choices, StringComparison.Ordinal);
            Assert.Contains($".Take({DataCode.ChoicesShown}) // the first {DataCode.ChoicesShown} that match what is typed", choices, StringComparison.Ordinal);
            Assert.Contains("var person = request.Context.Initiator;", choices, StringComparison.Ordinal);
            Assert.Contains("return new Reference(person.Id, person.Name);", choices, StringComparison.Ordinal);
            Assert.DoesNotContain("FirstOrDefault", choices, StringComparison.Ordinal);

            // A text box cannot write an Id: said in one sentence, naming what gives one (2026-12-02: a person piece too).
            var text = await AddFieldAsync(admin, process, "Decider text", FieldDataTypes.Text);
            Assert.Contains("Verdict.TicketId holds an Id: to write an Id, use a Dropdown (a person: Started by or Acting person).",
                (await WriteAsync(admin, text, OnSteps(nameof(Verdict), nameof(Verdict.TicketId), sign))).Refused(HttpStatusCode.BadRequest));
        }

        // ---- The person pieces: Started by and Acting person (docs choices-and-values.md "Who started and who acts") ------------

        // Two steps of the person pieces' test after Review, made once per test API: Hand over -> Take over.
        private static async Task<(Guid HandOver, Guid TakeOver)> PieceStepsAsync(ProcessDesign process)
        {
            if (!process.Design.Nodes.Any(n => n.Name == "Hand over"))
            {
                await process.AddPathToNewStepAsync("Review", "Done", "Hand over", Who.Initiator);
                await process.AddActionAsync("Hand over", "Keep");
                await process.AddPathToNewStepAsync("Hand over", "Keep", "Take over", Who.Initiator);
            }
            return (process.Step("Hand over").TemplateStepId, process.Step("Take over").TemplateStepId);
        }

        [Theory, ClassData(typeof(Engines))]
        public async Task A_person_piece_is_a_read_only_field_of_who_started_or_who_acts_written_only_into_a_column_that_points_to_user(string engine)
        {
            var host = await hosts.For(engine);
            var process = await CodedDesigns.DecisionsAsync(host);
            var admin = await host.Admin();
            var (hand, take) = await PieceStepsAsync(process);
            Task<Answer<PageDesignDto>> AddAsync(string label, string who, WriteToRequest? write = null) =>
                admin.Api.Post<PageDesignDto>($"api/PageDesign/{process.Id}/Inputs", new AddInputRequest(label, FieldDataTypes.Reference,
                    new ReadFromRequest(null, DataCatalog.People.Itself, null, null, false, who), write));
            List<string> CodeOf(PageDesignFieldDto field) =>
                Lines(Directory.EnumerateFiles(host.ProcessCodeFolder!, field.Code + ".cs", SearchOption.AllDirectories).Single());

            // Started by, written into the column that points to User on Hand over: a Reference field read-only on every step whose
            // value - who started - is its Fields/<Code>.cs; read back from that code as a person piece, which picks from User.
            var page = (await AddAsync("Started by", DataCatalog.People.Initiator, OnSteps(nameof(Verdict), nameof(Verdict.DecidedById), hand))).Ok();

            var started = page.Fields.Single(f => f.Label == "Started by");
            Assert.Equal((FieldDataTypes.Reference, DataCatalog.People.Initiator, "User"), (started.DataType, started.Person, started.PicksFrom));
            Assert.Equal(page.Steps.Count, page.Modes.Count(m => m.FieldId == started.Id && m.Mode == FieldModes.ReadOnly));
            var code = CodeOf(started);
            Assert.Contains($"[FieldDefault(\"{started.Id}\")] // the field's Id: \"Started by\"", code);
            Assert.Equal("return new Reference(person.Id, person.Name);", code[code.IndexOf("var person = request.Context.Initiator;") + 1]);
            var written = Assert.Single(started.WritesTo);
            Assert.Equal((nameof(Verdict), nameof(Verdict.DecidedById), hand), (written.Table, written.Column, Assert.Single(written.Steps)));
            Assert.Contains($"verdict.DecidedById = request.Form.{started.Code}?.Id ?? verdict.DecidedById;", Lines(Assert.Single(PostWorkFiles(host, hand))));

            // Acting person: who acts, written again on every step; right click → Write to a table… takes only a column that points
            // to User, on a step where no other field writes it.
            page = (await AddAsync("Acting person", DataCatalog.People.Actor)).Ok();

            var acting = page.Fields.Single(f => f.Label == "Acting person");
            Assert.Equal((DataCatalog.People.Actor, "User"), (acting.Person, acting.PicksFrom));
            Assert.Empty(acting.WritesTo);
            code = CodeOf(acting);
            Assert.Contains($"[FieldDefault(\"{acting.Id}\", Refresh = true)] // the field's Id: \"Acting person\"", code);
            Assert.Contains(code, l => l.StartsWith("var person = request.Context.Organization.FindPerson(request.Context.Actor.Id);", StringComparison.Ordinal));
            Assert.Contains("Verdict.PositionId points to Position, but this field holds a person: choose a column that points to User.",
                (await WriteAsync(admin, acting, OnSteps(nameof(Verdict), nameof(Verdict.PositionId), take))).Refused(HttpStatusCode.BadRequest));
            Assert.Contains("Verdict.TicketId points to no table, and this field holds a person: choose a column that points to User.",
                (await WriteAsync(admin, acting, OnSteps(nameof(Verdict), nameof(Verdict.TicketId), take))).Refused(HttpStatusCode.BadRequest));
            Assert.Contains((await WriteAsync(admin, acting, OnSteps(nameof(Verdict), nameof(Verdict.DecidedById), hand))).Refused(HttpStatusCode.BadRequest),
                m => m.StartsWith("Verdict.DecidedById is written from \"Started by\" on \"Hand over\" already", StringComparison.Ordinal));
            page = (await WriteAsync(admin, acting, OnSteps(nameof(Verdict), nameof(Verdict.DecidedById), take))).Ok();
            Assert.Equal(new[] { take }, page.Fields.Single(f => f.Id == acting.Id).WritesTo.Single().Steps);
            Assert.Contains($"verdict.DecidedById = request.Form.{acting.Code}?.Id ?? verdict.DecidedById;", Lines(Assert.Single(PostWorkFiles(host, take))));

            // A Reference is made here only as a person piece: the manager of who started is one of a list.
            Assert.NotEmpty((await AddAsync("Manager", DataCatalog.People.InitiatorManager)).Refused(HttpStatusCode.BadRequest));
        }

        // ---- A record file of the first shape brought to the plain one (docs "Files written before the code was made plain") -------

        [Theory, ClassData(typeof(Engines))]
        public async Task A_first_shape_record_and_its_block_are_brought_to_the_plain_shape_by_a_save_that_changes_nothing_compiling_all_the_way(string engine)
        {
            var host = await hosts.For(engine);
            var process = await CodedDesigns.DecisionsAsync(host);
            var admin = await host.Admin();
            await process.AddPathToNewStepAsync("Archive", "Close", "Absent", Who.Initiator);
            var absent = process.Step("Absent").TemplateStepId;
            var table = nameof(TimeOff);
            // Three fields written on Absent, as a developer's leave has them; the table's KindId and EmployeeId are required and
            // nothing writes them.
            var first = await AddFieldAsync(admin, process, "Time off first day", FieldDataTypes.Date);
            var last = await AddFieldAsync(admin, process, "Time off last day", FieldDataTypes.Date);
            var days = await AddFieldAsync(admin, process, "Time off days", FieldDataTypes.Decimal);
            (await WriteAsync(admin, first, OnSteps(table, nameof(TimeOff.FirstDay), absent))).Ok();
            (await WriteAsync(admin, last, OnSteps(table, nameof(TimeOff.LastDay), absent))).Ok();
            (await WriteAsync(admin, days, OnSteps(table, nameof(TimeOff.Days), absent))).Ok();
            var file = Assert.Single(PostWorkFiles(host, absent));
            var record = TimeOffRecordPath(host);
            var (space, owner, form) = ProcessNames(host);
            // The code as the designer first wrote it (2026-12-01): the record file's Save answering the sentence - with a check of
            // the developer's own -, the block without its comment, its open line with one, its two save lines. It compiles.
            ToFirstShape(file, table, "timeOff");
            File.WriteAllText(record, Rules.RecordCodeTests.FirstShapeRecord(space, table, [
                "if (timeOff.FirstDay == default) return \"First day must be filled.\";",
                "if (timeOff.LastDay == default) return \"Last day must be filled.\";",
                DataCode.RecordReminder(nameof(TimeOff.KindId)),
                "if (timeOff.KindId == default) return \"Kind must be filled.\";",
                "if (timeOff.Days > 60) return \"At most 60 days.\"; // mine"]));
            Assert.Contains("if (TimeOffRecord.Save(request.Context, timeOff) is string timeOffProblem)", Lines(file));
            // An action's own code that takes Save's answer as a sentence, as a developer may have written it for the first shape.
            var action = Path.Combine(Path.GetDirectoryName(record)!, "OnAbsentHand.cs");
            File.WriteAllText(action, $$"""
                using App.Sdk;

                namespace {{space}}
                {
                    public sealed partial class {{owner}}
                    {
                        public ActionResult OnAbsentHand(ActionRequest<{{form}}> request)
                        {
                            var timeOff = TimeOffRecord.Open(request.Context);
                            if (TimeOffRecord.Save(request.Context, timeOff) is string problem) return ActionResult.Reject(problem);
                            return ActionResult.Continue();
                        }
                    }
                }

                """);
            Assert.Empty(CompileErrors(host, file, record, action));
            var before = (File.ReadAllText(file), File.ReadAllText(record), File.ReadAllText(action));
            var same = OnSteps(table, nameof(TimeOff.FirstDay), absent) with { Editor = FakeCodeEditors.Name };

            // Right click → Write to a table… → saved as it is, while the action's line cannot follow the plain shape: nothing
            // changes, the line is named with what to write there, and the code still compiles.
            var refused = Assert.Single((await WriteAsync(admin, first, same)).Refused(HttpStatusCode.BadRequest));

            Assert.StartsWith("Nothing was changed", refused, StringComparison.Ordinal);
            Assert.Contains($"{Path.GetRelativePath(host.ProcessCodeFolder!, action).Replace('\\', '/')}:10", refused, StringComparison.Ordinal);
            Assert.Contains("if (TimeOffRecord.Save(request.Context, timeOff) is StepResult notSaved) return notSaved;", refused, StringComparison.Ordinal);
            Assert.Equal(before, (File.ReadAllText(file), File.ReadAllText(record), File.ReadAllText(action)));

            // The line written as the sentence says, saved as it is again: the record file is brought to the plain shape in place
            // (the developer's check kept, through NotSaved), the block too (its comment, the plain open line, the one save line),
            // every field still written there, the Post-work opened - and it all compiles.
            File.WriteAllText(action, before.Item3.Replace("is string problem) return ActionResult.Reject(problem);",
                "is StepResult notSaved) return ActionResult.Reject(notSaved.Message!);", StringComparison.Ordinal));
            var page = (await WriteAsync(admin, first, same)).Ok();

            var written = Lines(record);
            Assert.Contains("public static StepResult? Save(IFlowContext context, TimeOff timeOff)", written);
            Assert.Contains("if (timeOff.FirstDay == default) return NotSaved(\"First day must be filled.\");", written);
            Assert.Contains("if (timeOff.Days > 60) return NotSaved(\"At most 60 days.\"); // mine", written);
            Assert.Contains(DataCode.RecordReminder(nameof(TimeOff.KindId)), written);
            Assert.Contains(DataCode.NotSavedMember[1], written);
            Assert.Contains(DataCode.SaveSummary[1], written);
            Assert.DoesNotContain(written, l => l.Contains(DataCode.FirstSaveSummaryWords, StringComparison.Ordinal));
            var block = DataCode.PostWorkBlock(table, "timeOff", [
                $"timeOff.FirstDay = request.Form.{first.Code} ?? timeOff.FirstDay;",
                $"timeOff.LastDay = request.Form.{last.Code} ?? timeOff.LastDay;",
                $"timeOff.Days = request.Form.{days.Code} ?? timeOff.Days;"]);
            void BlockIsPlain()
            {
                var lines = Lines(file);
                var at = lines.IndexOf(block[0]);
                Assert.True(at > 0, "the block has its comment again");
                Assert.Equal("", lines[at - 1]);
                Assert.Equal(block, lines.Skip(at).Take(block.Count));
                Assert.Equal("return StepResult.Continue();", lines[at + block.Count]);
                Assert.DoesNotContain(lines, l => l.Contains("timeOffProblem", StringComparison.Ordinal));
            }
            BlockIsPlain();
            foreach (var field in new[] { first, last, days })
                Assert.Equal(new[] { absent }, page.Fields.Single(f => f.Id == field.Id).WritesTo.Single().Steps);
            Assert.EndsWith("/Steps/OnAbsentExit.cs", page.OpenedCode, StringComparison.Ordinal);
            Assert.Empty(CompileErrors(host, file, record, action));
            // Saved as it is again: nothing left to do, nothing opens.
            Assert.Null((await WriteAsync(admin, first, same)).Ok().OpenedCode);

            // The way of 2026-12-01 still works: a record file deleted is written new by the save as it is - a reminder above the check
            // of each required column nothing writes - and the first shape's block follows it.
            ToFirstShape(file, table, "timeOff");
            File.Delete(record);
            (await WriteAsync(admin, first, same)).Ok();

            var made = Lines(TimeOffRecordPath(host));
            Assert.Contains("public static StepResult? Save(IFlowContext context, TimeOff timeOff)", made);
            foreach (var column in new[] { nameof(TimeOff.KindId), nameof(TimeOff.EmployeeId) })
                Assert.Equal(made.IndexOf(DataCode.RecordReminder(column)) + 1, made.FindIndex(l => l.StartsWith($"if (timeOff.{column} == default)", StringComparison.Ordinal)));
            BlockIsPlain();
            Assert.Empty(CompileErrors(host, file, TimeOffRecordPath(host), action));
        }

        // ---- An action's own code from the Flow designer, ready to write this process's row (docs actions.md) -------------------

        [Theory, ClassData(typeof(Engines))]
        public async Task An_actions_code_comes_ready_to_write_this_processs_row_and_compiles_in_either_shape(string engine)
        {
            var host = await hosts.For(engine);
            var process = await CodedDesigns.DecisionsAsync(host);
            var admin = await host.Admin();
            await process.AddPathToNewStepAsync("Archive", "Close", "Settle", Who.Initiator);
            await process.AddActionAsync("Settle", "Settled");
            var days = await AddFieldAsync(admin, process, "Settled days", FieldDataTypes.Number);
            (await WriteAsync(admin, days, OnSteps(nameof(Decision), nameof(Decision.DayCount), process.Step("Settle").TemplateStepId))).Ok();
            var action = process.Action("Settle", "Settled").ActionId;

            // The action tab's ⚡ (or "Code…", or the panel's Code → Add): ready to open and set this process's Decision row, which
            // Settle's Post-work saves after it (one row per press, 2026-12-02) - the code says so instead of saving it.
            var written = (await admin.Api.Post<ConditionFileDto>($"api/Design/Actions/{action}/Code")).Ok();

            Assert.EndsWith("OnSettleSettled.cs", written.Path, StringComparison.Ordinal);
            var lines = Lines(written.Path);
            var open = lines.IndexOf(DataCode.OpenLine(nameof(Decision), "decision"));
            Assert.True(open > 0, "the row is opened");
            Assert.Equal(new[] { "// Set its columns here.", "", DataCode.PostWorkSaves(nameof(Decision), "Steps/OnSettleExit.cs") }, lines.Skip(open + 1).Take(3));
            Assert.DoesNotContain(lines, l => l.Contains("DecisionRecord.Save", StringComparison.Ordinal));
            Assert.Empty(CompileErrors(host, RecordPath(host), written.Path));

            // On a step whose Post-work does not save the row, for a record file of the first shape (its Save answers the sentence),
            // the code saves it itself, taking the sentence, and compiles with it.
            var (space, owner, form) = ProcessNames(host);
            var folder = Directory.CreateTempSubdirectory("arvord-action-code-").FullName;
            try
            {
                var record = Path.Combine(folder, DataCode.RecordFile(nameof(Decision)) + ".cs");
                File.WriteAllText(record, Rules.RecordCodeTests.FirstShapeRecord(space, nameof(Decision), ["if (decision.DayCount == default) return \"Day count must be filled.\";"]));
                var code = Path.Combine(folder, "OnSettleSettled.cs");
                File.WriteAllText(code, FlowCode.Action(new ProcessClassNames(space, owner, form, "OnSettleSettled"), action, "Settle", "Settled",
                    new FlowCode.ActionRow(nameof(Decision), SavesASentence: true, FlagColumn: null)));

                Assert.Contains(DataCode.ActionSaveLine(nameof(Decision), "decision", savesASentence: true), Lines(code));
                Assert.Empty(CompileErrors(host, record, code));
            }
            finally
            {
                Directory.Delete(folder, recursive: true);
            }
        }

        // The process class the designer wrote into the folder for the Decisions design: its namespace, its name, its form class's.
        private static (string Space, string Owner, string Form) ProcessNames(ApiHost host)
        {
            var text = Directory.EnumerateFiles(host.ProcessCodeFolder!, "*.cs", SearchOption.AllDirectories).Select(File.ReadAllText)
                .Single(t => t.Contains($"[Process(\"{DecisionsProcess.Id}\")]", StringComparison.OrdinalIgnoreCase));
            var declared = Regex.Match(text, @"class\s+(\w+)\s*:\s*ProcessDefinition<\s*(\w+)\s*>");
            return (Regex.Match(text, @"namespace\s+([\w.]+)").Groups[1].Value, declared.Groups[1].Value, declared.Groups[2].Value);
        }

        private static string TimeOffRecordPath(ApiHost host) =>
            Directory.EnumerateFiles(host.ProcessCodeFolder!, DataCode.RecordFile(nameof(TimeOff)) + ".cs", SearchOption.AllDirectories).Single();

        // A table's block in a Post-work brought back to the first shape the designer wrote (2026-12-01, before the block was made
        // plain): no comment and no empty line above it, the open line with its comment, the two save lines.
        private static void ToFirstShape(string path, string table, string row)
        {
            var lines = File.ReadAllLines(path).ToList();
            var at = lines.FindIndex(l => l.Trim() == DataCode.PostWorkComment(table));
            var indent = lines[at][..(lines[at].Length - lines[at].TrimStart().Length)];
            lines.RemoveAt(at);
            if (lines[at - 1].Trim().Length == 0)
                lines.RemoveAt(--at);
            Assert.Equal(DataCode.OpenLine(table, row), lines[at].Trim());
            lines[at] = indent + DataCode.FirstOpenLine(table, row);
            var save = lines.FindIndex(l => l.Trim() == DataCode.SaveLines(table, row).Single());
            lines.RemoveAt(save);
            lines.InsertRange(save, DataCode.SaveLines(table, row, savesASentence: true).Select(l => indent + l));
            File.WriteAllLines(path, lines);
        }

        // The errors of compiling these files with the process folder's process class and form class (the Decisions design's, which
        // the designer wrote), on App.Sdk and the tests' own models, as a development machine's API compiles process code.
        private static List<string> CompileErrors(ApiHost host, params string[] files)
        {
            var own = Directory.EnumerateFiles(host.ProcessCodeFolder!, "*.cs", SearchOption.AllDirectories)
                .Where(f => File.ReadAllText(f) is var text && (text.Contains($"[Process(\"{DecisionsProcess.Id}\")]", StringComparison.OrdinalIgnoreCase)
                    || text.Contains("// bpm:form-fields begin", StringComparison.Ordinal)));
            var trees = own.Concat(files)
                .Select(f => CSharpSyntaxTree.ParseText(File.ReadAllText(f), path: f))
                .Append(CSharpSyntaxTree.ParseText("global using global::System; global using global::System.Collections.Generic; global using global::System.Linq; "
                    + $"global using {typeof(TimeOff).Namespace};"));
            var references = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!).Split(Path.PathSeparator)
                .Where(p => !Path.GetFileNameWithoutExtension(p).Equals("App.Processes", StringComparison.OrdinalIgnoreCase))
                .Append(typeof(App.Sdk.StepResult).Assembly.Location)
                .Append(typeof(TimeOff).Assembly.Location)
                .DistinctBy(p => Path.GetFileName(p), StringComparer.OrdinalIgnoreCase)
                .Select(p => (MetadataReference)MetadataReference.CreateFromFile(p));
            var compilation = CSharpCompilation.Create("Written", trees, references,
                new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: NullableContextOptions.Enable));
            return compilation.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error).Select(d => d.ToString()).ToList();
        }
    }
}
