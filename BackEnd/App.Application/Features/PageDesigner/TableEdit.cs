using App.Application.Texts;
using App.Application.Features.Designer;
using App.Application.Features.Processes;
using App.Domain.Entities;
using App.Sdk;
using System.Net;
using System.Reflection;
using System.Text.RegularExpressions;
using Annotations = System.ComponentModel.DataAnnotations.Schema;

namespace App.Application.Features.PageDesigner
{
    /// <summary>
    /// The Data panel's "Edit table…" (owner's request 2026-12-02: "we would do every operation from there; then a migration is
    /// not needed either"; docs/processes/data-tables.md "Edit table"): one dialog adds, renames, changes and removes the columns of
    /// one of this process's own tables. Saving changes the class (Models/&lt;Table&gt;.cs) and writes the migration that does the
    /// same to the table on every database - a file pair the process's migrations run once (TableEditSql): here as soon as the
    /// code compiles, on a test or live server at its next start, so the code and every database agree and nothing is left for
    /// the developer. The lines the designer wrote that use a changed column follow it (the steps' Post-work, Saves/ - in the other
    /// processes that use the table too, 2026-12-06); every
    /// other line naming a renamed or removed column is named before anything is written. Only what is safe is done: a type
    /// changes only from Number to Decimal, a column becomes required only when every row has a value, a text gets shorter
    /// only when no value is longer, a reference points elsewhere only when it holds no Id; a value that would be lost is said
    /// first and confirmed (EditTableRequest.Confirmed).
    /// </summary>
    public partial class PageDesignerService
    {
        public async Task<ServiceResult<TableEditDto>> CheckTableEditAsync(Guid templateId, string table, EditTableRequest request)
        {
            var (plan, error, status) = await PlanTableEditAsync(templateId, table, request);
            return plan is null
                ? ServiceResult<TableEditDto>.Fail(error!, status)
                : ServiceResult<TableEditDto>.Success(new TableEditDto { Changes = plan.Sentences, Confirm = plan.Confirm, CodeToChange = plan.Uses, Files = plan.Files });
        }

        public async Task<ServiceResult<PageDesignDto>> EditTableAsync(Guid templateId, Guid? stepId, string table, EditTableRequest request)
        {
            var (plan, error, status) = await PlanTableEditAsync(templateId, table, request);
            if (plan is null)
                return Fail(error!, status);
            if (plan.Sentences.Count == 0)
                return Fail(Text.Of("pageDesigner.nothingChanges"));
            if (plan.Confirm.Count > 0 && !request.Confirmed)
                return Fail(string.Join(" ", plan.Confirm) + " " + Text.Of("pageDesigner.confirmToGoOn"));
            // The class, the designer's lines and the migration in one write (the class first: a compile in between finds the
            // migration with its class, never before it), then the Post-work lines of a removed column and a new required check.
            var written = processCode.EditTableCode(plan.Design, plan.Code, write: true);
            if (written.Error is string writeError)
                return Fail(writeError);
            var name = plan.Model.Type.Name;
            if (plan.PostWork.Count > 0 && processCode.WritePostWork(plan.Design, plan.PostWork).Error is string postWorkError)
                return Fail(Text.Of("pageDesigner.writtenNotPostWork", new { table = name, error = postWorkError }));
            // A grid's rows file (SDK 1.18) gets its checks as a record file does, naming the grid row.
            var gridRows = processCode.SaveFiles(plan.Design).Any(f => f.Name == DataCode.RowsFile(name))
                && processCode.SaveFiles(plan.Design).All(f => f.Name != DataCode.RecordFile(name));
            foreach (var (column, type) in plan.NewChecks)
                if ((gridRows
                        ? processCode.AddRowsCheck(plan.Design, name, column, (row, number) => DataCode.RequiredCheck(column, type, row, number: number)!)
                        : processCode.AddRecordCheck(plan.Design, name, column, (row, sentence) => DataCode.RequiredCheck(column, type, row, sentence)!)).Error is string checkError)
                    return Fail(Text.Of("pageDesigner.writtenNotCheck", new { table = name, column, file = $"Saves/{(gridRows ? DataCode.RowsFile(name) : DataCode.RecordFile(name))}.cs", error = checkError }));
            // The other processes that use the table (2026-12-06): their Post-work lines of a removed column, their record files' new checks.
            foreach (var other in plan.Others)
            {
                if (other.PostWork.Count > 0 && processCode.WritePostWork(other.Design, other.PostWork).Error is string otherError)
                    return Fail(Text.Of("pageDesigner.writtenNotOtherPostWork", new { table = name, process = other.Design.Name, error = otherError }));
                foreach (var (column, type) in other.NewChecks)
                    if (processCode.AddRecordCheck(other.Design, name, column, (row, sentence) => DataCode.RequiredCheck(column, type, row, sentence)!).Error is string otherCheck)
                        return Fail(Text.Of("pageDesigner.writtenNotOtherCheck", new { table = name, column, file = $"Saves/{DataCode.RecordFile(name)}.cs", process = other.Design.Name, error = otherCheck }));
            }
            var answer = await BuildAsync(templateId, stepId);
            if (answer.Issuccess)
                answer.Data.CodeToFix = written.Uses.ToList();
            return answer;
        }

        // What one "Edit table…" does, worked out before anything is written: the sentences, what is lost (Confirm), the other
        // lines that use a renamed or removed column (Uses), the files written, the code's change, the Post-work lines a removed
        // column takes out and the record file's new checks (a column made required).
        private sealed record TableEditPlan(TemplateWorkflow Design, DataModelInfo Model, List<string> Sentences, List<string> Confirm, List<string> Uses,
            List<string> Files, TableCodeEdit Code, List<PostWorkChange> PostWork, List<(string Column, Type Type)> NewChecks, List<OtherLines> Others);

        private async Task<(TableEditPlan? Plan, string? Error, HttpStatusCode Status)> PlanTableEditAsync(Guid templateId, string table, EditTableRequest request)
        {
            static (TableEditPlan?, string?, HttpStatusCode) No(string why, HttpStatusCode status = HttpStatusCode.BadRequest) => (null, why, status);
            if (!processCode.Enabled)
                return No(Text.Of("designer.devOnlyTables"), HttpStatusCode.NotFound);
            var design = await templateRepository.GetDesignAsync(templateId);
            if (design is null || design.Isdeleted)
                return No(Text.Of("common.processNotFound"), HttpStatusCode.NotFound);
            var own = TablesOf(design).FirstOrDefault(t => t.Name.Equals(table, StringComparison.OrdinalIgnoreCase));
            if (own is null)
                return No(TableFor(templateId, table) is { IsOwn: false } notOwn
                    ? notOwn.Process is string process ? Text.Of("pageDesigner.otherProcessTable", new { table = notOwn.Name, process })
                        : notOwn.IsShared ? Text.Of("pageDesigner.sharedTable", new { table = notOwn.Name })
                        : Text.Of("pageDesigner.productTableNotEdited", new { table = notOwn.Name })
                    : Text.Of("pageDesigner.notThisProcessTable", new { table }));
            // The code must be running as it is written: the table is changed from what it compiled.
            if (codeState.ErrorsFor(templateId) is { Count: > 0 } errors)
                return No(Text.Of("pageDesigner.codeNotCompiling", new { error = errors[0] }));
            if (codeState.PendingFor(templateId).Count > 0)
                return No(Text.Of("pageDesigner.codeCompiling"));
            if (own.Path is null)
                return No(Text.Of("pageDesigner.classNotInFolder", new { table = own.Name }));
            if (CompiledOf(templateId)?.DataModels.FirstOrDefault(m => m.Type.Name == own.Name) is not { } model)
                return No(Text.Of("pageDesigner.tableNotRunning", new { table = own.Name }));

            var name = model.Type.Name;
            var others = OtherTables(templateId);
            var tables = TablesOf(design).Select(t => t.Name).ToList();
            var columns = model.Schema;
            var requested = request.Columns ?? [];
            var kept = requested.Where(c => c.Was is not null).ToList();
            // Every column the table has, once, as it is now (a dialog opened before the class changed is out of date).
            if (kept.Count != columns.Count || columns.Any(c => kept.Count(k => k.Was == c.Name) != 1))
                return No(Text.Of("pageDesigner.tableChanged", new { table = name }));
            var facts = await dataStore.FactsAsync(model, columns.Select(c => c.Name).ToList());
            var rows = facts?.Rows ?? 0;
            int Filled(string column) => facts?.Of(column).Filled ?? 0;

            var removed = kept.Where(k => k.Remove).Select(k => k.Was!).ToHashSet();
            var staying = columns.Select(c => c.Name).Where(c => !removed.Contains(c)).ToList();
            var final = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var changes = new List<TableColumnChange>();
            var properties = new List<ModelPropertyEdit>();
            var sentences = new List<string>();
            var confirm = new List<string>();
            foreach (var row in kept)
            {
                var column = columns.First(c => c.Name == row.Was);
                var before = ColumnShape.Of(column);
                var reference = model.References.FirstOrDefault(r => r.Property.Name == column.Name);
                var filled = Filled(column.Name);
                if (row.Remove)
                {
                    if (RemoveProblem(model, column.Name, reference) is string problem)
                        return No(problem);
                    changes.Add(new TableColumnChange(column.Name, before, Remove: true));
                    properties.Add(new ModelPropertyEdit(column.Name, Remove: true));
                    sentences.Add(Text.Of("pageDesigner.columnRemoved", new { column = column.Name }));
                    if (filled > 0)
                        confirm.Add(filled == 1
                            ? Text.Of("pageDesigner.removeDeletesOne", new { column = column.Name })
                            : Text.Of("pageDesigner.removeDeletesMany", new { column = column.Name, count = filled }));
                    continue;
                }

                // Its name.
                var newName = Pascal(row.Name);
                if (!CodeNames.IsIdentifier(newName) || newName.Equals("Id", StringComparison.OrdinalIgnoreCase) || newName == name)
                    return No(Text.Of("pageDesigner.columnNameRule", new { name = row.Name }));
                var renamed = newName == column.Name ? null : newName;
                if (renamed is not null)
                {
                    if (renamed.Equals(column.Name, StringComparison.OrdinalIgnoreCase))
                        return No(Text.Of("pageDesigner.renameCapitals", new { column = column.Name }));
                    if (staying.FirstOrDefault(c => c != column.Name && c.Equals(renamed, StringComparison.OrdinalIgnoreCase)) is string taken)
                        return No(Text.Of("pageDesigner.renameTaken", new { column = column.Name, name = renamed, table = name, taken }));
                    if (reference is { } found && (found.Navigation is not null || found.Inverse is not null) && FoundByName(found)
                        && renamed != found.Navigation?.Name + "Id" && renamed != found.Target.Name + "Id")
                        return No(Text.Of("pageDesigner.foundByName", new { column = column.Name, key = KeyOf(found), target = found.Target.Name }));
                }
                if (!final.Add(newName))
                    return No(Text.Of("pageDesigner.twoColumnsNamed", new { name = newName }));

                // Its type: only from Number to Decimal (every whole number fits).
                var typeNow = TableCode.TypeOf(before.Type);
                var type = before.Type;
                if (row.Type is not null && row.Type != typeNow)
                {
                    if (typeNow == "Number" && row.Type == "Decimal")
                        type = typeof(decimal);
                    else
                        return No(Text.Of("pageDesigner.typeChangeOnly", new { column = column.Name }));
                }

                // Required: only when every row has a value.
                var nullable = row.Required is bool required ? !required : before.IsNullable;
                if (before.IsNullable && !nullable && rows - filled > 0)
                    return No(rows - filled == 1
                        ? Text.Of("pageDesigner.emptyRowsOne", new { column = column.Name })
                        : Text.Of("pageDesigner.emptyRowsMany", new { column = column.Name, count = rows - filled }));

                // A text's length: shorter only when no value is longer; no limit only without an index.
                var length = before.Length;
                if (before.Type == typeof(string))
                {
                    length = row.Length;
                    if (length is int n && n is < 1 or > 4000)
                        return No(Text.Of("pageDesigner.lengthRange", new { column = column.Name }));
                    if (length != before.Length)
                    {
                        if (length is int shorter && (before.Length is null || shorter < before.Length) && facts?.Of(column.Name).Longest is int longest && longest > shorter)
                            return No(Text.Of("pageDesigner.longestValue", new { column = column.Name, longest, length = shorter }));
                        if (length is null && model.Indexes.Any(i => i.Columns.Contains(column.Name)))
                            return No(Text.Of("pageDesigner.hasIndex", new { column = column.Name }));
                    }
                }

                // What a reference points to: never a navigation's or a list's key here; another table only while it holds no Id.
                var target = reference?.Target.Name;
                var pointsElsewhere = before.Type == typeof(Guid) && !string.Equals(row.References, target, StringComparison.Ordinal);
                if (pointsElsewhere)
                {
                    if (reference is { } key && (key.Navigation is not null || key.Inverse is not null))
                        return No(Text.Of("pageDesigner.isKeyOf", new { column = column.Name, key = KeyOf(key) }));
                    if (row.References is string to && !(to == name || tables.Contains(to) || others.TryGetValue(to, out var other) && other.HasId))
                        return No(Text.Of("pageDesigner.chooseColumnTarget", new { column = column.Name }));
                    if (target is not null && row.References is not null && filled > 0)
                        return No(filled == 1
                            ? Text.Of("pageDesigner.holdsIdsOne", new { column = column.Name, target, to = row.References })
                            : Text.Of("pageDesigner.holdsIdsMany", new { column = column.Name, count = filled, target, to = row.References }));
                }

                var after = before with { Type = type, IsNullable = nullable, Length = type == typeof(string) ? length : null };
                var shaped = after != before;
                if (renamed is null && !shaped && !pointsElsewhere)
                    continue;
                changes.Add(new TableColumnChange(column.Name, before, RenameTo: renamed, After: shaped ? after : null, DropReference: pointsElsewhere && target is not null));
                properties.Add(new ModelPropertyEdit(column.Name, NewName: renamed, ElementType: type != before.Type ? "decimal" : null,
                    Nullable: nullable != before.IsNullable ? nullable : null, SetsLength: length != before.Length, Length: length,
                    SetsReferences: pointsElsewhere, References: row.References is string points ? ReferenceType(points, others) : null));
                if (renamed is not null)
                    sentences.Add(Text.Of("pageDesigner.columnRenamed", new { column = column.Name, name = renamed }));
                if (type != before.Type)
                    sentences.Add(Text.Of("pageDesigner.columnBecomesDecimal", new { column = newName }));
                if (length != before.Length)
                    sentences.Add(length is int most
                        ? Text.Of("pageDesigner.columnAtMost", new { column = newName, max = most, was = Limit(before.Length) })
                        : Text.Of("pageDesigner.columnNoLimit", new { column = newName, was = Limit(before.Length) }));
                if (nullable != before.IsNullable)
                    sentences.Add(nullable ? Text.Of("pageDesigner.columnMayBeEmpty", new { column = newName }) : Text.Of("pageDesigner.columnRequiredNow", new { column = newName }));
                if (pointsElsewhere)
                    sentences.Add(row.References is string pointsTo
                        ? Text.Of("pageDesigner.columnPointsTo", new { column = newName, table = pointsTo })
                        : Text.Of("pageDesigner.columnPointsNowhere", new { column = newName }));
            }

            // The new columns: as "+ New table" takes them, named like no column the table keeps.
            var (added, addError) = CheckColumns(name, requested.Where(c => c.Was is null)
                .Select(c => new TableColumnRequest(c.Name, c.Type, c.Required, c.Length, c.References)), tables, others);
            if (addError is not null)
                return No(addError);
            foreach (var column in added)
            {
                if (staying.FirstOrDefault(c => c.Equals(column.Name, StringComparison.OrdinalIgnoreCase)) is string has)
                    return No(Text.Of("pageDesigner.hasColumnNow", new { table = name, column = has }));
                if (!final.Add(column.Name!))
                    return No(Text.Of("pageDesigner.twoColumnsNamed", new { name = column.Name }));
                sentences.Add(AddedSentence(column, rows));
            }
            if (changes.Count == 0 && added.Count == 0)
                return (new TableEditPlan(design, model, [], [], [], [], new TableCodeEdit(name, [], [], [], [], [], null, new Dictionary<string, string>()), [], [], []),
                    null, HttpStatusCode.OK);

            // The database: a migration, when the table itself changes (an added column and a new reference need none - the
            // product adds them).
            var database = changes.Where(c => c.Remove || c.RenameTo is not null || c.After is not null || c.DropReference).ToList();
            var migration = database.Count switch
            {
                0 => null,
                1 => name + database[0].Column + (database[0].Remove ? "Removed" : database[0] is { RenameTo: not null, After: null, DropReference: false } ? "Renamed" : "Changed"),
                _ => name + "Edited"
            };
            if (migration is not null)
                sentences.Add(Text.Of("pageDesigner.tableMigration"));

            // The lines the designer wrote that use a changed column follow it - in this process, and (2026-12-06) in each other process
            // that uses the table: its Post-work blocks and its record file for it, the same way.
            var (lines, handled, postWork, newChecks, shown) = DesignerLines(design, model, changes);
            var elsewhere = new List<OtherLines>();
            foreach (var user in await UserDesignsAsync(templateId, model))
            {
                var found = DesignerLines(user, model, changes);
                lines.AddRange(found.Lines);
                handled.AddRange(found.Handled);
                shown.AddRange(found.Shown);
                if (found.PostWork.Count + found.NewChecks.Count > 0)
                    elsewhere.Add(new OtherLines(user, found.PostWork, found.NewChecks));
            }
            if (lines.Count + handled.Count > 0)
            {
                var columnsChanged = changes.Count == 1 ? Text.Of("pageDesigner.forThisColumn") : Text.Of("pageDesigner.forTheseColumns");
                sentences.Add(lines.Count + handled.Count == 1
                    ? Text.Of("pageDesigner.linesFollowOne", new { columns = columnsChanged })
                    : Text.Of("pageDesigner.linesFollowMany", new { count = lines.Count + handled.Count, columns = columnsChanged }));
            }
            var shared = processCode.SaveFiles(design).Any(f => f.Name == DataCode.RecordFile(name)) ? DataCode.RecordFile(name) : DataCode.RowsFile(name);
            foreach (var (column, _) in newChecks)
                sentences.Add(Text.Of("pageDesigner.fileGetsCheck", new { file = $"Saves/{shared}.cs", column }));
            foreach (var other in elsewhere)
                foreach (var (column, _) in other.NewChecks)
                    sentences.Add(Text.Of("pageDesigner.otherFileGetsCheck", new { file = $"Saves/{DataCode.RecordFile(name)}.cs", process = other.Design.Name, column }));

            var code = new TableCodeEdit(name, properties,
                added.Select(c => (c.Name!, TableCode.Property(c, t => ReferenceType(t, others)))).ToList(),
                lines, changes.Where(c => c.Remove || c.RenameTo is not null).Select(c => c.Column).ToList(), handled,
                migration, migration is null ? new Dictionary<string, string>() : dataStore.TableEditScripts(model, facts?.Table ?? model.Table, database));
            var dry = processCode.EditTableCode(design, code, write: false);
            if (dry.Error is string codeError)
                return No(codeError);
            var files = dry.Written.Concat(shown).Distinct().ToList();
            return (new TableEditPlan(design, model, sentences, confirm, dry.Uses.ToList(), files, code, postWork, newChecks, elsewhere), null, HttpStatusCode.OK);
        }

        // An other process's lines for the table that change after the class (its Post-work's lines a removed column takes out, its
        // record file's new checks), as this process's own.
        private sealed record OtherLines(TemplateWorkflow Design, List<PostWorkChange> PostWork, List<(string Column, Type Type)> NewChecks);

        // The designs of the other processes whose code uses the model's table (DataCatalog.UsersOf) and has no table of that name of its
        // own: their designer's lines for that name are this table's.
        private async Task<List<TemplateWorkflow>> UserDesignsAsync(Guid templateId, DataModelInfo model)
        {
            IReadOnlyList<Guid> users = CompiledOf(templateId) is { } owner
                && DataCatalog.UsersOf(owner, catalog.Processes, processCode).TryGetValue(model.Type.Name, out var ids) ? ids : [];
            var designs = new List<TemplateWorkflow>();
            foreach (var id in users)
                if (await templateRepository.GetDesignAsync(id) is { Isdeleted: false } user
                    && CompiledOf(id)?.DataModels.Any(m => m.Type.Name == model.Type.Name && m.Type != model.Type) != true)
                    designs.Add(user);
            return designs;
        }

        // The designer's own lines that use a changed column (still as it wrote them): a step's Post-work line follows a rename and
        // a new shape (a column made required, optional or a Decimal: DataCode.PostWorkLine), and goes with a removed column - with
        // its block when it is left empty (WritePostWork); the record file's check and reminder (Saves/<Table>Record.cs) follow,
        // go when the column is optional or removed, and a column made required gets its check (NewChecks); a per-action Saves/
        // file's line follows a rename and goes with a removed column. Shown: the files changed beyond Lines (Post-work, record).
        private (List<LineEdit> Lines, List<(string Path, int Line)> Handled, List<PostWorkChange> PostWork, List<(string Column, Type Type)> NewChecks,
            List<string> Shown) DesignerLines(TemplateWorkflow design, DataModelInfo model, IReadOnlyList<TableColumnChange> changes)
        {
            var name = model.Type.Name;
            var lines = new List<LineEdit>();
            var handled = new List<(string Path, int Line)>();
            var postWork = new List<PostWorkChange>();
            var newChecks = new List<(string Column, Type Type)>();
            var shown = new List<string>();
            var writes = processCode.PostWorkWrites(design).Where(w => w.Table == name).ToList();
            var saves = processCode.SaveFiles(design);
            // The shared file: this process's row (Saves/<Table>Record.cs) or a grid's rows (Saves/<Table>Rows.cs, SDK 1.18) - its
            // checks name the grid row's number, its reminders say "no column of the grid".
            var rows = saves.FirstOrDefault(f => f.Name == DataCode.RowsFile(name));
            var record = saves.FirstOrDefault(f => f.Name == DataCode.RecordFile(name)) ?? rows;
            var number = rows is not null && record == rows ? DataCode.NumberName : null;
            string Reminder(string column) => number is null ? DataCode.RecordReminder(column) : DataCode.RowsReminder(column);
            var recordRow = DataCode.RowVariable(name);
            var sentence = record is not null && DataCode.SavesASentence(record.Lines);
            var perAction = saves.Where(f => f.Name.StartsWith("Save" + name + "On", StringComparison.Ordinal) || f.Name.StartsWith("Update" + name + "On", StringComparison.Ordinal)
                || f.Name.StartsWith("Update" + name + "OfProcessOn", StringComparison.Ordinal)).ToList();
            foreach (var change in changes)
            {
                var after = change.After ?? change.Before;
                foreach (var write in writes.Where(w => w.Column == change.Column))
                {
                    if (change.Remove)
                    {
                        handled.Add((write.Path, write.Line));
                        postWork.Add(new PostWorkChange(design.TemplateWorkflowSteps.First(s => s.Id == write.StepId), name, write.Field, null, change.Column, write.Value));
                        shown.Add(write.Shown);
                    }
                    else if (write.Text is string text && Followed(design, write, text, change) is string now && now != text)
                        lines.Add(new LineEdit(write.Path, write.Line, text, now));
                }
                if (record is not null)
                {
                    var check = DataCode.IsChecked(model, change.Column, change.Before.IsNullable)
                        ? DataCode.RequiredCheck(change.Column, change.Before.Type, recordRow, sentence, number) : null;
                    var next = !change.Remove && DataCode.IsChecked(model, change.Column, after.IsNullable)
                        ? DataCode.RequiredCheck(change.Name, after.Type, recordRow, sentence, number) : null;
                    var at = check is null ? -1 : IndexOf(record.Lines, check);
                    if (at >= 0 && next != check)
                        lines.Add(new LineEdit(record.Path, at + 1, check!, next));
                    else if (check is null && next is not null)
                    {
                        newChecks.Add((change.Name, after.Type));
                        shown.Add(record.Shown);
                    }
                    var reminder = IndexOf(record.Lines, Reminder(change.Column));
                    if (reminder >= 0 && (next is null || change.RenameTo is not null))
                        lines.Add(new LineEdit(record.Path, reminder + 1, Reminder(change.Column), next is null ? null : Reminder(change.Name)));
                }
                if (!change.Remove && change.RenameTo is null)
                    continue;
                foreach (var file in perAction)
                    for (var i = 0; i < file.Lines.Count; i++)
                    {
                        var text = file.Lines[i].Trim();
                        if (DataCode.SaveLineOf(text) is not { } saved || saved.Column != change.Column)
                            continue;
                        lines.Add(new LineEdit(file.Path, i + 1, text, change.Remove ? null
                            : saved.Row is string row ? Renamed(text, row, change.Column, change.Name) : change.Name + text[change.Column.Length..]));
                    }
            }
            return (lines, handled, postWork, newChecks, shown);
        }

        // A step's Post-work line after the change: a field's line still as written for the column as it was gets the line for the
        // column as it is to be; a renamed column's name changes in any other (a ready value's too). Null: it stays.
        private static string? Followed(TemplateWorkflow design, PostWorkWrite write, string text, TableColumnChange change)
        {
            var row = text[..text.IndexOf('.')];
            var after = change.After ?? change.Before;
            // A grid column's line in a grid's loop (SDK 1.18): read from the grid row, the same shapes.
            if (DataCode.GridColumnOf(write.Field) is { } cell && change.After is not null
                && design.TemplateWorkflowFields.FirstOrDefault(f => !f.Isdeleted && f.Parentfieldid is null && f.Code == cell.Grid) is { } grid
                && design.TemplateWorkflowFields.FirstOrDefault(f => !f.Isdeleted && f.Parentfieldid == grid.Id && f.Code == cell.Column)?.Datatype is string cellType
                && DataCode.GridRowOf(text) is string gridRow
                && text == DataCode.RowsLine(cell.Column, cellType, change.Column, change.Before.Type, change.Before.IsNullable, row, gridRow))
                return DataCode.RowsLine(cell.Column, cellType, change.Name, after.Type, after.IsNullable, row, gridRow);
            if (write.Field is string field && change.After is not null
                && design.TemplateWorkflowFields.FirstOrDefault(f => !f.Isdeleted && f.Parentfieldid is null && f.Code == field)?.Datatype is string type
                && text == DataCode.PostWorkLine(field, type, change.Column, change.Before.Type, change.Before.IsNullable, row))
                return DataCode.PostWorkLine(field, type, change.Name, after.Type, after.IsNullable, row);
            return change.RenameTo is null ? null : Renamed(text, row, change.Column, change.Name);
        }

        private static string Renamed(string line, string row, string column, string to) =>
            Regex.Replace(line, $@"\b{Regex.Escape(row)}\.{Regex.Escape(column)}\b", $"{row}.{to}");

        private static int IndexOf(IReadOnlyList<string> lines, string line)
        {
            for (var i = 0; i < lines.Count; i++)
                if (lines[i].Trim() == line)
                    return i;
            return -1;
        }

        // Why a column cannot be removed here (null: it can): the key of a navigation or of a list, or one of several columns of a
        // [Unique] on the class.
        private static string? RemoveProblem(DataModelInfo model, string column, DataReference? reference)
        {
            if (reference is { } key && (key.Navigation is not null || key.Inverse is not null))
                return key.Navigation is not null
                    ? Text.Of("pageDesigner.keyOfNavigation", new { column, navigation = key.Navigation.Name })
                    : Text.Of("pageDesigner.keyOfList", new { column, list = $"{key.Target.Name}.{key.Inverse!.Name}" });
            return model.Indexes.FirstOrDefault(i => i.Unique && i.Columns.Count > 1 && i.Columns.Contains(column)) is { } unique
                ? Text.Of("pageDesigner.inUnique", new { column, columns = string.Join(", ", unique.Columns) })
                : null;
        }

        // A relation's key column found by its name (<Navigation>Id, <Model>Id) - not by [References], [ForeignKey] on it or on its navigation.
        private static bool FoundByName(DataReference reference) =>
            reference.Property.GetCustomAttribute<ReferencesAttribute>() is null
            && reference.Property.GetCustomAttribute<Annotations.ForeignKeyAttribute>() is null
            && reference.Navigation?.GetCustomAttribute<Annotations.ForeignKeyAttribute>() is null;

        private static string KeyOf(DataReference reference) =>
            reference.Navigation is not null ? Text.Of("pageDesigner.theNavigation", new { name = reference.Navigation.Name }) : Text.Of("pageDesigner.theList", new { name = $"{reference.Target.Name}.{reference.Inverse!.Name}" });

        // A new column in words, with what the rows already there get (EnsureTablesAsync's first pass: 0, an empty text, No, a CreatedAt
        // the moment it is added - DataModels.Now; another Reference or Date has none, so the table lets it be empty until they are
        // filled, and its note says so).
        private static string AddedSentence(TableColumnRequest column, int rows)
        {
            var required = column.Required == true;
            var type = column.Type == "YesNo" ? "Yes/No" : column.Type;
            var what = required
                ? Text.Of("pageDesigner.columnAddedRequired", new { column = column.Name, type })
                : Text.Of("pageDesigner.columnAdded", new { column = column.Name, type });
            if (!required || rows == 0)
                return what + ".";
            var there = rows == 1 ? Text.Of("pageDesigner.rowThereGets") : Text.Of("pageDesigner.rowsThereGet", new { count = rows });
            return TableCode.Types[column.Type!] switch
            {
                "string" => Text.Of("pageDesigner.getsEmptyText", new { what, there }),
                "int" or "decimal" => Text.Of("pageDesigner.getsZero", new { what, there }),
                "bool" => Text.Of("pageDesigner.getsNo", new { what, there }),
                "DateTime" when column.Name == "CreatedAt" => Text.Of("pageDesigner.getsMoment", new { what, there }),
                _ => rows == 1 ? Text.Of("pageDesigner.rowHasNoValue", new { what }) : Text.Of("pageDesigner.rowsHaveNoValue", new { what, count = rows })
            };
        }

        private static string Limit(int? length) => length is int n ? n.ToString(System.Globalization.CultureInfo.InvariantCulture) : Text.Of("pageDesigner.noLimit");
    }
}
