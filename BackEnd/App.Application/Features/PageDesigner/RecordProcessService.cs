using App.Application.Texts;
using App.Application.Features.Access;
using App.Application.Features.Designer;
using App.Application.Features.Engine;
using System.Net;

namespace App.Application.Features.PageDesigner
{
    /// <summary>
    /// "Add New / Edit / Delete…" on a list (2026-12-06, owner: a list's records are added, changed and removed by a process the
    /// designer makes in one go - a developer can still build one by hand with Write to a table… and the buttons). From the list's table
    /// it makes a small process (README "A change to a row is a process"), only through what the designers already do, in their order:
    /// the process with its Start step and a "Save" action that ends it; a Dropdown of the table that opens the record the form changes
    /// and fills a field for each of its columns (not the Id, nor CreatedAt / UpdatedAt, which the data store keeps); each field written
    /// to the record chosen on Start ("Write to a table…" → the record chosen in the Dropdown - none chosen makes a new record);
    /// IsDeleted as "Removed from use" (a record is never deleted); then the list's row button "Edit" and the page's start button
    /// "New …". The process is on design: its version is saved and put to use as any process's.
    /// </summary>
    public interface IRecordProcessService
    {
        Task<ServiceResult<PageDesignDto>> MakeAsync(Guid templateId, Guid? stepId, string command, RecordProcessRequest request);
    }

    public sealed class RecordProcessService(IDesignerService designer, IPageDesignerService pages, IDesignAccess designAccess) : IRecordProcessService
    {
        // The columns the data store keeps itself (SDK 1.16): never a field of the form.
        private static readonly string[] Kept = ["Id", "CreatedAt", "UpdatedAt"];

        public async Task<ServiceResult<PageDesignDto>> MakeAsync(Guid templateId, Guid? stepId, string command, RecordProcessRequest request)
        {
            if (!await designAccess.CanDesignAsync(DesignTarget.General, null))
                return Fail(Text.Of("pageDesigner.recordProcessNotAllowed"), HttpStatusCode.Forbidden);
            var settings = await pages.ListSettingsAsync(templateId, command);
            if (settings.IsFail)
                return Fail(settings.ErrorMessage[0], settings.Status);
            var page = await pages.GetAsync(templateId, stepId);
            if (page.IsFail)
                return page;

            // The table: one a process writes (its own, another process's or a shared module's), whose records have an Id, are
            // removed from use by IsDeleted and are shown by a text in the Dropdown; an Id column pointing to another table must not
            // be required, since the form has no field for it yet.
            var name = settings.Data.Table;
            if (page.Data.DataTables.FirstOrDefault(t => t.Name == name) is not { } table)
                return Fail(Text.Of("pageDesigner.tableNotOffered", new { table = name }));
            if (!table.IsOwn && table.Process is null && !table.IsShared)
                return Fail(Text.Of("pageDesigner.productTable", new { table = name }));
            if (!table.HasId)
                return Fail(Text.Of("pageDesigner.tableNoId", new { table = name }));
            if (!table.Columns.Any(c => c.Name == "IsDeleted" && c.Type == "Boolean"))
                return Fail(Text.Of("pageDesigner.tableNoIsDeleted", new { table = name }));
            var shown = table.DefaultText.Count > 0 ? table.DefaultText : table.Columns.Where(c => c.IsText).Select(c => c.Name).Take(1).ToList();
            if (shown.Count == 0)
                return Fail(Text.Of("pageDesigner.tableNoText", new { table = name }));
            if (table.Columns.FirstOrDefault(c => c.IsGuid && c.Name != "Id" && c.IsRequired) is { } needed)
                return Fail(Text.Of("pageDesigner.requiredReference", new { column = $"{name}.{needed.Name}" }));
            // The names made here are said in the company's language (the process, its action, the buttons, the IsDeleted box).
            var process = string.IsNullOrWhiteSpace(request.Name) ? Text.Of("pageDesigner.recordProcessName", new { table = name }) : request.Name.Trim();
            var newLabel = Text.Of("pageDesigner.newButton", new { table = DataCode.Label(name).ToLowerInvariant() });
            var editLabel = Text.Of("pageDesigner.editButton");
            // The buttons' labels are free (AddRecordButtonsAsync says the same, after the process is made).
            if (page.Data.Buttons.Any(b => command.Equals(b.Command, StringComparison.OrdinalIgnoreCase) && editLabel.Equals(b.Label, StringComparison.OrdinalIgnoreCase)))
                return Fail(Text.Of("pageDesigner.listHasEdit", new { list = command, label = editLabel }));
            if (page.Data.Buttons.Any(b => b.Command is null && newLabel.Equals(b.Label, StringComparison.OrdinalIgnoreCase)))
                return Fail(Text.Of("pageDesigner.buttonTaken", new { label = newLabel }));

            // The process: Start, and "Save" without a path - taking it ends the process.
            var made = await designer.CreateProcessAsync(new SaveProcessRequest(process));
            if (made.IsFail)
                return Fail(made.ErrorMessage[0], made.Status);
            var processId = made.Data.Id;
            var start = made.Data.Nodes.Single(n => n.StepType == WorkflowStepTypes.Start).TemplateStepId;
            var saved = await designer.AddActionAsync(start, new SaveActionRequest(Text.Of("pageDesigner.saveAction")));
            if (saved.IsFail)
                return Unfinished(process, saved.ErrorMessage[0]);

            // The Dropdown and the fields it fills: each column a field of its type, IsDeleted the box "Removed from use".
            var fills = table.Columns
                .Where(c => c.FieldType is not null && !Kept.Contains(c.Name))
                .Select(c => new PickerFillRequest(c.Name, null, c.Name == "IsDeleted" ? Text.Of("pageDesigner.removedFromUse") : DataCode.Label(c.Name)))
                .ToList();
            var picked = await pages.AddPickerAsync(processId, null, new AddPickerRequest(name, name, shown.ToList(), fills));
            if (picked.IsFail)
                return Unfinished(process, picked.ErrorMessage[0]);
            var fields = picked.Data.Fields.Where(f => f.ParentFieldId is null).ToList();
            var dropdown = fields.Single(f => f.DataType == FieldDataTypes.Reference);

            // Each field written to the record chosen in the Dropdown, on Start (the first write makes the record's code).
            foreach (var fill in fills)
            {
                var field = fields.Single(f => f.Id != dropdown.Id && f.Label == fill.NewLabel);
                var written = await pages.WriteFieldAsync(field.Id, null, new WriteToRequest(name, fill.Column, null, false, false, [start], null, dropdown.Id));
                if (written.IsFail)
                    return Unfinished(process, written.ErrorMessage[0]);
            }

            var buttons = await pages.AddRecordButtonsAsync(templateId, stepId, command, processId, dropdown.Id, newLabel);
            return buttons.IsFail ? Unfinished(process, buttons.ErrorMessage[0]) : buttons;
        }

        private static ServiceResult<PageDesignDto> Fail(string message, HttpStatusCode status = HttpStatusCode.BadRequest) =>
            ServiceResult<PageDesignDto>.Fail(message, status);

        // A step after the process was made could not be done: what was made stays, and the sentence says where it stopped.
        private static ServiceResult<PageDesignDto> Unfinished(string process, string problem) =>
            Fail(Text.Of("pageDesigner.recordProcessStopped", new { process, problem }));
    }
}
