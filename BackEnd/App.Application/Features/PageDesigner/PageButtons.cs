using App.Application.Texts;
using App.Application.Features.Designer;
using App.Application.Features.Engine;
using App.Application.Features.Processes;
using App.Domain.Entities;
using App.Sdk;
using System.Net;
using System.Reflection;

namespace App.Application.Features.PageDesigner
{
    // ---- Buttons that start another process (2026-12-05; owner's decision "a change to a row is a process") ------------------------
    //
    // "Add a row button…" on a list: [RowAction] on its command - the started form filled from the row, a Dropdown of the list's table
    // with the row's record (README "Many rows from one form"). "Add a start button…" on the page: [StartButton] on the process class,
    // filled from this page's fields. The started process is one the developer may design whose code runs: typeof names its class and
    // the fills its form's fields, as the catalog reads them (ProcessCatalog.Button). Who sees a button is the product's one rule at
    // run time (IProcessStartService.RowButtonsAsync) - nothing here.
    public partial class PageDesignerService
    {
        // A button's label: one line, as an action's name is at most.
        private const int ButtonLabelMax = 100;

        public async Task<ServiceResult<ButtonChoicesDto>> ButtonChoicesAsync(Guid templateId, string? command)
        {
            if (!processCode.Enabled)
                return ServiceResult<ButtonChoicesDto>.Fail(Text.Of("common.devOnlyButtons"), HttpStatusCode.NotFound);
            var design = await templateRepository.GetDesignAsync(templateId);
            if (design is null || design.Isdeleted)
                return ServiceResult<ButtonChoicesDto>.Fail(Text.Of("common.processNotFound"), HttpStatusCode.NotFound);
            var targets = await ButtonTargetsAsync();
            var ids = targets.Select(t => t.Design.Id).ToList();
            var fields = fieldRepository.Where(f => ids.Contains(f.Templateworkflowid) && !f.Isdeleted && f.Parentfieldid == null).ToList();
            var processes = new List<ButtonProcessDto>();
            foreach (var (target, code) in targets)
            {
                // The fields a button fills: its form's top-level fields, not a grid or files.
                var fills = fields.Where(f => f.Templateworkflowid == target.Id && f.Datatype is not (FieldDataTypes.Table or FieldDataTypes.Files)
                        && FormField(code, f.Code) is not null)
                    .OrderBy(f => f.Sortorder)
                    .ToList();
                // A Dropdown's table, as its [Lookup] code reads it (as the page designer shows it on its own fields).
                var picks = fills.Any(f => f.Datatype == FieldDataTypes.Reference) ? processCode.LookupTables(target) : new Dictionary<Guid, string>();
                processes.Add(new ButtonProcessDto
                {
                    Id = target.Id,
                    Name = target.Name,
                    Fields = fills.Select(f => new PageDesignFieldDto
                    {
                        Id = f.Id,
                        Code = f.Code,
                        Label = f.Label,
                        DataType = f.Datatype,
                        SortOrder = f.Sortorder,
                        PicksFrom = picks.TryGetValue(f.Id, out var table) ? TableFor(target.Id, table)?.Name : null
                    }).ToList()
                });
            }
            var rows = command is null ? null : processCode.Buttons(design).Commands.FirstOrDefault(c => c.Name.Equals(command, StringComparison.OrdinalIgnoreCase));
            return ServiceResult<ButtonChoicesDto>.Success(new ButtonChoicesDto
            {
                Table = rows?.Table is string name ? TableFor(templateId, name)?.Name : null,
                Processes = processes
            });
        }

        // "Add a row button…": the button on each row of the list whose command is given. A fill of the row's record (a Dropdown of the list's
        // table) names the rows' property that holds it - the one the command has, or one added to its rows named after the table, the
        // record read as the Dropdown shows one (its choices' code, else the table's usual text), so the Dropdown finds it when the form opens.
        public async Task<ServiceResult<PageDesignDto>> AddRowButtonAsync(Guid templateId, Guid? stepId, string command, AddButtonRequest request)
        {
            if (!processCode.Enabled)
                return Fail(Text.Of("common.devOnlyButtons"), HttpStatusCode.NotFound);
            var design = await templateRepository.GetDesignAsync(templateId);
            if (design is null || design.Isdeleted)
                return Fail(Text.Of("common.processNotFound"), HttpStatusCode.NotFound);
            if (processCode.Buttons(design).Commands.FirstOrDefault(c => c.Name.Equals(command, StringComparison.OrdinalIgnoreCase)) is not { } list)
                return Fail(Text.Of("pageDesigner.noCommand", new { name = command }));
            var (target, label, problem) = await ButtonOfAsync(request, list.Buttons);
            if (problem is not null)
                return Fail(problem);
            var table = list.Table is string name ? TableFor(templateId, name) : null;
            var fills = new List<(string Field, string From)>();
            Func<string, string>? record = null;
            foreach (var fill in request.Fills ?? [])
            {
                if (FilledField(target.Code, fill, fills) is { } refused)
                    return Fail(refused);
                var field = FormField(target.Code, fill.Field)!;
                if (!fill.Record)
                {
                    if (fill.From is not string from || !CodeNames.IsIdentifier(from))
                        return Fail(Text.Of("pageDesigner.chooseRowValue", new { field = field.Name }));
                    fills.Add((field.Name, from));
                    continue;
                }
                if (field.PropertyType != typeof(Reference))
                    return Fail(Text.Of("pageDesigner.notADropdown", new { field = field.Name }));
                var fieldId = field.GetCustomAttribute<FieldAttribute>()!.FieldId;
                if (processCode.LookupTables(target.Design).TryGetValue(fieldId, out var picks) && table is not null && !picks.Equals(table.Name, StringComparison.OrdinalIgnoreCase))
                    return Fail(Text.Of("pageDesigner.picksOtherTable", new { field = field.Name, picks, list = list.Name, table = table.Name }));
                if (list.Record is string held)
                {
                    fills.Add((field.Name, held));
                    continue;
                }
                if (table is not { HasId: true })
                    return Fail(Text.Of("pageDesigner.rowsHoldNoRecord", new { list = list.Name, field = field.Name }));
                var records = table.Name;
                var shown = DropdownShows(target.Design, fieldId, field.Name) ?? DataCatalog.DefaultText(table);
                record ??= row => DataCode.RowRecord(records, shown, row);
                fills.Add((field.Name, records));
            }
            var attribute = DataCode.RowAction(TypeName(target.Code, list.Namespace), label, DataCode.Fill(fills));
            if (processCode.AddRowButton(design, list.Name, attribute, record) is string error)
                return Fail(error);
            return await BuildAsync(templateId, stepId);
        }

        // "Add a start button…": the button on the process's pages (at the right of the header), filled from this page's fields.
        public async Task<ServiceResult<PageDesignDto>> AddStartButtonAsync(Guid templateId, Guid? stepId, AddButtonRequest request)
        {
            if (!processCode.Enabled)
                return Fail(Text.Of("common.devOnlyButtons"), HttpStatusCode.NotFound);
            var design = await templateRepository.GetDesignAsync(templateId);
            if (design is null || design.Isdeleted)
                return Fail(Text.Of("common.processNotFound"), HttpStatusCode.NotFound);
            var buttons = processCode.Buttons(design);
            var (target, label, problem) = await ButtonOfAsync(request, buttons.StartButtons);
            if (problem is not null)
                return Fail(problem);
            var fills = new List<(string Field, string From)>();
            foreach (var fill in request.Fills ?? [])
            {
                if (FilledField(target.Code, fill, fills) is { } refused)
                    return Fail(refused);
                var field = FormField(target.Code, fill.Field)!;
                var source = design.TemplateWorkflowFields.FirstOrDefault(f => !f.Isdeleted && f.Parentfieldid is null && f.Datatype != FieldDataTypes.Table
                    && f.Code.Equals(fill.From, StringComparison.OrdinalIgnoreCase));
                if (fill.Record || source is null)
                    return Fail(Text.Of("pageDesigner.chooseFillingField", new { field = field.Name }));
                fills.Add((field.Name, source.Code));
            }
            var attribute = DataCode.StartButton(TypeName(target.Code, buttons.Namespace), label, DataCode.Fill(fills));
            if (processCode.AddStartButton(design, attribute) is string error)
                return Fail(error);
            return await BuildAsync(templateId, stepId);
        }

        // "Add New / Edit / Delete…" (2026-12-06; RecordProcessService): the list's row button "Edit" - the record process's Dropdown gets
        // the row's record - and the page's start button that starts it empty. The process was just made, so its code does not run yet:
        // its class is named from its files (IProcessCodeWriter.NamesOf), and what the buttons fill is known (its Dropdown picks from the
        // list's table); each line is written only when the code compiles with it, as any button's.
        public async Task<ServiceResult<PageDesignDto>> AddRecordButtonsAsync(Guid templateId, Guid? stepId, string command, Guid processId, Guid dropdownId, string newLabel)
        {
            if (!processCode.Enabled)
                return Fail(Text.Of("common.devOnlyButtons"), HttpStatusCode.NotFound);
            var design = await templateRepository.GetDesignAsync(templateId);
            var target = await templateRepository.GetDesignAsync(processId);
            if (design is null || design.Isdeleted || target is null || target.Isdeleted)
                return Fail(Text.Of("common.processNotFound"), HttpStatusCode.NotFound);
            var buttons = processCode.Buttons(design);
            if (buttons.Commands.FirstOrDefault(c => c.Name.Equals(command, StringComparison.OrdinalIgnoreCase)) is not { } list)
                return Fail(Text.Of("pageDesigner.noCommand", new { name = command }));
            var editLabel = Text.Of("pageDesigner.editButton");
            if (list.Buttons.Any(b => b.Label.Equals(editLabel, StringComparison.OrdinalIgnoreCase)))
                return Fail(Text.Of("pageDesigner.listHasEdit", new { list = list.Name, label = editLabel }));
            if (buttons.StartButtons.Any(b => b.Label.Equals(newLabel, StringComparison.OrdinalIgnoreCase)))
                return Fail(Text.Of("pageDesigner.buttonTaken", new { label = newLabel }));
            if (processCode.NamesOf(target) is not { } names || target.TemplateWorkflowFields.FirstOrDefault(f => f.Id == dropdownId && !f.Isdeleted) is not { } dropdown)
                return Fail(Text.Of("pageDesigner.noCodeForButtons", new { process = target.Name }));
            if (list.Table is not string listed || TableFor(templateId, listed) is not { HasId: true } table)
                return Fail(Text.Of("pageDesigner.rowsNotOneTable", new { list = list.Name }));

            string TypeName(string? space) => space == names.Namespace ? names.ClassName : $"{names.Namespace}.{names.ClassName}";
            var shown = DropdownShows(target, dropdown.Id, dropdown.Code) ?? DataCatalog.DefaultText(table);
            Func<string, string>? record = list.Record is null ? row => DataCode.RowRecord(table.Name, shown, row) : null;
            var edit = DataCode.RowAction(TypeName(list.Namespace), editLabel, DataCode.Fill([(dropdown.Code, list.Record ?? table.Name)]));
            if (processCode.AddRowButton(design, list.Name, edit, record) is string error)
                return Fail(error);
            if (processCode.AddStartButton(design, DataCode.StartButton(TypeName(buttons.Namespace), newLabel, "")) is string startError)
                return Fail(startError);
            return await BuildAsync(templateId, stepId);
        }

        // A button taken out (command null: a start button) while its line is as the designer writes it.
        public async Task<ServiceResult<PageDesignDto>> RemoveButtonAsync(Guid templateId, Guid? stepId, string? command, string? label)
        {
            if (!processCode.Enabled)
                return Fail(Text.Of("pageDesigner.devOnlyRemoveButtons"), HttpStatusCode.NotFound);
            var design = await templateRepository.GetDesignAsync(templateId);
            if (design is null || design.Isdeleted)
                return Fail(Text.Of("common.processNotFound"), HttpStatusCode.NotFound);
            if (processCode.RemoveButton(design, command, label ?? string.Empty) is string error)
                return Fail(error);
            return await BuildAsync(templateId, stepId);
        }

        // The processes a button may start: the ones the caller may design whose code runs (typeof names its class, its fills its form's
        // fields) - reports and background processes too, and this process itself - by name.
        private async Task<List<(TemplateWorkflow Design, CompiledProcess Code)>> ButtonTargetsAsync()
        {
            var designable = await designAccess.DesignableAsync();
            return (await templateRepository.GetAllAsync())
                .Where(t => !t.Isdeleted && designable.Contains(t.Id))
                .Select(t => (Design: t, Code: CompiledOf(t.Id)))
                .Where(t => t.Code is { Instance: not null, FormType: not null })
                .OrderBy(t => t.Design.Name, StringComparer.OrdinalIgnoreCase)
                .Select(t => (t.Design, t.Code!))
                .ToList();
        }

        // The started process and the label, checked: a label of one line, not one this list's (or this page's) buttons have; a process
        // the caller may design whose code runs.
        private async Task<((TemplateWorkflow Design, CompiledProcess Code) Target, string Label, string? Problem)> ButtonOfAsync(
            AddButtonRequest request, IReadOnlyList<ButtonLine> existing)
        {
            var label = request.Label?.Trim() ?? string.Empty;
            if (label.Length == 0)
                return (default, label, Text.Of("pageDesigner.giveButtonLabel"));
            if (label.Length > ButtonLabelMax || label.Any(char.IsControl))
                return (default, label, Text.Of("pageDesigner.buttonLabelRule", new { max = ButtonLabelMax }));
            if (existing.Any(b => b.Label.Equals(label, StringComparison.OrdinalIgnoreCase)))
                return (default, label, Text.Of("pageDesigner.buttonTaken", new { label }));
            var target = (await ButtonTargetsAsync()).FirstOrDefault(t => t.Design.Id == request.ProcessId);
            if (target.Design is null)
                return (default, label, Text.Of("pageDesigner.chooseButtonProcess"));
            return (target, label, null);
        }

        // Why a fill cannot go into its field of the started form (null: it can): the field is one of the form's, not a list (a grid, files),
        // and filled once.
        private static string? FilledField(CompiledProcess code, ButtonFillRequest fill, List<(string Field, string From)> fills)
        {
            if (FormField(code, fill.Field) is not { } field || typeof(System.Collections.IList).IsAssignableFrom(field.PropertyType))
                return Text.Of("pageDesigner.startedHasNoField", new { field = fill.Field });
            return fills.Any(f => f.Field == field.Name) ? Text.Of("pageDesigner.filledTwice", new { field = field.Name }) : null;
        }

        // A field of a compiled process's form by its property name, as the catalog reads a button's Fill (null: the form has none).
        private static PropertyInfo? FormField(CompiledProcess code, string? name) =>
            name is not null && code.FormType!.GetProperty(name) is { } property && property.GetCustomAttribute<FieldAttribute>() is not null ? property : null;

        // The started process's class as a button names it: by its name in its own namespace, else by its full name.
        private static string TypeName(CompiledProcess code, string? space)
        {
            var type = code.Instance!.GetType();
            return type.Namespace == space ? type.Name : type.FullName!;
        }

        // The columns a Dropdown of the started process shows a record by, read from its choices as written (null: not found).
        private IReadOnlyList<string>? DropdownShows(TemplateWorkflow target, Guid fieldId, string code) =>
            processCode.FieldLocations(target, fieldId, code, null).FirstOrDefault(p => p.Kind == "Choices") is { } choices
            && processCode.ReadProcessFile(choices.Path) is string text
                ? DataCode.ShownBy(text)
                : null;

        // The buttons in the process's code as written now (PageDesignDto.Buttons), each with the process it starts by name - its class's as
        // written when no running process has that class.
        private async Task<List<PageButtonDto>> ButtonsOfAsync(TemplateWorkflow design)
        {
            var code = processCode.Buttons(design);
            var lines = code.Commands.SelectMany(c => c.Buttons.Select(b => (Command: (string?)c.Name, Line: b)))
                .Concat(code.StartButtons.Select(b => (Command: (string?)null, Line: b)))
                .ToList();
            if (lines.Count == 0)
                return [];
            var names = (await templateRepository.GetAllAsync()).ToDictionary(t => t.Id, t => t.Name);
            string Started(string target)
            {
                var name = target.Split('.')[^1];
                return catalog.Processes.FirstOrDefault(p => p.ClassName == name) is { } process && names.TryGetValue(process.TemplateId, out var named) ? named : name;
            }
            return lines.Select(x => new PageButtonDto
            {
                Command = x.Command,
                Label = x.Line.Label,
                Process = Started(x.Line.Target),
                File = x.Line.Shown,
                Path = x.Line.Path,
                Line = x.Line.Line
            }).ToList();
        }
    }
}
