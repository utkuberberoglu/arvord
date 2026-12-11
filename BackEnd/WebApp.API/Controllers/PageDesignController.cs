using App.Application;
using App.Application.Features.Access;
using App.Application.Features.PageDesigner;
using CleanApp.API.Controllers;
using CleanApp.API.Filters;
using Microsoft.AspNetCore.Mvc;

namespace App.API.Controllers
{
    /// <summary>
    /// The page designer: a process's fields, how each step shows them and its page files. `step`
    /// (query) is the page being edited: none = the default page. Every change answers with that page
    /// so the screen redraws from server state. Page files are written only on a development machine.
    /// </summary>
    [ProducesResponseType(typeof(ServiceResult<PageDesignDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ServiceResult<PageDesignDto>), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ServiceResult<PageDesignDto>), StatusCodes.Status404NotFound)]
    public class PageDesignController(IPageDesignerService pageDesigner, IRecordProcessService recordProcess) : CustomBaseController
    {
        [HttpGet("{templateId}")]
        [RequireDesign(DesignTarget.Process, "templateId")]
        public async Task<IActionResult> Get(Guid templateId, [FromQuery] Guid? step) =>
            CreateActionResult(await pageDesigner.GetAsync(templateId, step));

        // ---- Fields

        [HttpPost("{templateId}/Fields")]
        [RequireDesign(DesignTarget.Process, "templateId")]
        public async Task<IActionResult> AddField(Guid templateId, [FromQuery] Guid? step, SaveFieldRequest request) =>
            CreateActionResult(await pageDesigner.AddFieldAsync(templateId, step, request));

        [HttpPut("Fields/{fieldId}")]
        [RequireDesign(DesignTarget.Field, "fieldId")]
        public async Task<IActionResult> UpdateField(Guid fieldId, [FromQuery] Guid? step, SaveFieldRequest request) =>
            CreateActionResult(await pageDesigner.UpdateFieldAsync(fieldId, step, request));

        [HttpDelete("Fields/{fieldId}")]
        [RequireDesign(DesignTarget.Field, "fieldId")]
        public async Task<IActionResult> DeleteField(Guid fieldId, [FromQuery] Guid? step) =>
            CreateActionResult(await pageDesigner.DeleteFieldAsync(fieldId, step));

        // ---- How a step shows the fields

        [HttpPut("{templateId}/Modes")]
        [RequireDesign(DesignTarget.Process, "templateId")]
        public async Task<IActionResult> SetModes(Guid templateId, [FromQuery] Guid? step, SetModesRequest request) =>
            CreateActionResult(await pageDesigner.SetModesAsync(templateId, step, request));

        // ---- Page files

        [HttpPut("{templateId}/Page")]
        [RequireDesign(DesignTarget.Process, "templateId")]
        public async Task<IActionResult> SavePage(Guid templateId, [FromQuery] Guid? step, SavePageRequest request) =>
            CreateActionResult(await pageDesigner.SavePageAsync(templateId, step, request));

        [HttpDelete("{templateId}/Page")]
        [RequireDesign(DesignTarget.Process, "templateId")]
        public async Task<IActionResult> DeletePage(Guid templateId, [FromQuery] Guid step) =>
            CreateActionResult(await pageDesigner.DeletePageAsync(templateId, step));

        /// <summary>Development only: opens page.html / page.css / page.js in an editor on this machine (a missing one is written first).</summary>
        [HttpPost("{templateId}/Page/Open")]
        [RequireDesign(DesignTarget.Process, "templateId")]
        [ProducesResponseType(StatusCodes.Status204NoContent)]
        public async Task<IActionResult> OpenPage(Guid templateId, [FromQuery] Guid? step, OpenPageRequest request) =>
            CreateActionResult(await pageDesigner.OpenPageAsync(templateId, step, request));

        // ---- The process's code

        /// <summary>Development only: writes a named command skeleton (its own file) and opens it in the editor given.</summary>
        [HttpPost("{templateId}/Tables")]
        [RequireDesign(DesignTarget.Process, "templateId")]
        public async Task<IActionResult> AddTable(Guid templateId, [FromQuery] Guid? step, AddTableRequest request) =>
            CreateActionResult(await pageDesigner.AddTableAsync(templateId, step, request));

        /// <summary>
        /// Development only: what "Edit table…" would do with a table of the process - a sentence per change, the values it would
        /// delete (confirmed first), the other lines of code that use a renamed or removed column, the files it writes. Nothing
        /// is written.
        /// </summary>
        [HttpPost("{templateId}/Tables/{table}/Edit/Check")]
        [RequireDesign(DesignTarget.Process, "templateId")]
        [ProducesResponseType(typeof(ServiceResult<TableEditDto>), StatusCodes.Status200OK)]
        public async Task<IActionResult> CheckTableEdit(Guid templateId, string table, EditTableRequest request) =>
            CreateActionResult(await pageDesigner.CheckTableEditAsync(templateId, table, request));

        /// <summary>
        /// Development only: "Edit table…" - the table's columns added, renamed, changed and removed: its class, the designer's
        /// lines that use them and a migration (one file per database) that changes the table on every database it runs on.
        /// </summary>
        [HttpPost("{templateId}/Tables/{table}/Edit")]
        [RequireDesign(DesignTarget.Process, "templateId")]
        public async Task<IActionResult> EditTable(Guid templateId, string table, [FromQuery] Guid? step, EditTableRequest request) =>
            CreateActionResult(await pageDesigner.EditTableAsync(templateId, step, table, request));

        /// <summary>
        /// Development only: a ready value - the person who started, or now - written into a column of this process's row of the
        /// table, in the Post-work of the steps given (no field); the steps it is written on become these, none takes it off.
        /// </summary>
        [HttpPost("{templateId}/Tables/{table}/Values")]
        [RequireDesign(DesignTarget.Process, "templateId")]
        public async Task<IActionResult> WriteValue(Guid templateId, string table, [FromQuery] Guid? step, WriteValueRequest request) =>
            CreateActionResult(await pageDesigner.WriteValueAsync(templateId, step, table, request));

        // ---- Data dropped on the page (a table from the Data panel)

        /// <summary>Development only: a record-picking field from a table (+ the fields it fills) and its [Lookup] code, written once.</summary>
        [HttpPost("{templateId}/Pickers")]
        [RequireDesign(DesignTarget.Process, "templateId")]
        public async Task<IActionResult> AddPicker(Guid templateId, [FromQuery] Guid? step, AddPickerRequest request) =>
            CreateActionResult(await pageDesigner.AddPickerAsync(templateId, step, request));

        /// <summary>
        /// Development only: a grid's Dropdown column - a record chosen in each row, its Id kept - and its [Lookup] code
        /// (Fields/&lt;Grid&gt;&lt;Column&gt;.cs), written once; no fills, no Write.
        /// </summary>
        [HttpPost("Fields/{fieldId}/Pickers")]
        [RequireDesign(DesignTarget.Field, "fieldId")]
        public async Task<IActionResult> AddColumnPicker(Guid fieldId, [FromQuery] Guid? step, AddPickerRequest request) =>
            CreateActionResult(await pageDesigner.AddColumnPickerAsync(fieldId, step, request));

        /// <summary>Development only: a list from a table - its [Command] code, written once; the page places &lt;bpm-list&gt;.</summary>
        [HttpPost("{templateId}/Lists")]
        [RequireDesign(DesignTarget.Process, "templateId")]
        public async Task<IActionResult> AddList(Guid templateId, [FromQuery] Guid? step, AddListRequest request) =>
            CreateActionResult(await pageDesigner.AddListAsync(templateId, step, request));

        /// <summary>Development only: "Edit list…" - what the list's command shows now, while its code is as the designer writes it.</summary>
        [HttpGet("{templateId}/Lists/{command}")]
        [RequireDesign(DesignTarget.Process, "templateId")]
        [ProducesResponseType(typeof(ServiceResult<ListSettingsDto>), StatusCodes.Status200OK)]
        public async Task<IActionResult> ListSettings(Guid templateId, string command) =>
            CreateActionResult(await pageDesigner.ListSettingsAsync(templateId, command));

        /// <summary>
        /// Development only: "Add New / Edit / Delete…" - a process that adds, changes and removes from use the list's records (its
        /// Dropdown opens the record, a field per column, "Removed from use"), with the list's "Edit" and the page's "New …" buttons.
        /// The caller may also make new processes (checked in the service).
        /// </summary>
        [HttpPost("{templateId}/Lists/{command}/RecordProcess")]
        [RequireDesign(DesignTarget.Process, "templateId")]
        public async Task<IActionResult> MakeRecordProcess(Guid templateId, string command, [FromQuery] Guid? step, RecordProcessRequest request) =>
            CreateActionResult(await recordProcess.MakeAsync(templateId, step, command, request));

        /// <summary>Development only: "Edit list…" - the list's command written again with the columns, order and filter given.</summary>
        [HttpPut("{templateId}/Lists/{command}")]
        [RequireDesign(DesignTarget.Process, "templateId")]
        public async Task<IActionResult> EditList(Guid templateId, string command, [FromQuery] Guid? step, AddListRequest request) =>
            CreateActionResult(await pageDesigner.EditListAsync(templateId, step, command, request));

        // ---- Buttons that start another process (2026-12-05)

        /// <summary>
        /// Development only: what a button may start - the processes the caller may design whose code runs, each with the fields its
        /// start form can be filled in - and, command given (a list's), the table the list's rows come from.
        /// </summary>
        [HttpGet("{templateId}/Buttons")]
        [RequireDesign(DesignTarget.Process, "templateId")]
        [ProducesResponseType(typeof(ServiceResult<ButtonChoicesDto>), StatusCodes.Status200OK)]
        public async Task<IActionResult> ButtonChoices(Guid templateId, [FromQuery] string? command) =>
            CreateActionResult(await pageDesigner.ButtonChoicesAsync(templateId, command));

        /// <summary>
        /// Development only: "Add a row button…" - [RowAction] on the list's command: a button on each row that starts the process
        /// given with its start form filled from the row (a Dropdown of the list's table with the row's record).
        /// </summary>
        [HttpPost("{templateId}/Lists/{command}/Buttons")]
        [RequireDesign(DesignTarget.Process, "templateId")]
        public async Task<IActionResult> AddRowButton(Guid templateId, string command, [FromQuery] Guid? step, AddButtonRequest request) =>
            CreateActionResult(await pageDesigner.AddRowButtonAsync(templateId, step, command, request));

        /// <summary>Development only: a list's row button taken out (by its label) while its line is as the designer writes it.</summary>
        [HttpDelete("{templateId}/Lists/{command}/Buttons")]
        [RequireDesign(DesignTarget.Process, "templateId")]
        public async Task<IActionResult> RemoveRowButton(Guid templateId, string command, [FromQuery] Guid? step, [FromQuery] string? label) =>
            CreateActionResult(await pageDesigner.RemoveButtonAsync(templateId, step, command, label));

        /// <summary>
        /// Development only: "Add a start button…" - [StartButton] on the process class: a button on the process's pages that starts the
        /// process given with its start form filled from this page's fields.
        /// </summary>
        [HttpPost("{templateId}/StartButtons")]
        [RequireDesign(DesignTarget.Process, "templateId")]
        public async Task<IActionResult> AddStartButton(Guid templateId, [FromQuery] Guid? step, AddButtonRequest request) =>
            CreateActionResult(await pageDesigner.AddStartButtonAsync(templateId, step, request));

        /// <summary>Development only: a start button taken out (by its label) while its line is as the designer writes it.</summary>
        [HttpDelete("{templateId}/StartButtons")]
        [RequireDesign(DesignTarget.Process, "templateId")]
        public async Task<IActionResult> RemoveStartButton(Guid templateId, [FromQuery] Guid? step, [FromQuery] string? label) =>
            CreateActionResult(await pageDesigner.RemoveButtonAsync(templateId, step, null, label));

        /// <summary>Development only: a person on the page (who started the request / who acts now) and what it fills; its code written once.</summary>
        [HttpPost("{templateId}/Inputs")]
        [RequireDesign(DesignTarget.Process, "templateId")]
        public async Task<IActionResult> AddInput(Guid templateId, [FromQuery] Guid? step, AddInputRequest request) =>
            CreateActionResult(await pageDesigner.AddInputAsync(templateId, step, request));

        /// <summary>Development only: where a field shows up in the process's files (its "Go to code" list).</summary>
        [HttpGet("Fields/{fieldId}/Code")]
        [RequireDesign(DesignTarget.Field, "fieldId")]
        [ProducesResponseType(typeof(ServiceResult<List<FieldCodeDto>>), StatusCodes.Status200OK)]
        public async Task<IActionResult> FieldCode(Guid fieldId, [FromQuery] Guid? step) =>
            CreateActionResult(await pageDesigner.FieldCodeAsync(fieldId, step));

        /// <summary>
        /// Development only: an existing field written to a column of one of the process's tables (right click → "Write to a
        /// table…"): this process's row, in the Post-work of the steps given (WriteToRequest.Steps; Saves/&lt;Table&gt;Record.cs
        /// opens and saves it, each step's Post-work has the field's line) - a step left out loses its line.
        /// </summary>
        [HttpPost("Fields/{fieldId}/Write")]
        [RequireDesign(DesignTarget.Field, "fieldId")]
        public async Task<IActionResult> WriteField(Guid fieldId, [FromQuery] Guid? step, WriteToRequest request) =>
            CreateActionResult(await pageDesigner.WriteFieldAsync(fieldId, step, request));

        /// <summary>
        /// Development only (SDK 1.18): a grid's rows written to one of the process's tables (right click a grid → "Write to a
        /// table…"): one table row per grid row, its Id the grid row's; each grid column into the table column given, in the
        /// Post-work of the steps given (Saves/&lt;Table&gt;Rows.cs opens, saves and takes out the rows; each step's Post-work has
        /// the grid's loop) - a step left out loses its loop, a column left out its lines.
        /// </summary>
        [HttpPost("Fields/{gridId}/Rows")]
        [RequireDesign(DesignTarget.Field, "gridId")]
        public async Task<IActionResult> WriteGrid(Guid gridId, [FromQuery] Guid? step, WriteGridRequest request) =>
            CreateActionResult(await pageDesigner.WriteGridAsync(gridId, step, request));

        /// <summary>Development only: a record-picking field's read-only value code ([FieldDefault], FirstOrDefault), written once.</summary>
        [HttpPost("Fields/{fieldId}/DefaultCode")]
        [RequireDesign(DesignTarget.Field, "fieldId")]
        public async Task<IActionResult> AddFieldDefault(Guid fieldId, [FromQuery] Guid? step) =>
            CreateActionResult(await pageDesigner.AddFieldDefaultAsync(fieldId, step));

        /// <summary>Development only: opens the form / process class or a command in an editor on this machine.</summary>
        [HttpPost("{templateId}/Code/Open")]
        [RequireDesign(DesignTarget.Process, "templateId")]
        [ProducesResponseType(StatusCodes.Status204NoContent)]
        public async Task<IActionResult> OpenCode(Guid templateId, OpenCodeRequest request) =>
            CreateActionResult(await pageDesigner.OpenCodeAsync(templateId, request));
    }
}
