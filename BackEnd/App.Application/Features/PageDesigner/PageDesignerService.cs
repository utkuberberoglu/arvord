using App.Application.Texts;
using App.Application.Features.Versions;
using App.Application.Contracts.Persistence;
using App.Application.Features.Designer;
using App.Application.Features.Engine;
using App.Application.Features.Pages;
using App.Application.Features.Processes;
using App.Domain.Entities;
using System.Net;

namespace App.Application.Features.PageDesigner
{
    /// <summary>
    /// The page designer screen: a process's fields, how each step shows them, and the page files
    /// (default page, a step's own page). Every command is one request answering with the page being
    /// edited, like the process designer. Fields and modes are in the database; the layout is a file
    /// in App.Processes written only on a development machine (README decisions 4, 7).
    /// </summary>
    public interface IPageDesignerService
    {
        Task<ServiceResult<PageDesignDto>> GetAsync(Guid templateId, Guid? stepId);

        Task<ServiceResult<PageDesignDto>> AddFieldAsync(Guid templateId, Guid? stepId, SaveFieldRequest request);
        Task<ServiceResult<PageDesignDto>> UpdateFieldAsync(Guid fieldId, Guid? stepId, SaveFieldRequest request);
        Task<ServiceResult<PageDesignDto>> DeleteFieldAsync(Guid fieldId, Guid? stepId);

        Task<ServiceResult<PageDesignDto>> SetModesAsync(Guid templateId, Guid? pageStepId, SetModesRequest request);

        Task<ServiceResult<PageDesignDto>> SavePageAsync(Guid templateId, Guid? stepId, SavePageRequest request);
        Task<ServiceResult<PageDesignDto>> DeletePageAsync(Guid templateId, Guid stepId);
        Task<ServiceResult> OpenPageAsync(Guid templateId, Guid? stepId, OpenPageRequest request);

        Task<ServiceResult<PageDesignDto>> AddTableAsync(Guid templateId, Guid? stepId, AddTableRequest request);
        Task<ServiceResult<TableEditDto>> CheckTableEditAsync(Guid templateId, string table, EditTableRequest request);
        Task<ServiceResult<PageDesignDto>> EditTableAsync(Guid templateId, Guid? stepId, string table, EditTableRequest request);

        Task<ServiceResult<PageDesignDto>> AddPickerAsync(Guid templateId, Guid? stepId, AddPickerRequest request);
        Task<ServiceResult<PageDesignDto>> AddColumnPickerAsync(Guid gridId, Guid? stepId, AddPickerRequest request);
        Task<ServiceResult<PageDesignDto>> AddListAsync(Guid templateId, Guid? stepId, AddListRequest request);
        Task<ServiceResult<ListSettingsDto>> ListSettingsAsync(Guid templateId, string command);
        Task<ServiceResult<PageDesignDto>> EditListAsync(Guid templateId, Guid? stepId, string command, AddListRequest request);
        Task<ServiceResult<PageDesignDto>> AddFieldDefaultAsync(Guid fieldId, Guid? stepId);
        Task<ServiceResult<PageDesignDto>> AddInputAsync(Guid templateId, Guid? stepId, AddInputRequest request);
        Task<ServiceResult<PageDesignDto>> WriteFieldAsync(Guid fieldId, Guid? stepId, WriteToRequest request);
        Task<ServiceResult<PageDesignDto>> WriteGridAsync(Guid gridId, Guid? stepId, WriteGridRequest request);
        Task<ServiceResult<PageDesignDto>> WriteValueAsync(Guid templateId, Guid? stepId, string table, WriteValueRequest request);
        Task<ServiceResult<List<FieldCodeDto>>> FieldCodeAsync(Guid fieldId, Guid? stepId);
        Task<ServiceResult> OpenCodeAsync(Guid templateId, OpenCodeRequest request);

        Task<ServiceResult<ButtonChoicesDto>> ButtonChoicesAsync(Guid templateId, string? command);
        Task<ServiceResult<PageDesignDto>> AddRowButtonAsync(Guid templateId, Guid? stepId, string command, AddButtonRequest request);
        Task<ServiceResult<PageDesignDto>> AddStartButtonAsync(Guid templateId, Guid? stepId, AddButtonRequest request);
        Task<ServiceResult<PageDesignDto>> RemoveButtonAsync(Guid templateId, Guid? stepId, string? command, string? label);
        Task<ServiceResult<PageDesignDto>> AddRecordButtonsAsync(Guid templateId, Guid? stepId, string command, Guid processId, Guid dropdownId, string newLabel);
    }

    public partial class PageDesignerService(
        ITemplateWorkflowRepository templateRepository,
        ITemplateWorkflowStepRepository stepRepository,
        IGenericRepository<TemplateWorkflowField> fieldRepository,
        IGenericRepository<TemplateWorkflowStepField> stepFieldRepository,
        IWorkflowInstanceRepository instanceRepository,
        IPageStore pages,
        IProcessCodeWriter processCode,
        ICodeEditors codeEditors,
        IProcessCatalog catalog,
        IProcessCodeState codeState,
        IDesignVersions versions,
        IUnitOfWork unitOfWork,
        IProcessDataWarnings dataWarnings,
        IProcessDataStore dataStore,
        App.Application.Features.Access.IDesignAccess designAccess) : IPageDesignerService
    {
        public Task<ServiceResult<PageDesignDto>> GetAsync(Guid templateId, Guid? stepId) => BuildAsync(templateId, stepId);

        // ---- Fields ------------------------------------------------------------------------------

        public async Task<ServiceResult<PageDesignDto>> AddFieldAsync(Guid templateId, Guid? stepId, SaveFieldRequest request)
        {
            var design = await templateRepository.GetDesignAsync(templateId);
            if (design is null || design.Isdeleted)
                return Fail(Text.Of("common.processNotFound"), HttpStatusCode.NotFound);
            // A column belongs to an active table of this process and is never a table itself.
            var parent = request.ParentFieldId;
            if (parent is Guid tableId && !design.TemplateWorkflowFields.Any(f => f.Id == tableId && !f.Isdeleted && f.Datatype == FieldDataTypes.Table))
                return Fail(Text.Of("pageDesigner.tableNotFound"));
            if (!(parent is null ? FieldDataTypes.All : FieldDataTypes.ColumnTypes).Contains(request.DataType))
                return Fail(parent is null ? Text.Of("pageDesigner.unknownDataType") : Text.Of("pageDesigner.columnNotTable"));
            var active = design.TemplateWorkflowFields.Where(f => !f.Isdeleted && f.Parentfieldid == parent).ToList();

            await NewFieldAsync(templateId, request.Label!, request.DataType!, parent, active);
            await unitOfWork.SaveChangesAsync();
            return await AfterFieldsChangedAsync(templateId, stepId);
        }

        // A new active field: its code made once from the label (unique among its siblings, which it
        // joins so the next one sees it), placed after them. A top-level field gets each step's default
        // mode (FieldModes.DefaultFor: editable at Start, read-only later); a column follows its table.
        private async Task<TemplateWorkflowField> NewFieldAsync(Guid templateId, string label, string dataType, Guid? parent, List<TemplateWorkflowField> siblings, string? everyStep = null)
        {
            var field = new TemplateWorkflowField
            {
                Id = Guid.NewGuid(),
                Templateworkflowid = templateId,
                Code = NewCode(label, siblings.Select(s => s.Code)),
                Label = label.Trim(),
                Datatype = dataType,
                Parentfieldid = parent,
                Sortorder = siblings.Count == 0 ? 1 : siblings.Max(f => f.Sortorder) + 1,
                Isdeleted = false,
                Createdat = DateTime.UtcNow
            };
            await fieldRepository.AddAsync(field);
            siblings.Add(field);
            if (parent is null)
                foreach (var step in stepRepository.Where(s => s.Templateworkflowid == templateId).ToList())
                    await stepFieldRepository.AddAsync(new TemplateWorkflowStepField
                    {
                        Templateworkflowstepid = step.Id,
                        Templateworkflowfieldid = field.Id,
                        Mode = everyStep ?? FieldModes.DefaultFor(step.Steptype),
                        Createdat = field.Createdat
                    });
            return field;
        }

        public async Task<ServiceResult<PageDesignDto>> UpdateFieldAsync(Guid fieldId, Guid? stepId, SaveFieldRequest request)
        {
            var field = await fieldRepository.GetByIdAsync(fieldId);
            if (field is null || field.Isdeleted)
                return Fail(Text.Of("common.fieldNotFound"), HttpStatusCode.NotFound);
            if (!(field.Parentfieldid is null ? FieldDataTypes.All : FieldDataTypes.ColumnTypes).Contains(request.DataType))
                return Fail(field.Parentfieldid is null ? Text.Of("pageDesigner.unknownDataType") : Text.Of("pageDesigner.columnNotTable"));
            // The stored values were written as the old type (README decision 8: a used field keeps its type).
            if (request.DataType != field.Datatype && UsedFields(field.Templateworkflowid).Contains(fieldId))
                return Fail(Text.Of("pageDesigner.typeFixed", new { field = field.Label }));
            // The code stays: process code and page.html use it (README decision 8).
            field.Label = request.Label!.Trim();
            field.Datatype = request.DataType!;
            await unitOfWork.SaveChangesAsync();
            return await AfterFieldsChangedAsync(field.Templateworkflowid, stepId);
        }

        // Soft: stored values stay readable and the GUID is never reused (README decision 8). What the designer wrote for the
        // field goes with it, wherever it is and while it is as written (owner, 2026-12-02: the next developer finds nothing of
        // it left); what someone else wrote that uses it is named, never changed.
        public async Task<ServiceResult<PageDesignDto>> DeleteFieldAsync(Guid fieldId, Guid? stepId)
        {
            var field = await fieldRepository.GetByIdAsync(fieldId);
            if (field is null || field.Isdeleted)
                return Fail(Text.Of("common.fieldNotFound"), HttpStatusCode.NotFound);
            field.Isdeleted = true;
            // A table's columns go with it (Where reads untracked: each change is handed back with Update).
            var columns = fieldRepository.Where(f => f.Parentfieldid == fieldId && !f.Isdeleted).ToList();
            foreach (var column in columns)
            {
                column.Isdeleted = true;
                fieldRepository.Update(column);
            }
            await unitOfWork.SaveChangesAsync();
            var design = processCode.Enabled ? await templateRepository.GetDesignAsync(field.Templateworkflowid) : null;
            // A grid's column is no form property and has no place on a page: only its own generated code goes - a top-level field
            // may have the same code, and nothing of that one is touched.
            var topLevel = field.Parentfieldid is null;
            IReadOnlyList<string> columnLeft = [];
            if (design is not null)
            {
                // Its generated code (its choices, its read-only value - its columns' too) and a Dropdown's line filling it.
                processCode.DeleteFieldCode(design, fieldId, topLevel ? field.Code : null);
                foreach (var column in columns)
                    processCode.DeleteFieldCode(design, column.Id, null);
                // A grid's column written to a table (SDK 1.18): its lines in the grid's loops, while as written (the loop goes with
                // its last line). A grid deleted loses its loops below, as a field its lines (its code on the table's Id).
                if (!topLevel && design.TemplateWorkflowFields.FirstOrDefault(f => f.Id == field.Parentfieldid) is { } grid)
                {
                    var cell = DataCode.GridColumn(grid.Code, field.Code);
                    columnLeft = processCode.WritePostWork(design, processCode.PostWorkWrites(design).Where(w => w.Field == cell).Select(w => (w.StepId, w.Table)).Distinct()
                        .Select(w => new PostWorkChange(design.TemplateWorkflowSteps.First(s => s.Id == w.StepId), w.Table, cell, null,
                            Grid: new PostWorkGrid(grid.Code, grid.Label)))
                        .ToList()).Left;
                }
                if (topLevel)
                {
                    // The lines the designer wrote for it in Saves/ and in the steps' Post-work (2026-12-01).
                    foreach (var file in processCode.SaveFiles(design))
                        processCode.RemoveLines(file.Path, file.Lines.Select(l => l.Trim()).Where(l => DataCode.IsFieldLine(l, field.Code)).ToList());
                    var written = processCode.PostWorkWrites(design).Where(w => w.Field == field.Code).Select(w => (w.StepId, w.Table)).Distinct();
                    processCode.WritePostWork(design, written
                        .Select(w => new PostWorkChange(design.TemplateWorkflowSteps.First(s => s.Id == w.StepId), w.Table, field.Code, null))
                        .ToList());
                    // Its place and its style on every page - the shared one and each step's own -, so no page names a field that is
                    // gone, nor keeps a place or a style a new field of the same code would take over.
                    processCode.DeleteFieldFromPages(design, field.Code);
                }
            }
            var answer = await AfterFieldsChangedAsync(field.Templateworkflowid, stepId);
            // What still names it is the developer's to change - C#, a button's Fill, page.js, the author's page.css: said with its
            // file and line, never left to a silent compile error (or, in a page, to a new field of the same code).
            if (design is not null && topLevel && answer.Issuccess)
                answer.Data.CodeToFix = processCode.FieldLocations(design, fieldId, field.Code, null)
                    .Where(l => l.NamesTheField).Select(l => $"{l.File}:{l.Line}").ToList();
            else if (answer.Issuccess && columnLeft.Count > 0)
                answer.Data.CodeToFix = columnLeft.ToList(); // a grid column's lines changed by hand, still naming it
            return answer;
        }

        // The form class's fields block follows the fields (development machine only).
        private async Task<ServiceResult<PageDesignDto>> AfterFieldsChangedAsync(Guid templateId, Guid? stepId)
        {
            if (processCode.Enabled && await templateRepository.GetDesignAsync(templateId) is TemplateWorkflow design
                && processCode.WriteFormData(design) is string problem)
                return Fail(Text.Of("pageDesigner.formClassNotWritten", new { problem }));
            return await BuildAsync(templateId, stepId);
        }

        // ---- How each step shows each field (layer 1 of page visibility) ----------------------------

        public async Task<ServiceResult<PageDesignDto>> SetModesAsync(Guid templateId, Guid? pageStepId, SetModesRequest request)
        {
            var changes = request.Changes ?? [];
            var steps = stepRepository.Where(s => s.Templateworkflowid == templateId).Select(s => s.Id).ToHashSet();
            var fields = fieldRepository.Where(f => f.Templateworkflowid == templateId && !f.Isdeleted).Select(f => f.Id).ToHashSet();
            var changedSteps = changes.Select(c => c.StepId).Distinct().ToList();
            var rows = stepFieldRepository.Where(r => changedSteps.Contains(r.Templateworkflowstepid)).ToList();
            var now = DateTime.UtcNow;
            foreach (var change in changes)
            {
                if (!steps.Contains(change.StepId))
                    return Fail(Text.Of("pageDesigner.stepNotInProcess"), HttpStatusCode.NotFound);
                if (!fields.Contains(change.FieldId))
                    return Fail(Text.Of("pageDesigner.fieldNotInProcess"));
                if (change.Mode is not null && !FieldModes.All.Contains(change.Mode))
                    return Fail(Text.Of("pageDesigner.unknownFieldMode"));
                var row = rows.FirstOrDefault(r => r.Templateworkflowstepid == change.StepId && r.Templateworkflowfieldid == change.FieldId);
                if (change.Mode is null)
                {
                    if (row is not null)
                    {
                        stepFieldRepository.Delete(row);
                        rows.Remove(row);
                    }
                }
                else if (row is null)
                {
                    var added = new TemplateWorkflowStepField
                    {
                        Templateworkflowstepid = change.StepId,
                        Templateworkflowfieldid = change.FieldId,
                        Mode = change.Mode,
                        Createdat = now
                    };
                    await stepFieldRepository.AddAsync(added);
                    rows.Add(added);
                }
                else
                {
                    // Where reads untracked: the changed row is handed back with Update, or nothing is saved.
                    row.Mode = change.Mode;
                    stepFieldRepository.Update(row);
                }
            }
            await unitOfWork.SaveChangesAsync();
            return await BuildAsync(templateId, pageStepId);
        }

        // ---- Page files ----------------------------------------------------------------------------

        public async Task<ServiceResult<PageDesignDto>> SavePageAsync(Guid templateId, Guid? stepId, SavePageRequest request)
        {
            if (!processCode.Enabled)
                return Fail(Text.Of("designer.devOnlyPages"), HttpStatusCode.NotFound);
            var design = await templateRepository.GetDesignAsync(templateId);
            if (design is null || design.Isdeleted)
                return Fail(Text.Of("common.processNotFound"), HttpStatusCode.NotFound);
            var step = stepId is Guid id ? design.TemplateWorkflowSteps.FirstOrDefault(s => s.Id == id) : null;
            if (stepId is not null && step is null)
                return Fail(Text.Of("common.stepNotFound"), HttpStatusCode.NotFound);
            if (string.IsNullOrWhiteSpace(request.Html))
                return Fail(Text.Of("pageDesigner.pageEmpty"));
            // Every field the HTML names must be a field of this process (the tie is resolved by name).
            var codes = TopLevelCodes(design);
            var unknown = PageHtml.Names(request.Html).Where(name => !codes.ContainsKey(name)).Distinct().ToList();
            if (unknown.Count > 0)
                return Fail(Text.Of("pageDesigner.pageUnknownFields", new { fields = string.Join(", ", unknown) }));
            // An image or a link opens an address, never runs script.
            if (ScriptAddress().IsMatch(request.Html) || (request.Css is string css && ScriptAddress().IsMatch(css)))
                return Fail(Text.Of("pageDesigner.noJavascriptAddress"));

            var written = processCode.WritePage(design, stepId, step?.Name, request.Html, request.Css);
            return written.Error is string error ? Fail(error) : await BuildAsync(templateId, stepId);
        }

        // The step goes back to the default page.
        public async Task<ServiceResult<PageDesignDto>> DeletePageAsync(Guid templateId, Guid stepId)
        {
            var design = await templateRepository.GetDesignAsync(templateId);
            if (design is null || design.Isdeleted)
                return Fail(Text.Of("common.processNotFound"), HttpStatusCode.NotFound);
            if (processCode.DeletePage(design, stepId) is string problem)
                return Fail(problem);
            return await BuildAsync(templateId, stepId);
        }

        // Opens page.html / page.css / page.js; a missing one is written first as a skeleton.
        public async Task<ServiceResult> OpenPageAsync(Guid templateId, Guid? stepId, OpenPageRequest request)
        {
            if (request.Editor is not string editor || !codeEditors.Available.Contains(editor))
                return ServiceResult.Fail(Text.Of("common.chooseEditor"));
            var design = await templateRepository.GetDesignAsync(templateId);
            if (design is null || design.Isdeleted)
                return ServiceResult.Fail(Text.Of("common.processNotFound"), HttpStatusCode.NotFound);
            var step = stepId is Guid id ? design.TemplateWorkflowSteps.FirstOrDefault(s => s.Id == id) : null;
            var html = pages.Find(templateId, stepId)?.Html ?? AutomaticHtml(design);
            var file = processCode.EnsurePageFile(design, stepId, step?.Name, request.File ?? "page.html", html);
            if (file.Error is string error)
                return ServiceResult.Fail(error);
            return codeEditors.Open(editor, file.Path!) is string problem ? ServiceResult.Fail(problem) : ServiceResult.Success(HttpStatusCode.NoContent);
        }

        // ---- The process's code (opened in Visual Studio / VS Code) -----------------------------------

        // Writes a named command skeleton in its own file and opens it when an editor is given.
        // ---- Process tables (SDK 1.7) -----------------------------------------------------------

        public async Task<ServiceResult<PageDesignDto>> AddTableAsync(Guid templateId, Guid? stepId, AddTableRequest request)
        {
            var design = await templateRepository.GetDesignAsync(templateId);
            if (design is null || design.Isdeleted)
                return Fail(Text.Of("common.processNotFound"), HttpStatusCode.NotFound);
            var name = Pascal(request.Name);
            var tables = TablesOf(design).Select(t => t.Name).ToList();
            var others = OtherTables(templateId);
            if (!CodeNames.IsIdentifier(name))
                return Fail(Text.Of("pageDesigner.tableNameRule"));
            if (tables.Contains(name, StringComparer.OrdinalIgnoreCase) || others.Keys.Contains(name, StringComparer.OrdinalIgnoreCase))
                return Fail(Text.Of("pageDesigner.tableNameTaken", new { name }));
            var (columns, error) = CheckColumns(name, request.Columns, tables, others);
            if (error is not null)
                return Fail(error);
            var written = processCode.WriteProcessFile(design, ProcessCodeFolders.Models, name, names =>
                TableCode.Write(names, name, columns, target => ReferenceType(target, others)));
            return await AfterWriteAsync(written, request.Editor, templateId, stepId);
        }

        // The shared modules' and the product's tables a reference of "+ New table" / "Edit table…" may point to, each as its code
        // names it (another process's table is pointed to in the class itself: [References(typeof(App.Processes.<Folder>.<Table>))]).
        private Dictionary<string, DataTableInfo> OtherTables(Guid templateId) =>
            TablesFor(templateId).Where(t => !t.IsOwn && t.Process is null).GroupBy(t => t.Name).ToDictionary(g => g.Key, g => g.First());

        private static string ReferenceType(string target, Dictionary<string, DataTableInfo> others) =>
            !others.TryGetValue(target, out var other) ? target : other.IsShared ? other.TypeName : "App.Sdk.Tables." + target;

        // The columns as the dialog sends them, checked - one rule for "+ New table" and the columns "Edit table…" adds: a plain
        // name, not Id or the table's, not twice; a type the dialog offers; a reference's table one it may point to; a length only
        // for text.
        private static (List<TableColumnRequest> Columns, string? Error) CheckColumns(string table, IEnumerable<TableColumnRequest>? requested,
            IReadOnlyCollection<string> tables, Dictionary<string, DataTableInfo> others)
        {
            var columns = new List<TableColumnRequest>();
            foreach (var column in requested ?? [])
            {
                var columnName = Pascal(column.Name);
                if (!CodeNames.IsIdentifier(columnName) || columnName.Equals("Id", StringComparison.OrdinalIgnoreCase) || columnName == table)
                    return (columns, Text.Of("pageDesigner.columnNameRule", new { name = column.Name }));
                if (columns.Any(c => c.Name!.Equals(columnName, StringComparison.OrdinalIgnoreCase)))
                    return (columns, Text.Of("pageDesigner.twoColumnsNamed", new { name = columnName }));
                if (column.Type is null || !TableCode.Types.ContainsKey(column.Type))
                    return (columns, Text.Of("pageDesigner.chooseColumnType", new { column = columnName }));
                if (column.Type == "Reference" && (column.References is not string target
                        || !(target == table || tables.Contains(target) || others.TryGetValue(target, out var other) && other.HasId)))
                    return (columns, Text.Of("pageDesigner.chooseColumnTarget", new { column = columnName }));
                if (column.Length is int length && (column.Type != "Text" || length is < 1 or > 4000))
                    return (columns, Text.Of("pageDesigner.lengthForText", new { column = columnName }));
                columns.Add(column with { Name = columnName });
            }
            return (columns, null);
        }

        // What writing a field's code did: why it could not (Error), lines left naming it that the developer takes out (Left), and
        // the line to open in the editor (Open: the first chosen step's Post-work at the field's line; null when nothing was written).
        private sealed record WriteDone(string? Error, IReadOnlyList<string> Left, PostWorkWrite? Open = null);

        // "Write to a table", checked before anything is saved; Save then writes its code once the field exists: this process's
        // row in the chosen steps' Post-work (owner's decision 2026-12-01; the screen's default - PrepareRecord), or on one
        // action Save<Table>On<Action>.cs (a new row), Update<Table>On<Action>.cs (the row the field reads) or
        // Update<Table>OfProcessOn<Action>.cs (the row this process wrote, by its reference to WorkflowInstance) - one file per
        // table and action, one more line in it per field. The code is the developer's from then on: the product never writes
        // a table by itself, the visible code does. field: the field when it exists already (right click → Write to a table…).
        // picksFrom: a Dropdown's table, when it is known (the Dropdown dialog's, or the one its [Lookup] code reads) - its record's
        // Id goes only into a column that points to that table (owner's rule 2026-12-01), never left to the database to refuse.
        // person: the field is a person piece (Started by, Acting person; picksFrom User) - the refusal says so instead of "Dropdown".
        private (string? Error, Func<TemplateWorkflow, TemplateWorkflowField, WriteDone>? Save) PrepareWrite(
            TemplateWorkflow design, WriteToRequest? write, string fieldType, ReadFromRequest? read, string? filterColumn, string? filterBy,
            TemplateWorkflowField? field = null, Type? picksFrom = null, bool person = false)
        {
            if (write is null)
                return (null, null);
            if (!processCode.Enabled)
                return (Text.Of("common.devOnlyData"), null);
            if (fieldType is FieldDataTypes.Table or FieldDataTypes.Files)
                return (fieldType == FieldDataTypes.Table
                    ? Text.Of("pageDesigner.gridRowsLater")
                    : Text.Of("pageDesigner.filesNotWritten"), null);
            var compiled = CompiledOf(design.Id);
            // The record chosen in a Dropdown (2026-12-05) may be a shared table's record too, or (2026-12-06) another process's; every other
            // row is of this process's own tables.
            if (TableFor(design.Id, write.Table) is not { IsModel: true } info || !info.IsOwn && write.OpenedBy is null || ModelOf(info) is not { } model)
                return (write.OpenedBy is null
                    ? Text.Of("pageDesigner.chooseOwnTable")
                    : Text.Of("pageDesigner.chooseAnyTable"), null);
            if (model.Columns.FirstOrDefault(c => c.Name.Equals(write.Column, StringComparison.OrdinalIgnoreCase)) is not { } column)
                return (Text.Of("pageDesigner.chooseColumnOf", new { table = model.Type.Name }), null);
            if (FitProblem(model, column, fieldType, picksFrom, person) is string misfit)
                return (misfit, null);
            // A table whose rows a grid writes (SDK 1.18) takes no other row of this process: its RemoveGone would take that row out.
            if (GridRowsProblem(design, model.Type.Name) is string gridRows)
                return (gridRows, null);
            if (write.Steps is not null)
                return PrepareRecord(design, write, fieldType, compiled?.DataModels ?? [], model, column, field);
            if (write.OpenedBy is not null)
                return (Text.Of("pageDesigner.openedNeedsSteps"), null);
            if (design.TemplateWorkflowSteps.SelectMany(s => s.TemplateWorkflowStepActions).FirstOrDefault(a => a.Id == write.ActionId) is not { } action)
                return (Text.Of("pageDesigner.chooseSavingAction"), null);
            if (write.UpdateReadRow && write.UpdateProcessRow)
                return (Text.Of("pageDesigner.chooseOneRowToUpdate"), null);
            if (write.UpdateReadRow && !string.Equals(read?.Table, model.Type.Name, StringComparison.OrdinalIgnoreCase))
                return (Text.Of("pageDesigner.readSameTable"), null);
            if (write.UpdateProcessRow && DataCode.ProcessRowProblem(model) is string noProcessColumn)
                return (noProcessColumn, null);

            var table = TableFor(design.Id, model.Type.Name)!;
            var file = DataCode.SaveFile(model.Type.Name, action.Actionname, write.UpdateReadRow, write.UpdateProcessRow);
            var update = write.UpdateReadRow || write.UpdateProcessRow;
            return (null, (fresh, made) =>
            {
                var line = DataCode.SaveLine(made.Code, fieldType, column, update);
                var written = processCode.WriteOrExtend(fresh, ProcessCodeFolders.Saves, file,
                    names => write.UpdateProcessRow
                        ? DataCode.SaveProcessRow(names, table, DataCode.InstanceReference(model)!, action.Id, action.Actionname, line)
                        : write.UpdateReadRow
                        ? DataCode.SaveUpdate(names, table, action.Id, action.Actionname, filterColumn, filterBy, line)
                        : DataCode.SaveNew(names, model, action.Id, action.Actionname, line),
                    DataCode.SaveMarker, line);
                return new WriteDone(written.Error, []);
            });
        }

        // Whether a value of this field type can be written to the column - one rule for a field and a grid's column (SDK 1.18): an
        // Id only from a Dropdown, and a Dropdown's only into a column that points to the table it picks from (picksFrom, when known;
        // person: the field holds a person); else the column's type must take the field's. Null: it fits.
        private static string? FitProblem(DataModelInfo model, System.Reflection.PropertyInfo column, string fieldType, Type? picksFrom, bool person)
        {
            var columnType = Nullable.GetUnderlyingType(column.PropertyType) ?? column.PropertyType;
            if (fieldType != FieldDataTypes.Reference && columnType == typeof(Guid))
                return Text.Of("pageDesigner.holdsId", new { column = $"{model.Type.Name}.{column.Name}" });
            if (fieldType == FieldDataTypes.Reference ? columnType != typeof(Guid) : !FieldDataTypes.Accepts(fieldType, columnType))
                return Text.Of("pageDesigner.cannotHold", new { column = $"{model.Type.Name}.{column.Name}" });
            if (fieldType == FieldDataTypes.Reference && picksFrom is not null
                && model.References.FirstOrDefault(r => r.Property.Name == column.Name)?.Target is var points && points != picksFrom)
            {
                var holds = person ? Text.Of("pageDesigner.holdsPerson") : Text.Of("pageDesigner.picksFrom", new { table = picksFrom.Name });
                return points is null
                    ? Text.Of("pageDesigner.pointsToNoTable", new { column = $"{model.Type.Name}.{column.Name}", holds, table = picksFrom.Name })
                    : Text.Of("pageDesigner.pointsToOther", new { column = $"{model.Type.Name}.{column.Name}", points = points.Name, holds, table = picksFrom.Name });
            }
            return null;
        }

        // Why this process's one row, or a row on one action, cannot go into the table (null: it can): a grid's rows are written to it
        // (SDK 1.18: Saves/<Table>Rows.cs) - their RemoveGone takes out every row of this process the grid does not have.
        private string? GridRowsProblem(TemplateWorkflow design, string table)
        {
            if (processCode.SaveFiles(design).FirstOrDefault(f => f.Name == DataCode.RowsFile(table)) is not { } rows)
                return null;
            var grid = DataCode.RowsGridOf(rows.Lines);
            var label = design.TemplateWorkflowFields.FirstOrDefault(f => !f.Isdeleted && f.Parentfieldid is null && f.Code == grid)?.Label ?? grid ?? Text.Of("pageDesigner.aGrid");
            return Text.Of("pageDesigner.tableTakesGridRows", new { table, grid = label, file = rows.Shown });
        }

        // What writes a column of this process's row in a step's block (owner's decisions 2026-12-01): a field (Field: its code) or a
        // ready value (Value, ReadyValues) - its line given the row's name, and which of the code's lines are its own. A field not
        // made yet (the Add and Dropdown dialogs, before saving) owns none.
        private sealed record RowSource(string? Field, string? Value, Func<string, string> Line)
        {
            public bool Owns(PostWorkWrite write) => Field is not null ? write.Field == Field : Value is not null && write.Value == Value;
        }

        // This process's row, written in the chosen steps' Post-work for a field (owner's decision 2026-12-01: what a step saves is
        // decided in that step's Post-work, each step writing only the fields chosen for it): checked now (CheckRow), written once
        // the field exists (WriteRow) - the same code as a ready value's.
        private (string? Error, Func<TemplateWorkflow, TemplateWorkflowField, WriteDone>? Save) PrepareRecord(
            TemplateWorkflow design, WriteToRequest write, string fieldType, IReadOnlyList<DataModelInfo> ownModels, DataModelInfo model,
            System.Reflection.PropertyInfo column, TemplateWorkflowField? field)
        {
            if (write.UpdateReadRow || write.UpdateProcessRow)
                return (Text.Of("pageDesigner.chooseOneRowKind"), null);
            var (steps, stepError) = StepsOf(design, write.Steps!);
            if (stepError is not null)
                return (stepError, null);
            if (steps.Count == 0 && field is null)
                return (Text.Of("pageDesigner.tickSteps"), null);
            // The record chosen in a Dropdown (2026-12-05): the Dropdown, its choices fit to open a record.
            Opening? opening = null;
            if (write.OpenedBy is Guid by)
            {
                (opening, var openError) = Opener(design, by, model, field);
                if (openError is not null)
                    return (openError, null);
            }
            if (KindProblem(design, model.Type.Name, opening?.By) is string kind)
                return (kind, null);
            RowSource Source(string? code) => new(code, null, row => DataCode.PostWorkLine(code ?? "TheField", fieldType, column, row));
            if (CheckRow(design, ownModels, model.Type.Name, column.Name, steps, Source(field?.Code), opening?.By) is string problem)
                return (problem, null);
            return (null, (fresh, made) => WriteRow(fresh, model, column, steps, Source(made.Code), opening));
        }

        // The record chosen in a Dropdown a form changes (2026-12-05): the Dropdown (By) and, when its choices are still the ones the
        // designer wrote for picking a record, their text to write instead (Choices: the file, as it is, as it becomes) - every record
        // offered, those removed from use too, and no read-only value (DataCode.Picker opens).
        private sealed record Opening(OpenedBy By, (string Path, string Was, string Now)? Choices);

        // The Dropdown whose chosen record the field is written to, checked before anything is written: a Dropdown of the form - not the
        // field itself - that picks from the table, its choices fit to open any record: no read-only value (its first record would stand
        // on a finished "new record" page) and, a table with IsDeleted, the records removed from use offered too. Choices still as the
        // designer wrote them for picking are written so (Opening.Choices, once the steps' Post-work is written); else refused, naming
        // the lines to change by hand.
        private (Opening? Opening, string? Error) Opener(TemplateWorkflow design, Guid by, DataModelInfo model, TemplateWorkflowField? field)
        {
            var table = model.Type.Name;
            if (design.TemplateWorkflowFields.FirstOrDefault(f => f.Id == by && !f.Isdeleted && f.Parentfieldid is null && f.Datatype == FieldDataTypes.Reference)
                is not { } dropdown)
                return (null, Text.Of("pageDesigner.chooseDropdown"));
            if (dropdown.Id == field?.Id)
                return (null, Text.Of("pageDesigner.dropdownIsRecord", new { dropdown = dropdown.Label }));
            if (PicksFrom(design, dropdown) is not ({ } picks, false) || picks != model.Type || TableFor(design.Id, table) is not { } info)
                return (null, Text.Of("pageDesigner.dropdownNotFromTable", new { dropdown = dropdown.Label, table }));
            var places = processCode.FieldLocations(design, dropdown.Id, dropdown.Code, null);
            if (places.FirstOrDefault(p => p.Kind == "Choices") is not { } choices || processCode.ReadProcessFile(choices.Path) is not string text)
                return (null, Text.Of("pageDesigner.choicesNotFound", new { dropdown = dropdown.Label }));
            var opener = new OpenedBy(dropdown.Code, DataCode.ShownBy(text) ?? DataCatalog.DefaultText(info));
            var value = places.FirstOrDefault(p => p.Kind == "Value");
            var lines = text.Split('\n');
            var hidden = info.HasDeletedFlag ? Array.FindIndex(lines, l => l.Trim() == ".Where(r => !r.IsDeleted)") : -1;
            if (value is null && hidden < 0)
                return (new Opening(opener, null), null);
            // Still the designer's choices for picking a record (its value in the same file): written to open one instead.
            if (value?.Path == choices.Path && DataCode.PickerParts(text, Path.GetFileNameWithoutExtension(choices.Path)) is { } parts
                && Plain(text) == Plain(DataCode.Picker(parts.Names, info, dropdown.Id, parts.Label, parts.Shown, parts.Fills)))
            {
                var now = DataCode.Picker(parts.Names, info, dropdown.Id, parts.Label, parts.Shown, parts.Fills, opens: true).ReplaceLineEndings(text.Contains("\r\n") ? "\r\n" : "\n");
                return (new Opening(opener, (choices.Path, text, now)), null);
            }
            var change = new List<string>();
            if (value is not null)
                change.Add(Text.Of("pageDesigner.changeValueMethod", new { place = $"{value.File}:{value.Line}", dropdown = dropdown.Label }));
            if (hidden >= 0)
                change.Add(Text.Of("pageDesigner.changeHiddenLine", new { place = $"{choices.File}:{hidden + 1}" }));
            return (null, Text.Of("pageDesigner.choicesChangedByHand", new { dropdown = dropdown.Label, changes = string.Join("; ", change) }));

            static string Plain(string code) => code.ReplaceLineEndings("\n").TrimStart('\uFEFF');
        }

        // One table, one kind of row per process (2026-12-05; a grid's rows: GridRowsProblem): this process's row, or the record chosen in
        // one Dropdown - read from the table's record file (Saves/<Table>Record.cs, DataCode.IsOpenedRecord) and the blocks that open it.
        // opened: the kind written now (null: this process's row). Null: it fits.
        private string? KindProblem(TemplateWorkflow design, string table, OpenedBy? opened)
        {
            if (processCode.SaveFiles(design).FirstOrDefault(f => f.Name == DataCode.RecordFile(table)) is { } record
                && DataCode.IsOpenedRecord(record.Lines) != (opened is not null))
                return opened is null
                    ? Text.Of("pageDesigner.tableTakesOpened", new { table, file = record.Shown })
                    : Text.Of("pageDesigner.tableHoldsOwnRow", new { table, file = record.Shown });
            if (opened is not null && processCode.PostWorkWrites(design).FirstOrDefault(w => w.Table == table && w.OpenedBy is not null && w.OpenedBy != opened.Dropdown)
                is { } other)
            {
                var label = design.TemplateWorkflowFields.FirstOrDefault(f => !f.Isdeleted && f.Parentfieldid is null && f.Code == other.OpenedBy)?.Label ?? other.OpenedBy;
                return Text.Of("pageDesigner.tableTakesOtherDropdown", new { table, dropdown = label, place = $"{other.Shown}:{other.Line}" });
            }
            return null;
        }

        // The steps given, each one of this process's (once each, in the order given).
        private static (List<TemplateWorkflowStep> Steps, string? Error) StepsOf(TemplateWorkflow design, IEnumerable<Guid> ids)
        {
            var steps = new List<TemplateWorkflowStep>();
            foreach (var id in ids.Distinct())
            {
                if (design.TemplateWorkflowSteps.FirstOrDefault(s => s.Id == id) is not { } step)
                    return (steps, Text.Of("pageDesigner.stepNotInProcess"));
                steps.Add(step);
            }
            return (steps, null);
        }

        // Whether a column of this process's row can be written in the Post-work of these steps by source - before anything is
        // written: the record class's name is free, on each step the column is written from one field or one ready value, and each
        // step's Post-work is one the designer can find (never a second [StepExit] for a step - the developer adds the lines, saving
        // the way the table's record file does). Null: it can.
        private string? CheckRow(TemplateWorkflow design, IReadOnlyList<DataModelInfo> ownModels, string table, string column, IReadOnlyList<TemplateWorkflowStep> steps,
            RowSource source, OpenedBy? opened = null)
        {
            if (ownModels.Any(m => m.Type.Name == DataCode.RecordFile(table)))
                return Text.Of("pageDesigner.recordClassClash", new { table, className = DataCode.RecordFile(table) });
            if (GridRowsProblem(design, table) is string gridRows)
                return gridRows;
            var writes = processCode.PostWorkWrites(design).Where(w => w.Table == table).ToList();
            foreach (var step in steps)
            {
                if (writes.FirstOrDefault(w => w.StepId == step.Id && w.Column == column && !source.Owns(w)) is { } taken)
                {
                    if (taken.Value is string value)
                        return Text.Of("pageDesigner.columnGetsValue", new { column = $"{table}.{column}", value = ReadyValues.Words(value), step = step.Name, place = $"{taken.Shown}:{taken.Line}" });
                    var label = design.TemplateWorkflowFields.FirstOrDefault(f => !f.Isdeleted && f.Parentfieldid is null && f.Code == taken.Field)?.Label ?? taken.Field;
                    return Text.Of("pageDesigner.columnWrittenFrom", new { column = $"{table}.{column}", field = label, step = step.Name, place = $"{taken.Shown}:{taken.Line}" });
                }
                if (catalog.HasStepCode(step.Id, exit: true) && processCode.FindStepCode(step.Id, exit: true) is null)
                {
                    var row = DataCode.RowVariable(table);
                    var record = processCode.SaveFiles(design).FirstOrDefault(f => f.Name == DataCode.RecordFile(table));
                    var block = DataCode.PostWorkBlock(table, row, [source.Line(row)], record is not null && DataCode.SavesASentence(record.Lines), opened: opened);
                    return Text.Of("pageDesigner.postWorkNotFound", new { step = step.Name, id = step.Id }) + "\n"
                        + string.Join("\n", block);
                }
            }
            return null;
        }

        // Writes a column of this process's row in the Post-work of these steps by source, once CheckRow passed: each chosen step's
        // Post-work gets the line in its block for the table (the block, and the step's file, written the first time, saving the way
        // the record file there does); a step no longer chosen loses the line the designer wrote (IProcessCodeWriter.WritePostWork);
        // Saves/<Table>Record.cs - Open and Save, the shared part - is written the first time (DataCode.Record, WriteRecord), and
        // one written before loses the column's reminder and gets its check when the column is required and Save has none (a column
        // added to the table after the file was written; IProcessCodeWriter.AddRecordCheck) - and, of an earlier shape and saved as it
        // is, is brought to the present one with the code using it (IProcessCodeWriter.UpgradeRecord). The binding is the code: the steps are
        // read from it. A step added to the flow later gets no line by itself. When something was written, the first chosen step's
        // Post-work is what opens in the editor (WriteDone.Open, AfterBindingAsync).
        private WriteDone WriteRow(TemplateWorkflow fresh, DataModelInfo model, System.Reflection.PropertyInfo column, IReadOnlyList<TemplateWorkflowStep> steps,
            RowSource source, Opening? opening = null)
        {
            var table = model.Type.Name;
            // The steps' Post-work first (all of it or nothing): the line added where the step is newly chosen, taken out where it
            // no longer is.
            var current = processCode.PostWorkWrites(fresh)
                .Where(w => w.Table == table && w.Column == column.Name && source.Owns(w)).Select(w => w.StepId).ToHashSet();
            var chosen = steps.Select(s => s.Id).ToHashSet();
            IReadOnlyList<string> Lines(string row) => [source.Line(row)];
            var changes = steps.Where(s => !current.Contains(s.Id)).Select(s => new PostWorkChange(s, table, source.Field, Lines, null, source.Value, Opened: opening?.By))
                .Concat(current.Where(id => !chosen.Contains(id))
                    .Select(id => new PostWorkChange(fresh.TemplateWorkflowSteps.First(s => s.Id == id), table, source.Field, null, column.Name, source.Value)))
                .ToList();
            var result = processCode.WritePostWork(fresh, changes);
            if (result.Error is not null)
                return new WriteDone(result.Error, []);
            if (chosen.Count == 0)
                return new WriteDone(null, result.Left);
            // The Dropdown that chooses the record: its choices made to open any record (2026-12-05), while still as written.
            if (opening?.Choices is { } choices && !processCode.ReplaceProcessFile(choices.Path, choices.Was, choices.Now))
                return new WriteDone(Text.Of("pageDesigner.choicesChangedMeanwhile", new { file = Path.GetFileName(choices.Path) }),
                    result.Left);
            // Then the shared part: Saves/<Table>Record.cs, its Open and Save (a column written on a step has no reminder in it, and
            // a required one its check).
            var wrote = changes.Count > 0;
            var recordFile = $"Saves/{DataCode.RecordFile(table)}.cs";
            if (processCode.SaveFiles(fresh).FirstOrDefault(f => f.Name == DataCode.RecordFile(table)) is { } record)
            {
                // Saved as it is (no step added or taken off) while the record file is of an earlier shape - its Save answers the
                // sentence, or its Open does not give one press one row (before 2026-12-02): it and the code using it are brought to the
                // present shape in one write, nothing deleted and nothing left that does not compile (owner's requests 2026-12-02) - or
                // nothing changes, the lines to change named.
                if (changes.Count == 0 && !DataCode.IsPresentRecord(record.Lines))
                {
                    var upgrade = processCode.UpgradeRecord(fresh, table);
                    if (upgrade.Error is string upgradeError)
                        return new WriteDone(upgradeError, result.Left);
                    wrote |= upgrade.Done;
                }
                if (DataCode.RequiredCheck(model, column.Name, "row") is not null)
                {
                    var check = processCode.AddRecordCheck(fresh, table, column.Name, (row, sentence) => DataCode.RequiredCheck(model, column.Name, row, sentence)!);
                    if (check.Error is string checkError)
                        return new WriteDone(Text.Of("pageDesigner.postWorkWrittenNotFile", new { file = recordFile, error = checkError }), result.Left);
                    wrote |= check.Added;
                }
                wrote |= processCode.RemoveLines(record.Path, [DataCode.RecordReminder(column.Name)]) > 0;
            }
            else
            {
                var bound = processCode.PostWorkWrites(fresh).Where(w => w.Table == table).Select(w => w.Column).ToHashSet();
                // How the record file names the table's class: another process's or a shared table's by its full name (DataTableInfo.TypeName).
                var type = CompiledOf(fresh.Id)?.DataModels.Any(m => m.Type == model.Type) == true ? table : "global::" + model.Type.FullName;
                var written = processCode.WriteRecord(fresh, table, names => opening is null
                    ? DataCode.Record(names, model, bound)
                    : DataCode.OpenedRecord(names, model, type, bound));
                if (written.Error is string error)
                    return new WriteDone(Text.Of("pageDesigner.postWorkWrittenNotFile", new { file = recordFile, error }), []);
                wrote = true;
            }
            // What opens in the editor when something was written: the first chosen step's Post-work, at the line.
            var open = wrote
                ? processCode.PostWorkWrites(fresh).FirstOrDefault(w => w.StepId == steps[0].Id && w.Table == table && w.Column == column.Name && source.Owns(w))
                : null;
            return new WriteDone(null, result.Left, open);
        }

        // After a field's "Write to a table" code was written: with this process's row, the first chosen step's Post-work opens in the
        // editor given at the field's line, as "+ New table" opens its class - only when something was written, and only where code
        // is written (the editors of a development machine). Then the designer gets the process again, with what opened (OpenedCode)
        // and the lines left for the developer (CodeToFix).
        private async Task<ServiceResult<PageDesignDto>> AfterBindingAsync(WriteDone? done, string? editor, Guid templateId, Guid? stepId)
        {
            string? opened = null;
            if (done?.Open is { } place && editor is not null && codeEditors.Available.Contains(editor))
            {
                if (codeEditors.Open(editor, place.Path, place.Line) is string problem)
                    return Fail(Text.Of("pageDesigner.writtenNotOpened", new { file = place.Shown, problem }));
                opened = place.Shown;
            }
            var answer = await BuildAsync(templateId, stepId);
            if (answer.Issuccess)
            {
                answer.Data.OpenedCode = opened;
                answer.Data.CodeToFix = done?.Left.ToList() ?? [];
            }
            return answer;
        }

        // Right click on a field → "Write to a table…" (2026-12-01): an existing field written to a column of this process's row in
        // the Post-work of the steps ticked - the same code as when a field is added with it (PrepareWrite); a step no longer ticked
        // loses the line the designer wrote, and lines of it changed by hand are named (CodeToFix).
        public async Task<ServiceResult<PageDesignDto>> WriteFieldAsync(Guid fieldId, Guid? stepId, WriteToRequest request)
        {
            var field = await fieldRepository.GetByIdAsync(fieldId);
            if (field is null || field.Isdeleted)
                return Fail(Text.Of("common.fieldNotFound"), HttpStatusCode.NotFound);
            if (field.Parentfieldid is not null)
                return Fail(Text.Of("pageDesigner.gridColumnWithGrid"));
            if (field.Datatype == FieldDataTypes.Table)
                return Fail(Text.Of("pageDesigner.gridRowsOwnWrite"));
            var design = await templateRepository.GetDesignAsync(field.Templateworkflowid);
            if (design is null || design.Isdeleted)
                return Fail(Text.Of("common.processNotFound"), HttpStatusCode.NotFound);
            var (picksFrom, person) = PicksFrom(design, field);
            var (error, save) = PrepareWrite(design, request, field.Datatype, null, null, null, field, picksFrom, person);
            if (error is not null || save is null)
                return Fail(error ?? Text.Of("pageDesigner.chooseTableAndColumn"));
            var done = save(design, field);
            if (done.Error is string saveError)
                return Fail(saveError);
            return await AfterBindingAsync(done, request.Editor, design.Id, stepId);
        }

        // Right click on a grid → "Write to a table…" (SDK 1.18, plan "Many rows from one form" phase 2): the grid's rows written to
        // one of this process's tables in the Post-work of the steps ticked, one table row per grid row - the table row's Id is the
        // grid row's Id, the table's reference to WorkflowInstance says whose rows they are. Each grid column chosen goes into a
        // table column by the rules a field follows (FitProblem); a step ticked gets the loop (DataCode.RowsBlock) or the new
        // columns' lines in it, a column no longer chosen loses its lines, a step no longer ticked its loop - while as written
        // (StepCode). Saves/<Table>Rows.cs is written the first time (DataCode.Rows), and gets a required column's check later
        // (AddRowsCheck); the grid's row class gets its [RowId] (WriteFormData). The binding is the code (PostWorkWrites).
        public async Task<ServiceResult<PageDesignDto>> WriteGridAsync(Guid gridId, Guid? stepId, WriteGridRequest request)
        {
            if (!processCode.Enabled)
                return Fail(Text.Of("common.devOnlyData"), HttpStatusCode.NotFound);
            var grid = await fieldRepository.GetByIdAsync(gridId);
            if (grid is null || grid.Isdeleted || grid.Datatype != FieldDataTypes.Table || grid.Parentfieldid is not null)
                return Fail(Text.Of("pageDesigner.gridNotFound"), HttpStatusCode.NotFound);
            var design = await templateRepository.GetDesignAsync(grid.Templateworkflowid);
            if (design is null || design.Isdeleted)
                return Fail(Text.Of("common.processNotFound"), HttpStatusCode.NotFound);
            var compiled = CompiledOf(design.Id);
            if (compiled?.DataModels.FirstOrDefault(m => m.Type.Name.Equals(request.Table, StringComparison.OrdinalIgnoreCase)) is not { } model)
                return Fail(Text.Of("pageDesigner.chooseOwnTable"));
            var table = model.Type.Name;
            // Whose rows these are: the table's reference to WorkflowInstance (the sentence says how to add it).
            if (DataCode.InstanceReference(model) is not { } instance)
                return Fail(DataCode.ProcessRowProblem(model)!);
            if (compiled.DataModels.Any(m => m.Type.Name == DataCode.RowsFile(table)))
                return Fail(Text.Of("pageDesigner.rowsClassClash", new { table, className = DataCode.RowsFile(table) }));
            // One table, one kind of rows: not this process's one row, a row on one action, or another grid's rows.
            var saves = processCode.SaveFiles(design);
            if (saves.FirstOrDefault(f => f.Name == DataCode.RecordFile(table) || f.Name.StartsWith("Save" + table + "On", StringComparison.Ordinal)
                    || f.Name.StartsWith("Update" + table + "OfProcessOn", StringComparison.Ordinal)) is { } single)
                return Fail(Text.Of("pageDesigner.tableHoldsOtherRows", new { table, file = single.Shown }));
            var writes = processCode.PostWorkWrites(design);
            var others = writes.Where(w => w.Table == table && w.Column == "Id" && w.Field is string g && DataCode.GridColumnOf(g) is null && g != grid.Code)
                .Select(w => w.Field!)
                .Concat(saves.Where(f => f.Name == DataCode.RowsFile(table)).Select(f => DataCode.RowsGridOf(f.Lines)).OfType<string>().Where(g => g != grid.Code));
            if (others.FirstOrDefault() is string other)
            {
                // The rows file of a grid deleted since: it is the developer's, so it is named, never deleted by the designer.
                if (design.TemplateWorkflowFields.FirstOrDefault(f => !f.Isdeleted && f.Parentfieldid is null && f.Code == other)?.Label is not string label)
                    return Fail(Text.Of("pageDesigner.rowsFileOfDeletedGrid", new { file = $"Saves/{DataCode.RowsFile(table)}.cs", grid = other, table }));
                return Fail(Text.Of("pageDesigner.tableTakesOtherGrid", new { table, grid = label }));
            }
            var columns = design.TemplateWorkflowFields.Where(f => !f.Isdeleted && f.Parentfieldid == grid.Id).ToList();
            if (columns.Any(c => c.Code == DataCode.RowIdProperty))
                return Fail(Text.Of("pageDesigner.gridHasRowIdColumn", new { grid = grid.Label, name = DataCode.RowIdProperty }));

            // Each grid column into the table column chosen for it (none: not written).
            var mapped = new List<(TemplateWorkflowField Column, System.Reflection.PropertyInfo Into)>();
            foreach (var item in request.Columns ?? [])
            {
                if (string.IsNullOrWhiteSpace(item.Column))
                    continue;
                if (columns.FirstOrDefault(c => c.Id == item.ColumnId) is not { } column)
                    return Fail(Text.Of("pageDesigner.gridColumnNotFound", new { grid = grid.Label }));
                if (model.Columns.FirstOrDefault(c => c.Name.Equals(item.Column, StringComparison.OrdinalIgnoreCase)) is not { } into || into.Name == "Id")
                    return Fail(Text.Of("pageDesigner.gridColumnChooseColumn", new { column = column.Label, table }));
                if (into.Name == instance.Property.Name)
                    return Fail(Text.Of("pageDesigner.processColumnByItself", new { column = $"{table}.{into.Name}" }));
                if (mapped.FirstOrDefault(m => m.Into.Name == into.Name) is { Column: { } twice })
                    return Fail(Text.Of("pageDesigner.columnFromTwo", new { column = $"{table}.{into.Name}", first = twice.Label, second = column.Label }));
                var (picksFrom, person) = PicksFrom(design, column);
                if (FitProblem(model, into, column.Datatype, picksFrom, person) is string misfit)
                    return Fail(Text.Of("pageDesigner.gridColumnProblem", new { column = column.Label, problem = misfit }));
                mapped.Add((column, into));
            }
            var (steps, stepError) = StepsOf(design, request.Steps ?? []);
            if (stepError is not null)
                return Fail(stepError);
            var current = writes.Where(w => w.Table == table && w.Field == grid.Code && w.Column == "Id").Select(w => w.StepId).ToHashSet();
            if (steps.Count == 0 && current.Count == 0)
                return Fail(Text.Of("pageDesigner.tickStepsRows"));
            if (steps.Count > 0 && mapped.Count == 0)
                return Fail(Text.Of("pageDesigner.chooseAtLeastOne", new { table, grid = grid.Label }));
            var gridLoop = new PostWorkGrid(grid.Code, grid.Label);
            IReadOnlyList<string> Lines(IEnumerable<(TemplateWorkflowField Column, System.Reflection.PropertyInfo Into)> cells, string row, string gridRow) =>
                cells.Select(c => DataCode.RowsLine(c.Column.Code, c.Column.Datatype, c.Into, row, gridRow)).ToList();
            foreach (var step in steps)
                if (catalog.HasStepCode(step.Id, exit: true) && processCode.FindStepCode(step.Id, exit: true) is null)
                {
                    var row = DataCode.RowVariable(table);
                    var gridRow = DataCode.GridRowVariable(row);
                    return Fail(Text.Of("pageDesigner.postWorkNotFound", new { step = step.Name, id = step.Id }) + "\n"
                        + string.Join("\n", DataCode.RowsBlock(table, grid.Label, grid.Code, row, gridRow, DataCode.NumberName, Lines(mapped, row, gridRow))));
                }

            // The steps' Post-work first (all of it or nothing): on each step ticked, the lines of the columns not written there yet
            // (the loop the first time), then the lines of the columns no longer written as they are; a step no longer ticked loses
            // the loop.
            var chosen = steps.Select(s => s.Id).ToHashSet();
            var changes = new List<PostWorkChange>();
            foreach (var step in steps)
            {
                var there = writes.Where(w => w.StepId == step.Id && w.Table == table).ToList();
                var missing = mapped.Where(m => !there.Any(w => w.Field == DataCode.GridColumn(grid.Code, m.Column.Code) && w.Column == m.Into.Name)).ToList();
                if (missing.Count > 0 || !current.Contains(step.Id))
                    changes.Add(new PostWorkChange(step, table, grid.Code, null, Grid: gridLoop with { Lines = (row, gridRow) => Lines(missing, row, gridRow) }));
                foreach (var column in columns)
                {
                    var cell = DataCode.GridColumn(grid.Code, column.Code);
                    var into = mapped.FirstOrDefault(m => m.Column.Id == column.Id).Into?.Name;
                    foreach (var stale in there.Where(w => w.Field == cell && w.Column != into).Select(w => w.Column).Distinct())
                        changes.Add(new PostWorkChange(step, table, cell, null, stale, Grid: gridLoop));
                }
            }
            foreach (var id in current.Where(id => !chosen.Contains(id)))
                changes.Add(new PostWorkChange(design.TemplateWorkflowSteps.First(s => s.Id == id), table, grid.Code, null, Grid: gridLoop));
            var result = processCode.WritePostWork(design, changes);
            if (result.Error is not null)
                return Fail(result.Error);
            // Then the grid's row class gets its [RowId], and the shared part: Saves/<Table>Rows.cs - written the first time, else a
            // required column written now gets its check and loses its reminder.
            if (processCode.WriteFormData(design, grid.Code) is string formProblem)
                return Fail(Text.Of("pageDesigner.postWorkWrittenNotForm", new { problem = formProblem }));
            var rowsFile = $"Saves/{DataCode.RowsFile(table)}.cs";
            if (saves.FirstOrDefault(f => f.Name == DataCode.RowsFile(table)) is { } rows)
                foreach (var (_, into) in mapped)
                {
                    if (DataCode.RequiredCheck(model, into.Name, "row") is not null)
                    {
                        var check = processCode.AddRowsCheck(design, table, into.Name,
                            (row, number) => DataCode.RequiredCheck(into.Name, Nullable.GetUnderlyingType(into.PropertyType) ?? into.PropertyType, row, number: number)!);
                        if (check.Error is string checkError)
                            return Fail(Text.Of("pageDesigner.postWorkWrittenNotFile", new { file = rowsFile, error = checkError }));
                    }
                    processCode.RemoveLines(rows.Path, [DataCode.RowsReminder(into.Name)]);
                }
            else if (chosen.Count > 0)
            {
                var bound = processCode.PostWorkWrites(design).Where(w => w.Table == table).Select(w => w.Column).ToHashSet();
                if (processCode.WriteRows(design, table, names => DataCode.Rows(names, model, instance, grid.Label, grid.Code, bound)).Error is string error)
                    return Fail(Text.Of("pageDesigner.postWorkWrittenNotFile", new { file = rowsFile, error }));
            }
            // What opens in the editor when something was written: the first ticked step's loop.
            var open = changes.Count > 0 && steps.Count > 0
                ? processCode.PostWorkWrites(design).FirstOrDefault(w => w.StepId == steps[0].Id && w.Table == table && w.Field == grid.Code)
                : null;
            return await AfterBindingAsync(new WriteDone(null, result.Left, open), request.Editor, design.Id, stepId);
        }

        // The table a Reference field's Id is a row of, as its code reads it now: a Dropdown's, the one table its [Lookup] method
        // queries; a person piece's (its [FieldDefault] gives who started or who acts - Person), User. Table null: not a Reference
        // field, or not known - its code reads none or several, or a type that is no table (any Id column then, as before 2026-12-01).
        private (Type? Table, bool Person) PicksFrom(TemplateWorkflow design, TemplateWorkflowField field)
        {
            if (field.Datatype != FieldDataTypes.Reference)
                return (null, false);
            if (processCode.LookupTables(design).TryGetValue(field.Id, out var name))
                return (TableFor(design.Id, name)?.Type, false);
            return processCode.PersonFields(design).ContainsKey(field.Id) ? (typeof(App.Sdk.Tables.User), true) : (null, false);
        }

        // The Tables list → a table's "Write a ready value…" (owner's decision 2026-12-01): a column of this process's row gets the
        // person who started or now, without any field, in the Post-work of the steps given - the same block, record file, safe-edit
        // rules and refusals as a field's (CheckRow, WriteRow); the steps it is written on become these, none takes it off the
        // column. Not the person acting: a timer or a schedule acts too, and their Id is not a person's.
        public async Task<ServiceResult<PageDesignDto>> WriteValueAsync(Guid templateId, Guid? stepId, string table, WriteValueRequest request)
        {
            if (!processCode.Enabled)
                return Fail(Text.Of("common.devOnlyData"), HttpStatusCode.NotFound);
            var design = await templateRepository.GetDesignAsync(templateId);
            if (design is null || design.Isdeleted)
                return Fail(Text.Of("common.processNotFound"), HttpStatusCode.NotFound);
            var compiled = CompiledOf(templateId);
            if (compiled?.DataModels.FirstOrDefault(m => m.Type.Name.Equals(table, StringComparison.OrdinalIgnoreCase)) is not { } model)
                return Fail(Text.Of("pageDesigner.chooseOwnTableShort"));
            if (request.Value is not string value || !ReadyValues.All.Contains(value))
                return Fail(Text.Of("pageDesigner.chooseReadyValue"));
            if (model.Columns.FirstOrDefault(c => c.Name.Equals(request.Column, StringComparison.OrdinalIgnoreCase)) is not { } column)
                return Fail(Text.Of("pageDesigner.chooseColumnOf", new { table = model.Type.Name }));
            if (!ReadyValues.Fits(value, model, column))
                return Fail(ReadyValues.Misfit(value, model, column));
            var (steps, stepError) = StepsOf(design, request.Steps ?? []);
            if (stepError is not null)
                return Fail(stepError);
            var source = new RowSource(null, value, row => DataCode.ValueLine(column.Name, value, row));
            if (steps.Count == 0 && !processCode.PostWorkWrites(design).Any(w => w.Table == model.Type.Name && w.Column == column.Name && source.Owns(w)))
                return Fail(Text.Of("pageDesigner.tickSteps"));
            if (KindProblem(design, model.Type.Name, null) is string kind)
                return Fail(kind);
            if (CheckRow(design, compiled.DataModels, model.Type.Name, column.Name, steps, source) is string problem)
                return Fail(problem);
            var done = WriteRow(design, model, column, steps, source);
            if (done.Error is string error)
                return Fail(error);
            return await AfterBindingAsync(done, request.Editor, templateId, stepId);
        }

        // A file was written: opened in the chosen editor, then the designer gets the process again.
        private async Task<ServiceResult<PageDesignDto>> AfterWriteAsync(ConditionFileResult written, string? editor, Guid templateId, Guid? stepId)
        {
            if (written.Error is string error)
                return Fail(error);
            if (editor is not null && codeEditors.Available.Contains(editor) && codeEditors.Open(editor, written.Path!) is string problem)
                return Fail(Text.Of("pageDesigner.writtenNotOpened", new { file = written.Path, problem }));
            return await BuildAsync(templateId, stepId);
        }

        // The process's tables: the classes on disk (written, maybe not compiled yet) and the compiled ones.
        private List<ProcessTableDto> TablesOf(TemplateWorkflow design)
        {
            var compiled = catalog.Processes.FirstOrDefault(p => p.TemplateId == design.Id)?.DataModels ?? [];
            var tables = processCode.CodeFiles(design).Where(f => f.Kind == ProcessCodeKinds.Table)
                .Select(f => new ProcessTableDto { Name = f.Name, Path = f.Path })
                .ToList();
            foreach (var model in compiled.Where(m => tables.All(t => t.Name != m.Type.Name)))
                tables.Add(new ProcessTableDto { Name = model.Type.Name });
            foreach (var table in tables)
                if (compiled.FirstOrDefault(m => m.Type.Name == table.Name) is { } model)
                {
                    table.IsCreated = true;
                    table.ColumnCount = model.Columns.Count;
                    table.Warnings = dataWarnings.ForModel(model.ModelId).ToList();
                }
            return tables.OrderBy(t => t.Name).ToList();
        }

        private static string Pascal(string? name)
        {
            var text = name?.Trim() ?? string.Empty;
            return text.Length == 0 ? text : char.ToUpperInvariant(text[0]) + text[1..];
        }

        // The form or process class (written first when the process has no code yet), or a command by name.
        public async Task<ServiceResult> OpenCodeAsync(Guid templateId, OpenCodeRequest request)
        {
            if (request.Editor is not string editor || !codeEditors.Available.Contains(editor))
                return ServiceResult.Fail(Text.Of("common.chooseEditor"));
            // A place of the "Go to code" list: only a file of the process code, at its line.
            if (request.Path is string place)
                return !processCode.IsProcessFile(place)
                    ? ServiceResult.Fail(Text.Of("pageDesigner.onlyOwnFiles"), HttpStatusCode.NotFound)
                    : codeEditors.Open(editor, place, request.Line) is string trouble ? ServiceResult.Fail(trouble) : ServiceResult.Success(HttpStatusCode.NoContent);
            var design = await templateRepository.GetDesignAsync(templateId);
            if (design is null || design.Isdeleted)
                return ServiceResult.Fail(Text.Of("common.processNotFound"), HttpStatusCode.NotFound);
            string? path;
            if (request.Kind is ProcessCodeKinds.FormData or ProcessCodeKinds.Process)
            {
                var file = processCode.EnsureProcessFile(design, request.Kind);
                if (file.Error is string error)
                    return ServiceResult.Fail(error);
                path = file.Path;
            }
            else
                path = processCode.CodeFiles(design)
                    .FirstOrDefault(f => f.Kind == request.Kind && f.Name.Equals(request.Name, StringComparison.OrdinalIgnoreCase))?.Path;
            if (path is null)
                return ServiceResult.Fail(Text.Of("pageDesigner.fileNotFound"), HttpStatusCode.NotFound);
            return codeEditors.Open(editor, path) is string problem ? ServiceResult.Fail(problem) : ServiceResult.Success(HttpStatusCode.NoContent);
        }

        // ---- Data dropped on the page (a table from the Data panel) ---------------------------------

        // "Pick one record": a Reference field (+ the fields its columns fill), the form class, and the
        // field's [Lookup] in Fields/<Code>.cs (written once). The page places the new fields itself.
        public Task<ServiceResult<PageDesignDto>> AddPickerAsync(Guid templateId, Guid? stepId, AddPickerRequest request) =>
            PickerAsync(templateId, stepId, request, null);

        // A grid's Dropdown column (2026-12-04): the same as a Dropdown, made a column of the grid - a record chosen in each row,
        // its Id kept - with its choices in Fields/<Grid><Column>.cs (ProcessCodeNames.Column). It fills no other field and is
        // written to a table by itself (the grid's own Write to a table… writes its columns, SDK 1.18), so neither is taken.
        public async Task<ServiceResult<PageDesignDto>> AddColumnPickerAsync(Guid gridId, Guid? stepId, AddPickerRequest request)
        {
            var grid = await fieldRepository.GetByIdAsync(gridId);
            if (grid is null || grid.Isdeleted || grid.Datatype != FieldDataTypes.Table)
                return Fail(Text.Of("pageDesigner.gridNotFound"), HttpStatusCode.NotFound);
            if (request.Fills is { Count: > 0 } || request.Write is not null)
                return Fail(Text.Of("pageDesigner.gridDropdownNoFill"));
            return await PickerAsync(grid.Templateworkflowid, stepId, request, grid);
        }

        // grid: the new field is a column of that grid (AddColumnPickerAsync), else a top-level field.
        private async Task<ServiceResult<PageDesignDto>> PickerAsync(Guid templateId, Guid? stepId, AddPickerRequest request, TemplateWorkflowField? grid)
        {
            if (!processCode.Enabled)
                return Fail(Text.Of("common.devOnlyData"), HttpStatusCode.NotFound);
            var design = await templateRepository.GetDesignAsync(templateId);
            if (design is null || design.Isdeleted)
                return Fail(Text.Of("common.processNotFound"), HttpStatusCode.NotFound);
            if (TableFor(templateId, request.Table) is not { HasId: true } table)
                return Fail(Text.Of("pageDesigner.chooseTableWithId"));
            var text = (request.TextColumns ?? []).Select(table.Column).ToList();
            if (text.Count == 0 || text.Any(c => c is not { IsText: true }))
                return Fail(Text.Of("pageDesigner.chooseTextColumns"));

            var top = design.TemplateWorkflowFields.Where(f => !f.Isdeleted && f.Parentfieldid is null).ToList();
            var targets = new List<(string Column, Guid? FieldId, string? NewLabel, string Type)>();
            foreach (var fill in request.Fills ?? [])
            {
                if (table.Column(fill.Column) is not { FieldType: string type } column)
                    return Fail(Text.Of("pageDesigner.cannotFill", new { column = fill.Column }));
                if (fill.FieldId is Guid id)
                {
                    var existing = top.FirstOrDefault(f => f.Id == id);
                    if (existing is null)
                        return Fail(Text.Of("pageDesigner.fillFieldNotFound"));
                    if (existing.Datatype != type)
                        return Fail(Text.Of("pageDesigner.fillsType", new { column = column.Name, type }));
                }
                targets.Add((column.Name, fill.FieldId, fill.NewLabel, type));
            }

            var (writeError, save) = PrepareWrite(design, request.Write, FieldDataTypes.Reference, null, null, null, picksFrom: table.Type);
            if (writeError is not null)
                return Fail(writeError);

            var label = string.IsNullOrWhiteSpace(request.Label) ? table.Name : request.Label.Trim();
            var siblings = grid is null ? top : design.TemplateWorkflowFields.Where(f => !f.Isdeleted && f.Parentfieldid == grid.Id).ToList();
            var picker = await NewFieldAsync(templateId, label, FieldDataTypes.Reference, grid?.Id, siblings);
            var fills = new List<(string Column, string FieldCode)>();
            foreach (var target in targets)
            {
                var field = target.FieldId is Guid id
                    ? top.First(f => f.Id == id)
                    : await NewFieldAsync(templateId, string.IsNullOrWhiteSpace(target.NewLabel) ? target.Column : target.NewLabel, target.Type, null, top);
                fills.Add((target.Column, field.Code));
            }
            await unitOfWork.SaveChangesAsync();

            var fresh = (await templateRepository.GetDesignAsync(templateId))!;
            if (processCode.WriteFormData(fresh) is string problem)
                return Fail(Text.Of("pageDesigner.formClassNotWritten", new { problem }));
            var written = processCode.WriteProcessFile(fresh, ProcessCodeFolders.Fields, grid is null ? picker.Code : ProcessCodeNames.Column(grid.Code, picker.Code),
                names => DataCode.Picker(names, table, picker.Id, picker.Label, text.Select(c => c!.Name).ToList(), fills, grid?.Label));
            if (written.Error is string error)
                return Fail(Text.Of("pageDesigner.codeNotWritten", new { error }));
            var done = save?.Invoke(fresh, picker);
            if (done?.Error is string saveError)
                return Fail(Text.Of("pageDesigner.saveCodeNotWritten", new { error = saveError }));
            return await AfterBindingAsync(done, request.Write?.Editor, templateId, stepId);
        }

        // A record-picking field made before read-only values existed: its [FieldDefault] in
        // Fields/<Code>Value.cs (written once). The table is the one the field is named after.
        public async Task<ServiceResult<PageDesignDto>> AddFieldDefaultAsync(Guid fieldId, Guid? stepId)
        {
            if (!processCode.Enabled)
                return Fail(Text.Of("common.devOnlyCode"), HttpStatusCode.NotFound);
            var field = await fieldRepository.GetByIdAsync(fieldId);
            if (field is null || field.Isdeleted || field.Datatype != FieldDataTypes.Reference)
                return Fail(Text.Of("pageDesigner.onlyPickerValue"));
            if (field.Parentfieldid is not null)
                return Fail(Text.Of("pageDesigner.gridColumnNoValue"));
            var design = (await templateRepository.GetDesignAsync(field.Templateworkflowid))!;
            if (processCode.CodeFiles(design).Any(f => f.Kind == ProcessCodeKinds.FieldDefault && Guid.TryParse(f.Name, out var id) && id == fieldId))
                return Fail(Text.Of("pageDesigner.hasValueCode", new { field = field.Label }));
            var name = new string(field.Code.TakeWhile(char.IsLetter).ToArray());
            var process = field.Templateworkflowid;
            if ((TableFor(process, field.Code) ?? TableFor(process, field.Label) ?? TableFor(process, name)) is not { HasId: true } table)
                return Fail(Text.Of("pageDesigner.noTableLike", new { field = field.Label }));
            var written = processCode.WriteProcessFile(design, ProcessCodeFolders.Fields, field.Code + "Value",
                names => DataCode.Value(names, table, field.Id, field.Label, DataCatalog.DefaultText(table)));
            return written.Error is string error ? Fail(error) : await BuildAsync(field.Templateworkflowid, stepId);
        }

        // An input dropped on the page ("Add" list): its field, and when its value comes from a table (or a
        // person), the code that writes it - the field is then read-only on every step (the server writes it). A person piece
        // (Started by, Acting person; owner's request 2026-12-02) is the one Reference field made here: the person themself
        // (DataCatalog.People.Itself) of who started or who acts - a Dropdown is made by its own dialog (AddPickerAsync).
        public async Task<ServiceResult<PageDesignDto>> AddInputAsync(Guid templateId, Guid? stepId, AddInputRequest request)
        {
            var design = await templateRepository.GetDesignAsync(templateId);
            if (design is null || design.Isdeleted)
                return Fail(Text.Of("common.processNotFound"), HttpStatusCode.NotFound);
            var type = request.DataType ?? string.Empty;
            var piece = type == FieldDataTypes.Reference && request.Read?.Person is string pieceOf && DataCatalog.People.Pieces.Contains(pieceOf)
                && string.Equals(request.Read.Column, DataCatalog.People.Itself, StringComparison.OrdinalIgnoreCase);
            if (!FieldDataTypes.All.Contains(type) || (type == FieldDataTypes.Reference && !piece))
                return Fail(Text.Of("pageDesigner.chooseValueType"));
            if (string.IsNullOrWhiteSpace(request.Label))
                return Fail(Text.Of("pageDesigner.writeLabel"));

            // Where the value comes from (checked before anything is saved).
            Func<ProcessClassNames, TemplateWorkflowField, string>? code = null;
            string? readFilterColumn = null, readFilterBy = null;
            if (request.Read is { } read)
            {
                if (!processCode.Enabled)
                    return Fail(Text.Of("common.devOnlyData"), HttpStatusCode.NotFound);
                if (type == FieldDataTypes.Table)
                    return Fail(Text.Of("pageDesigner.gridNotFilled"));
                var clr = FieldDataTypes.ClrType(type);
                if (read.Person is string who)
                {
                    // A person piece is who started or who acts, never a field's chosen person (a field's code may read the same).
                    var chosenField = piece ? null : design.TemplateWorkflowFields.FirstOrDefault(f => !f.Isdeleted && f.Parentfieldid is null
                        && f.Datatype == FieldDataTypes.Reference && f.Code.Equals(who, StringComparison.OrdinalIgnoreCase));
                    if (!DataCatalog.People.All.Contains(who) && chosenField is null)
                        return Fail(Text.Of("pageDesigner.chooseWhose"));
                    var person = chosenField?.Code ?? who;
                    if (DataCatalog.PersonColumns.FirstOrDefault(c => c.Name.Equals(read.Column, StringComparison.OrdinalIgnoreCase) && c.FieldType == type) is not { } personColumn)
                        return Fail(Text.Of("pageDesigner.choosePersonPart"));
                    // Who acts and a chosen person change during the request: written again on every step. Started by is written once.
                    var refresh = piece ? person == DataCatalog.People.Actor : person == DataCatalog.People.Actor || chosenField is not null || read.Refresh;
                    code = (names, field) => DataCode.PersonValue(names, person, field.Id, field.Label, personColumn, clr, refresh);
                }
                else
                {
                    if (TableFor(templateId, read.Table) is not { } table)
                        return Fail(Text.Of("pageDesigner.chooseReadTable"));
                    if (table.Column(read.Column) is not { } column || column.FieldType != type)
                        return Fail(Text.Of("pageDesigner.chooseTypedColumn", new { type, table = table.Name }));
                    // A product table's "first row" is any row (whose position?): it is read by a person or a field.
                    if (!table.IsOwn && string.IsNullOrWhiteSpace(read.FilterColumn))
                        return Fail(Text.Of("pageDesigner.chooseWhichRow", new { table = table.Name }));
                    string? filterColumn = null, filterBy = null;
                    if (!string.IsNullOrWhiteSpace(read.FilterColumn))
                    {
                        if (table.Column(read.FilterColumn) is not { IsGuid: true } by)
                            return Fail(Text.Of("pageDesigner.rowFoundById"));
                        var byField = design.TemplateWorkflowFields.FirstOrDefault(f => !f.Isdeleted && f.Parentfieldid is null
                            && f.Datatype == FieldDataTypes.Reference && f.Code.Equals(read.FilterBy, StringComparison.OrdinalIgnoreCase));
                        filterBy = read.FilterBy is "Initiator" or "Actor" ? read.FilterBy : byField?.Code;
                        if (filterBy is null)
                            return Fail(Text.Of("pageDesigner.findRowBy"));
                        filterColumn = by.Name;
                    }
                    code = (names, field) => DataCode.ColumnValue(names, table, field.Id, field.Label, column.Name, clr, filterColumn, filterBy, read.Refresh);
                    (readFilterColumn, readFilterBy) = (filterColumn, filterBy);
                }
            }
            // A person piece holds a User's Id: written only into a column that points to User, as a Dropdown of people is.
            var (writeError, save) = PrepareWrite(design, request.Write, type, request.Read, readFilterColumn, readFilterBy,
                picksFrom: piece ? typeof(App.Sdk.Tables.User) : null, person: piece);
            if (writeError is not null)
                return Fail(writeError);

            var top = design.TemplateWorkflowFields.Where(f => !f.Isdeleted && f.Parentfieldid is null).ToList();
            var made = await NewFieldAsync(templateId, request.Label, type, null, top, code is null ? null : FieldModes.ReadOnly);
            await unitOfWork.SaveChangesAsync();
            var fresh = (await templateRepository.GetDesignAsync(templateId))!;
            if (processCode.Enabled && processCode.WriteFormData(fresh) is string problem)
                return Fail(Text.Of("pageDesigner.formClassNotWritten", new { problem }));
            if (code is not null)
            {
                var written = processCode.WriteProcessFile(fresh, ProcessCodeFolders.Fields, made.Code, names => code(names, made));
                if (written.Error is string error)
                    return Fail(Text.Of("pageDesigner.codeNotWritten", new { error }));
            }
            var done = save?.Invoke(fresh, made);
            if (done?.Error is string saveError)
                return Fail(Text.Of("pageDesigner.saveCodeNotWritten", new { error = saveError }));
            return await AfterBindingAsync(done, request.Write?.Editor, templateId, stepId);
        }

        // "Go to code": where the field shows up - its C#, its form property, its place on the page being
        // edited (or the default page it uses), the page's script and style.
        public async Task<ServiceResult<List<FieldCodeDto>>> FieldCodeAsync(Guid fieldId, Guid? stepId)
        {
            var field = await fieldRepository.GetByIdAsync(fieldId);
            if (field is null || field.Isdeleted)
                return ServiceResult<List<FieldCodeDto>>.Fail(Text.Of("common.fieldNotFound"), HttpStatusCode.NotFound);
            var design = (await templateRepository.GetDesignAsync(field.Templateworkflowid))!;
            var page = pages.Find(design.Id, stepId);
            // A grid's column written to a table (SDK 1.18): each line of the grid's loops that writes it, first.
            var cells = design.TemplateWorkflowFields.FirstOrDefault(f => f.Id == field.Parentfieldid) is { } grid
                ? processCode.PostWorkWrites(design).Where(w => w.Field == DataCode.GridColumn(grid.Code, field.Code))
                    .Select(w => new FieldCodeDto { Kind = "Write", File = w.Shown, Path = w.Path, Line = w.Line })
                : [];
            return ServiceResult<List<FieldCodeDto>>.Success(cells.Concat(processCode.FieldLocations(design, field.Id, field.Code, page?.Folder)
                .Select(l => new FieldCodeDto { Kind = l.Kind, File = l.File, Path = l.Path, Line = l.Line }))
                .ToList());
        }

        // A list: Commands/<Name>.cs (written once) answering the chosen columns; the page places
        // <bpm-list command="Name"> itself.
        public async Task<ServiceResult<PageDesignDto>> AddListAsync(Guid templateId, Guid? stepId, AddListRequest request)
        {
            if (!processCode.Enabled)
                return Fail(Text.Of("common.devOnlyData"), HttpStatusCode.NotFound);
            var design = await templateRepository.GetDesignAsync(templateId);
            if (design is null || design.Isdeleted)
                return Fail(Text.Of("common.processNotFound"), HttpStatusCode.NotFound);
            if (TableFor(templateId, request.Table) is not { } table)
                return Fail(Text.Of("pageDesigner.chooseTable"));
            var name = request.Name?.Trim() ?? string.Empty;
            if (!CodeNames.IsIdentifier(name))
                return Fail(Text.Of("pageDesigner.listNameRule"));
            if (processCode.CodeFiles(design).Any(f => f.Kind == ProcessCodeKinds.Command && f.Name.Equals(name, StringComparison.OrdinalIgnoreCase)))
                return Fail(Text.Of("pageDesigner.commandTaken", new { name }));
            var (list, invalid) = ListChoices(design, table, request);
            if (list is null)
                return Fail(invalid!);

            var method = char.ToUpperInvariant(name[0]) + name[1..];
            var written = processCode.WriteProcessFile(design, ProcessCodeFolders.Commands, method,
                names => DataCode.List(names, table, name, list.Columns, list.OrderBy, request.Descending, list.FilterColumn, list.FilterBy, list.Related));
            return written.Error is string error ? Fail(error) : await BuildAsync(templateId, stepId);
        }

        // "Edit list…" (2026-12-06; owner: a list must change after it is added "as if adding it new"): what the list's command shows
        // now, read back from its code while its body is still the designer's (DataCode.ListBody: the table, the columns, the order, the
        // filter; what a row button added to the rows stays as written).
        public async Task<ServiceResult<ListSettingsDto>> ListSettingsAsync(Guid templateId, string command)
        {
            if (!processCode.Enabled)
                return ServiceResult<ListSettingsDto>.Fail(Text.Of("common.devOnlyData"), HttpStatusCode.NotFound);
            var design = await templateRepository.GetDesignAsync(templateId);
            if (design is null || design.Isdeleted)
                return ServiceResult<ListSettingsDto>.Fail(Text.Of("common.processNotFound"), HttpStatusCode.NotFound);
            var (list, table, related, problem) = DesignersList(design, command);
            if (problem is not null)
                return ServiceResult<ListSettingsDto>.Fail(problem);
            return ServiceResult<ListSettingsDto>.Success(new ListSettingsDto
            {
                Table = table!.Name,
                Columns = list!.Columns.ToList(),
                Related = related!.Select(r => new RelatedColumnDto { Column = r.Column, Shows = r.Shows, Name = r.Name }).ToList(),
                OrderBy = list.OrderBy,
                Descending = list.Descending,
                FilterColumn = list.FilterColumn,
                FilterBy = list.FilterBy
            });
        }

        // The list's command written again with the columns, related columns, order and filter chosen - its table, name, attributes (row
        // buttons) and the rows' other members as they are; refused while a row button fills from a value the rows no longer hold. The
        // page's <bpm-list> / <bpm-tree> takes the columns itself.
        public async Task<ServiceResult<PageDesignDto>> EditListAsync(Guid templateId, Guid? stepId, string command, AddListRequest request)
        {
            if (!processCode.Enabled)
                return Fail(Text.Of("common.devOnlyData"), HttpStatusCode.NotFound);
            var design = await templateRepository.GetDesignAsync(templateId);
            if (design is null || design.Isdeleted)
                return Fail(Text.Of("common.processNotFound"), HttpStatusCode.NotFound);
            var (now, table, _, problem) = DesignersList(design, command);
            if (problem is not null)
                return Fail(problem);
            var (list, invalid) = ListChoices(design, table!, request);
            if (list is null)
                return Fail(invalid!);
            // A related column's name is none of what a row button added to the rows ("AbsenceKind = new Reference(...)").
            if (list.Related.FirstOrDefault(r => now!.Extras.Any(e => e.StartsWith(r.Name + " ", StringComparison.OrdinalIgnoreCase))) is { } clash)
                return Fail(Text.Of("pageDesigner.rowsHoldForButton", new { name = clash.Name }));
            var held = now!.Columns.Concat(now.Related.Select(r => r.Name)).ToHashSet(StringComparer.OrdinalIgnoreCase);
            var holds = list.Columns.Concat(list.Related.SelectMany(r => new[] { r.Column, r.Name })).ToHashSet(StringComparer.OrdinalIgnoreCase);
            var taken = now.Filled.FirstOrDefault(f => held.Contains(f.From) && !holds.Contains(f.From));
            if (taken.Button is not null)
                return Fail(Text.Of("pageDesigner.buttonFillsFrom", new { button = taken.Button, column = taken.From }));
            var body = DataCode.ListBody(table!, list.Columns, list.OrderBy, request.Descending, list.FilterColumn, list.FilterBy, now.Extras, list.Related,
                table!.HasDeletedFlag);
            if (!DataCode.SameCode(body, now.Block) && processCode.ReplaceList(now, body) is string error)
                return Fail(error);
            return await BuildAsync(templateId, stepId);
        }

        // A list's command as the designer wrote it: read back, its table and its related columns' tables known, its body still
        // DataCode.ListBody's (white space aside) - the columns without the Id ListBody puts first. Problem: why "Edit list…" cannot change it.
        private (ListQuery? List, DataTableInfo? Table, List<ListRelated>? Related, string? Problem) DesignersList(TemplateWorkflow design, string command)
        {
            var (list, problem) = processCode.ListOf(design, command);
            if (list is null)
                return (null, null, null, problem ?? Text.Of("pageDesigner.noList", new { name = command }));
            var tables = list.Related.Select(r => r.Table).Prepend(list.Table).Select(name => (Name: name, Table: TableFor(design.Id, name))).ToList();
            if (tables.FirstOrDefault(t => t.Table is null) is { Name: not null } unknown)
                return (null, null, null, Text.Of("pageDesigner.listReadsUnknown", new { list = list.Command, table = unknown.Name, place = $"{list.Shown}:{list.Line}" }));
            var table = tables[0].Table!;
            var related = list.Related.Select((r, i) => new ListRelated(r.Name, r.Column, tables[i + 1].Table!, r.Shows)).ToList();
            var columns = table.HasId && list.Columns.FirstOrDefault() == "Id" ? list.Columns.Skip(1).ToList() : list.Columns.ToList();
            if (!DataCode.SameCode(DataCode.ListBody(table, columns, list.OrderBy, list.Descending, list.FilterColumn, list.FilterBy, list.Extras, related,
                    list.HidesRemoved), list.Block))
                return (null, null, null, Text.Of("pageDesigner.listChangedByHand", new { list = list.Command, place = $"{list.Shown}:{list.Line}" }));
            return (list with { Columns = columns }, table, related, null);
        }

        // The columns, related columns, order and filter of a list asked for, checked against its table, by the column names the tables
        // have (Choice null: Problem says why). A related column (2026-12-06) is read by an Id column of the table that points to a table
        // the page can read, under a name of its own. FilterBy: the person who started (Initiator), the person acting (Actor) or a Dropdown
        // of the form (its code).
        private (ListChoice? Choice, string? Problem) ListChoices(TemplateWorkflow design, DataTableInfo table, AddListRequest request)
        {
            var columns = (request.Columns ?? []).Select(table.Column).ToList();
            if (columns.Count + (request.Related?.Count ?? 0) == 0 || columns.Any(c => c is null))
                return (null, Text.Of("pageDesigner.chooseListColumns"));
            var order = request.OrderBy is null ? null : table.Column(request.OrderBy);
            if (request.OrderBy is not null && order is null)
                return (null, Text.Of("pageDesigner.orderColumnNotFound"));
            var names = columns.Select(c => c!.Name).ToList();
            var related = new List<ListRelated>();
            var model = ModelOf(table);
            foreach (var asked in request.Related ?? [])
            {
                var column = asked.Column is null ? null : table.Column(asked.Column);
                var target = column is null ? null : model?.References.FirstOrDefault(r => r.Property.Name == column.Name)?.Target;
                if (target is null || TableFor(design.Id, target.Name) is not { } points || points.Type != target)
                    return (null, Text.Of("pageDesigner.relatedNoTable", new { column = asked.Column }));
                if (asked.Shows is null || points.Column(asked.Shows) is not { } shows)
                    return (null, Text.Of("pageDesigner.tableHasNoColumn", new { table = points.Name, column = asked.Shows }));
                var name = asked.Name?.Trim() ?? string.Empty;
                if (!CodeNames.IsIdentifier(name))
                    return (null, Text.Of("pageDesigner.relatedNameRule", new { name }));
                if (table.Column(name) is not null || related.Any(r => r.Name.Equals(name, StringComparison.OrdinalIgnoreCase)))
                    return (null, Text.Of("pageDesigner.rowsHoldName", new { name }));
                related.Add(new ListRelated(name, column!.Name, points, shows.Name));
            }
            if (string.IsNullOrWhiteSpace(request.FilterColumn))
                return (new ListChoice(names, related, order?.Name, null, null), null);
            if (table.Column(request.FilterColumn) is not { IsGuid: true } filtered)
                return (null, Text.Of("pageDesigner.listFilterById"));
            var filterBy = request.FilterBy is "Initiator" or "Actor" ? request.FilterBy : FilterField(design, request.FilterBy)?.Code;
            if (filterBy is null)
                return (null, Text.Of("pageDesigner.listFilterBy"));
            return (new ListChoice(names, related, order?.Name, filtered.Name, filterBy), null);
        }

        private sealed record ListChoice(List<string> Columns, List<ListRelated> Related, string? OrderBy, string? FilterColumn, string? FilterBy);

        // A top-level Dropdown of the form by its code (a list filtered by the record chosen in it).
        private static TemplateWorkflowField? FilterField(TemplateWorkflow design, string? code) =>
            design.TemplateWorkflowFields.FirstOrDefault(f => !f.Isdeleted && f.Parentfieldid is null
                && f.Datatype == FieldDataTypes.Reference && f.Code.Equals(code, StringComparison.OrdinalIgnoreCase));

        // The process's code as the page designer shows it - Form data and the Process class in the toolbar's "Open file"
        // menu, the [Command]s in the left Code section: the files as written, each marked compiled when the running API
        // has it; a command compiled from a file outside the process's folder is listed too.
        private List<ProcessCodeItemDto> CodeOf(TemplateWorkflow design)
        {
            var compiled = catalog.Processes.FirstOrDefault(p => p.TemplateId == design.Id);
            bool IsCompiled(string kind, string name) => kind switch
            {
                ProcessCodeKinds.Command => compiled?.Commands.ContainsKey(name) == true,
                ProcessCodeKinds.Lookup => Guid.TryParse(name, out var field) && compiled?.Lookups.ContainsKey(field) == true,
                ProcessCodeKinds.FieldDefault => Guid.TryParse(name, out var given) && compiled?.FieldDefaults.ContainsKey(given) == true,
                _ => compiled is not null
            };
            string? LabelOf(string kind, string name) => kind is ProcessCodeKinds.Lookup or ProcessCodeKinds.FieldDefault && Guid.TryParse(name, out var field)
                ? design.TemplateWorkflowFields.FirstOrDefault(f => f.Id == field)?.Label
                : null;
            var items = processCode.CodeFiles(design)
                .Select(f => new ProcessCodeItemDto { Kind = f.Kind, Name = f.Name, Path = f.Path, IsCompiled = IsCompiled(f.Kind, f.Name), Label = LabelOf(f.Kind, f.Name) })
                .ToList();
            foreach (var name in compiled?.Commands.Keys ?? [])
                if (!items.Any(i => i.Kind == ProcessCodeKinds.Command && i.Name.Equals(name, StringComparison.OrdinalIgnoreCase)))
                    items.Add(new ProcessCodeItemDto { Kind = ProcessCodeKinds.Command, Name = name, IsCompiled = true });
            return items;
        }

        // ---- Shared --------------------------------------------------------------------------------

        // What a person can fill (Data panel → People), built once.
        private static readonly List<DataColumnDto> PersonColumnsDto = DataCatalog.PersonColumns.Select(c => new DataColumnDto
        {
            Name = c.Name,
            Type = c.FieldType == FieldDataTypes.Reference ? "Reference" : (Nullable.GetUnderlyingType(c.Type) ?? c.Type).Name,
            FieldType = c.FieldType,
            IsText = c.IsText,
            IsGuid = false
        }).ToList();

        private CompiledProcess? CompiledOf(Guid templateId) => catalog.Processes.FirstOrDefault(p => p.TemplateId == templateId);

        // The tables a process's page can use (DataCatalog): its own, the other processes', the shared modules', the product's.
        private IReadOnlyList<DataTableInfo> TablesFor(Guid templateId) => DataCatalog.For(CompiledOf(templateId), catalog.Modules, OtherProcesses(templateId));

        private DataTableInfo? TableFor(Guid templateId, string? name) => DataCatalog.Find(name, CompiledOf(templateId), catalog.Modules, OtherProcesses(templateId));

        // The other processes whose tables this one's page can use (2026-12-06): each one with a design (not deleted) whose code runs
        // without problems - its name and its models.
        private List<(string Process, IReadOnlyList<DataModelInfo> Models)> OtherProcesses(Guid templateId)
        {
            var names = ProcessNames();
            return catalog.Processes
                .Where(p => p.TemplateId != templateId && p.Problems.Count == 0 && p.DataModels.Count > 0 && names.TryGetValue(p.TemplateId, out var named) && named.InUse)
                .Select(p => (names[p.TemplateId].Name, p.DataModels))
                .ToList();
        }

        // Every process's name by its Id (a deleted one's too, InUse false: its code may still run), read once per request.
        private Dictionary<Guid, (string Name, bool InUse)>? processNames;

        private Dictionary<Guid, (string Name, bool InUse)> ProcessNames() =>
            processNames ??= templateRepository.Where(_ => true).Select(t => new { t.Id, t.Name, t.Isdeleted }).ToList()
                .ToDictionary(t => t.Id, t => (t.Name, !t.Isdeleted));

        // A process as a sentence names it: its name, else its class (code with no design), else its Id.
        private string ProcessName(Guid templateId) =>
            ProcessNames().TryGetValue(templateId, out var named) ? named.Name
            : catalog.Processes.FirstOrDefault(p => p.TemplateId == templateId)?.ClassName ?? templateId.ToString();

        // The model of a table the designer offers (the process's own, another process's or a shared module's); null: a product table.
        private DataModelInfo? ModelOf(DataTableInfo table) =>
            !table.IsModel ? null
            : catalog.Processes.SelectMany(p => p.DataModels).Concat(catalog.Modules.SelectMany(m => m.DataModels)).FirstOrDefault(m => m.Type == table.Type);

        // The Data panel's tables: the process's own (compiled) tables first, then the other processes', the shared modules', the
        // product's. An own table also says whether "This process's row" can be written to it (from its compiled model).
        private List<DataTableDto> DataTablesOf(Guid templateId)
        {
            return TablesFor(templateId).Select(t =>
            {
                var model = ModelOf(t);
                return new DataTableDto
                {
                    Name = t.Name,
                    IsOwn = t.IsOwn,
                    IsShared = t.IsShared,
                    Process = t.Process,
                    HasId = t.HasId,
                    DefaultText = DataCatalog.DefaultText(t).ToList(),
                    Columns = t.Columns.Select(c => ColumnOf(c, model, t.IsOwn)).ToList(),
                    ProcessRowProblem = t.IsOwn && model is not null ? DataCode.ProcessRowProblem(model) : null
                };
            }).ToList();
        }

        // A column of the Data panel. One of a model's table (own, another process's or shared) also says, from the model the API makes the table
        // from (DataModels.Column), what it points to (its reference's table), its length and whether it is required: NOT NULL,
        // what the table dialog's Required tick writes (TableCode.Property). A product table's says nothing of them. One of the
        // process's own tables (own) also says which ready values it takes (ReadyValues.Fits).
        private static DataColumnDto ColumnOf(DataColumnInfo column, DataModelInfo? model, bool own = false)
        {
            var stored = model is null ? null
                : model.Key.Name == column.Name ? DataModels.Column(model.Key)
                : model.Schema.FirstOrDefault(s => s.Name == column.Name);
            List<string> ready = own && model is not null && model.Columns.FirstOrDefault(p => p.Name == column.Name) is { } property
                ? ReadyValues.Fitting(model, property)
                : [];
            return new DataColumnDto
            {
                Name = column.Name,
                Type = (Nullable.GetUnderlyingType(column.Type) ?? column.Type).Name + (Nullable.GetUnderlyingType(column.Type) is null ? "" : "?"),
                FieldType = column.FieldType,
                IsText = column.IsText,
                IsGuid = column.IsGuid,
                References = model?.References.FirstOrDefault(r => r.Property.Name == column.Name)?.Target.Name,
                Length = stored?.Length,
                IsRequired = stored is { IsNullable: false },
                ReadyValues = ready
            };
        }

        private async Task<ServiceResult<PageDesignDto>> BuildAsync(Guid templateId, Guid? stepId)
        {
            var design = await templateRepository.GetDesignAsync(templateId);
            if (design is null || design.Isdeleted)
                return Fail(Text.Of("common.processNotFound"), HttpStatusCode.NotFound);
            if (stepId is Guid id && design.TemplateWorkflowSteps.All(s => s.Id != id))
                return Fail(Text.Of("common.stepNotFound"), HttpStatusCode.NotFound);

            var fields = design.TemplateWorkflowFields.Where(f => !f.Isdeleted).OrderBy(f => f.Sortorder).ToList();
            var used = UsedFields(templateId);
            // What the steps' Post-work writes into this process's rows (2026-12-01), shown on the fields and on the tables: the
            // fields by their labels, the ready values with their columns, steps and lines.
            var writes = processCode.PostWorkWrites(design); // none where code is not written (NoProcessCode has no files)
            var processTables = TablesOf(design);
            // The other processes that use its tables (2026-12-06), by name: their models pointing to them, and the code naming them.
            var users = CompiledOf(templateId) is { } owner ? DataCatalog.UsersOf(owner, catalog.Processes, processCode) : new Dictionary<string, IReadOnlyList<Guid>>();
            foreach (var table in processTables)
            {
                table.UsedBy = users.TryGetValue(table.Name, out var ids) ? ids.Select(ProcessName).Distinct().OrderBy(n => n, StringComparer.OrdinalIgnoreCase).ToList() : [];
                var into = writes.Where(w => w.Table == table.Name).ToList();
                // The fields, and the grids whose rows it takes (SDK 1.18) - not each of their columns.
                table.WrittenBy = into.Where(w => w.Field is not null && DataCode.GridColumnOf(w.Field) is null)
                    .Select(w => fields.FirstOrDefault(f => f.Parentfieldid is null && f.Code == w.Field)?.Label ?? w.Field!).Distinct().ToList();
                table.ReadyValues = into.Where(w => w.Value is not null).GroupBy(w => (w.Column, Value: w.Value!))
                    .Select(g => new ReadyValueWriteDto
                    {
                        Column = g.Key.Column,
                        Value = g.Key.Value,
                        Steps = g.Select(w => w.StepId).Distinct().ToList(),
                        Code = g.Select(w => new FieldCodeDto { Kind = "Write", File = w.Shown, Path = w.Path, Line = w.Line }).ToList()
                    })
                    .ToList();
            }
            // A Dropdown's table, as its [Lookup] code reads it (one table the Data panel knows); a person piece's (Started by, Acting
            // person - who its [FieldDefault] gives, read from the code too), User.
            var picks = processCode.LookupTables(design);
            var people = processCode.PersonFields(design);
            var known = TablesFor(templateId);
            string? Person(TemplateWorkflowField field) =>
                field.Datatype == FieldDataTypes.Reference && people.TryGetValue(field.Id, out var who) ? who : null;
            string? Picks(TemplateWorkflowField field) =>
                field.Datatype != FieldDataTypes.Reference ? null
                : picks.TryGetValue(field.Id, out var name) ? known.FirstOrDefault(t => t.Name.Equals(name, StringComparison.OrdinalIgnoreCase))?.Name
                : Person(field) is not null ? nameof(App.Sdk.Tables.User)
                : null;
            // How a field's lines are read in the Post-work: its code, a grid column's "<Grid>.<Column>".
            var gridCodes = fields.Where(f => f.Datatype == FieldDataTypes.Table && f.Parentfieldid is null).ToDictionary(f => f.Id, f => f.Code);
            string WrittenAs(TemplateWorkflowField field) =>
                field.Parentfieldid is Guid grid ? gridCodes.TryGetValue(grid, out var code) ? DataCode.GridColumn(code, field.Code) : "" : field.Code;
            var own = pages.Exact(templateId, stepId);
            var html = pages.Find(templateId, stepId)?.Html ?? AutomaticHtml(design);
            var codes = TopLevelCodes(design);
            var buttons = await ButtonsOfAsync(design);
            return ServiceResult<PageDesignDto>.Success(new PageDesignDto
            {
                ProcessId = design.Id,
                State = versions.StateOf(design),
                PendingCode = codeState.PendingFor(design.Id).ToList(),
                CodeErrors = codeState.ErrorsFor(design.Id).ToList(),
                ProcessName = design.Name,
                StepId = stepId,
                IsOwnPage = stepId is null || own is not null,
                Steps = design.TemplateWorkflowSteps.OrderBy(s => s.Sortorder).Select(s =>
                {
                    var standard = FieldModes.DefaultFor(s.Steptype);
                    return new PageDesignStepDto
                    {
                        StepId = s.Id,
                        Name = s.Name,
                        StepType = s.Steptype,
                        HasOwnPage = pages.Exact(templateId, s.Id) is not null,
                        DefaultMode = standard,
                        // Hidden (no row) counts as a mode: a field hidden on a step is a change.
                        ChangedFields = fields.Where(f => f.Parentfieldid is null)
                            .Where(f => s.TemplateWorkflowStepFields.FirstOrDefault(r => r.Templateworkflowfieldid == f.Id)?.Mode != standard)
                            .Select(f => f.Id).ToList()
                    };
                }).ToList(),
                // The step picker shows what code runs (from the running code only, no file read): the cards' and the actions' marks.
                FlowNodes = DesignFlow.Nodes(design, null, catalog.HasStepCode, hasActionCode: catalog.HasActionCode),
                FlowEdges = DesignFlow.Edges(design, catalog.HasCondition, processCode.FindFile),
                Fields = fields.Select(f => new PageDesignFieldDto
                {
                    Id = f.Id, Code = f.Code, Label = f.Label, DataType = f.Datatype, SortOrder = f.Sortorder, InUse = used.Contains(f.Id),
                    ParentFieldId = f.Parentfieldid,
                    // A grid's (SDK 1.18): its rows into a table's Id; a grid column's: its table column ("<Grid>.<Column>" in the code).
                    WritesTo = writes.Where(w => w.Field == WrittenAs(f)).GroupBy(w => (w.Table, w.Column))
                        .Select(g => new FieldWriteDto
                        {
                            Table = g.Key.Table,
                            Column = g.Key.Column,
                            Steps = g.Select(w => w.StepId).Distinct().ToList(),
                            // The record chosen in a Dropdown (2026-12-05): that Dropdown, by its field's Id.
                            OpenedBy = g.Select(w => w.OpenedBy).FirstOrDefault(d => d is not null) is string dropdown
                                ? fields.FirstOrDefault(x => x.Parentfieldid is null && x.Code == dropdown)?.Id
                                : null
                        })
                        .ToList(),
                    PicksFrom = Picks(f),
                    Person = f.Parentfieldid is null ? Person(f) : null
                }).ToList(),
                Modes = design.TemplateWorkflowSteps.SelectMany(s => s.TemplateWorkflowStepFields)
                    .Where(r => fields.Any(f => f.Id == r.Templateworkflowfieldid))
                    .Select(r => new PageDesignModeDto { StepId = r.Templateworkflowstepid, FieldId = r.Templateworkflowfieldid, Mode = r.Mode })
                    .ToList(),
                Html = html,
                Css = (pages.Find(templateId, stepId) is { HasStyle: true } styled) ? File.ReadAllText(Path.Combine(styled.Folder, "page.css")) : null,
                Files = own is null ? [] : new[] { "page.html", "page.css", "page.js" }
                    .Select(f => Path.Combine(own.Folder, f)).Where(File.Exists).ToList(),
                UnknownFields = PageHtml.Names(html).Where(name => !codes.ContainsKey(name)).Distinct().ToList(),
                CanWrite = processCode.Enabled,
                Editors = codeEditors.Available.ToList(),
                DataTypes = FieldDataTypes.All.ToList(),
                ColumnTypes = FieldDataTypes.ColumnTypes.ToList(),
                FieldModes = FieldModes.All.ToList(),
                Code = CodeOf(design),
                DataTables = DataTablesOf(templateId),
                PersonColumns = PersonColumnsDto,
                ProcessTables = processTables,
                DataWarnings = dataWarnings.ForOwner(design.Id).ToList(),
                TableColumnTypes = TableCode.Types.Keys.ToList(),
                Buttons = buttons
            });
        }

        // The page's field names: the top-level fields' codes (a table's columns come with the table).
        private static Dictionary<string, Guid> TopLevelCodes(TemplateWorkflow design) =>
            design.TemplateWorkflowFields.Where(f => !f.Isdeleted && f.Parentfieldid is null)
                .GroupBy(f => f.Code, StringComparer.OrdinalIgnoreCase)
                .ToDictionary(g => g.Key, g => g.First().Id, StringComparer.OrdinalIgnoreCase);

        private static string AutomaticHtml(TemplateWorkflow design) =>
            PageHtml.Automatic(design.TemplateWorkflowFields.Where(f => !f.Isdeleted && f.Parentfieldid is null).OrderBy(f => f.Sortorder).Select(f => f.Code));

        // Fields some process has stored a value for (form data is keyed by field GUID).
        private HashSet<Guid> UsedFields(Guid templateId)
        {
            var stored = instanceRepository.Where(i => i.Templateworkflowid == templateId && i.Formdata != null)
                .Select(i => i.Formdata!).ToList();
            var fieldIds = fieldRepository.Where(f => f.Templateworkflowid == templateId).Select(f => f.Id).ToList();
            return fieldIds.Where(id => stored.Any(json => json.Contains(id.ToString(), StringComparison.OrdinalIgnoreCase))).ToHashSet();
        }

        // A new field's code (its C# property name), made once from the label and never changed: unique
        // among its active siblings (a deleted field's code is free again, UQ_TplWfFields_ActiveCode), and
        // within its column - a long label's code is cut, the number that makes it unique kept whole.
        private static string NewCode(string label, IEnumerable<string> takenCodes)
        {
            var taken = takenCodes.ToHashSet(StringComparer.OrdinalIgnoreCase);
            var made = CodeNames.Identifier(label, "Field");
            var unique = Fit(made, string.Empty);
            for (var i = 2; taken.Contains(unique); i++)
                unique = Fit(made, i.ToString(System.Globalization.CultureInfo.InvariantCulture));
            return unique;

            static string Fit(string code, string number) =>
                code[..Math.Min(code.Length, TemplateWorkflowField.CodeMaxLength - number.Length)] + number;
        }

        [System.Text.RegularExpressions.GeneratedRegex(@"(?:src|href|url)\s*[=(]\s*[""']?\s*javascript:", System.Text.RegularExpressions.RegexOptions.IgnoreCase)]
        private static partial System.Text.RegularExpressions.Regex ScriptAddress();

        private static ServiceResult<PageDesignDto> Fail(string message, HttpStatusCode status = HttpStatusCode.BadRequest) =>
            ServiceResult<PageDesignDto>.Fail(message, status);
    }
}
