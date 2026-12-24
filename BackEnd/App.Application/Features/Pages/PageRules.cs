using App.Application.Texts;
using App.Application.Contracts.Persistence;
using App.Application.Features.Engine;
using App.Application.Features.Processes;
using App.Domain.Entities;
using App.Sdk;
using Microsoft.Extensions.Logging;
using System.Text.Json;

namespace App.Application.Features.Pages
{
    /// <summary>Who a page is for: the process (Guid.Empty before it starts), who started it, who is looking/acting.</summary>
    /// <summary>Who a page is for; Arrival: the action that brought the request to this step (null: the first step).</summary>
    public sealed record PageSubject(Guid InstanceId, Guid InitiatorId, Guid ActorId, Arrival? Arrival = null);

    /// <summary>
    /// How a step shows its fields after the process code had its say: Modes (field -> ReadOnly /
    /// Editable / Required; missing = hidden), the fields whose value the code computes, the fields
    /// with a [Lookup] (a table's column too, SDK 1.17: one choice per row). ComputedColumns (SDK 1.17): the columns of an
    /// editable table whose cells the code sets, read-only in it. Failure: the code failed; the step's own modes are used and
    /// the user is told.
    /// </summary>
    public sealed class PageState
    {
        public Dictionary<Guid, string> Modes { get; init; } = new();
        public HashSet<Guid> Computed { get; init; } = new();
        public HashSet<Guid> Lookups { get; init; } = new();
        public HashSet<Guid> ComputedColumns { get; init; } = new();
        public bool HasRules { get; init; }
        public string? Failure { get; set; }
    }

    /// <summary>The page after a change: fields (modes, values, computed ones) and layout, as the backend decides them.</summary>
    public record PagePreviewDto
    {
        public List<PageFieldDto> Fields { get; set; } = new();
        public PageDto Page { get; set; } = new();
        public string? PageProblem { get; set; }
    }

    /// <summary>The values typed so far (by field GUID); nothing is saved.</summary>
    public record PagePreviewRequest(Dictionary<Guid, object?>? Values);

    /// <summary>The search text and the values typed so far (a lookup may depend on them).</summary>
    public record PageLookupRequest(string? Query, Dictionary<Guid, object?>? Values);

    /// <summary>A named query or command from page.js: its arguments and the values typed so far.</summary>
    public record PageCallRequest(Dictionary<Guid, object?>? Values, Dictionary<string, JsonElement>? Args);

    /// <summary>A named call's answer: its data (any JSON), or why it failed (for page.js).</summary>
    public record PageCallResult(object? Data, string? Failure, bool NotFound);

    /// <summary>A choice of a lookup field; Fills: other fields' values (normal form) to set when it is chosen.</summary>
    public record LookupItemDto
    {
        public object? Value { get; set; }
        public string Text { get; set; } = string.Empty;
        public string? Detail { get; set; }
        public Dictionary<Guid, object?> Fills { get; set; } = new();
    }

    /// <summary>
    /// The one place that runs a process's page hooks (SDK 1.1: [FieldStates], [Defaults], [Lookup],
    /// [Validate]) and applies them - layer 2 of page visibility. The code can only narrow what the
    /// step's settings (layer 1) allow: it can hide, make read-only or required, and compute values; it
    /// cannot show a hidden field or make a read-only one editable. The page (GET), the preview, the
    /// lookup and the engine (when an action is taken) all use this.
    /// </summary>
    public interface IPageRules
    {
        Task<PageState> EvaluateAsync(TemplateWorkflow design, TemplateWorkflowStep step, FormValues values, PageSubject who, bool withDefaults);

        Task<(List<LookupItemDto> Items, string? Failure)> LookupAsync(TemplateWorkflow design, TemplateWorkflowStep step, Guid fieldId, FormValues values, string query, PageSubject who);

        /// <summary>
        /// A field filled from elsewhere (a list's button) that lists choices: the choice with exactly its value is taken as
        /// chosen - its value and what comes with it are put in, as if the person had picked it. No such choice: nothing changes.
        /// </summary>
        Task ChooseAsync(TemplateWorkflow design, TemplateWorkflowStep step, Guid fieldId, FormValues values, PageSubject who);

        Task<List<string>> ValidateAsync(TemplateWorkflow design, TemplateWorkflowStep step, FormValues values, PageSubject who, Guid? actionId);

        /// <summary>
        /// Takes submitted values under the page rules: the code decides on the submitted values
        /// (tried on a copy), only fields still editable then are written, required ones are checked,
        /// computed values are set by the code. Errors are for the user; State is the page afterwards.
        /// </summary>
        Task<(PageState State, List<string> Errors)> TakeAsync(TemplateWorkflow design, TemplateWorkflowStep step, FormValues values,
            IReadOnlyDictionary<Guid, JsonElement>? submitted, PageSubject who);

        /// <summary>Runs the process's [Command(name)]; one marked ReadOnly (SDK 1.17) runs without writing.</summary>
        Task<PageCallResult> CallAsync(TemplateWorkflow design, TemplateWorkflowStep step, string name, FormValues values,
            IReadOnlyDictionary<string, JsonElement>? args, PageSubject who);

        /// <summary>Whether the process's command is marked [Command(ReadOnly = true)] (SDK 1.17): anyone who may see the process may run it.</summary>
        bool IsReadOnlyCommand(TemplateWorkflow design, string name);
    }

    public sealed class PageRules(
        IProcessCatalog catalog,
        IUserRepository userRepository,
        IPositionRepository positionRepository,
        IDepartmentRepository departmentRepository,
        IProcessDataStore dataStore,
        IProductTables tables,
        App.Application.Features.Files.IFileGate fileGate,
        App.Application.Features.Assignments.ITaskPeople taskPeople,
        ILogger<PageRules> logger) : IPageRules
    {
        public async Task<PageState> EvaluateAsync(TemplateWorkflow design, TemplateWorkflowStep step, FormValues values, PageSubject who, bool withDefaults)
        {
            var fields = ActiveFields(design);
            var modes = FormValues.ModesOf(step).Where(m => fields.ContainsKey(m.Key)).ToDictionary(m => m.Key, m => m.Value);
            var code = catalog.Check(design) is { Available: true, Code: { } compiled } ? compiled : null;
            var state = new PageState
            {
                Modes = modes,
                Lookups = code?.Lookups.Keys.Where(id => Shown(id, modes, fields)).ToHashSet() ?? [],
                HasRules = code?.FieldStates is not null
            };
            if (code is null || (code.FieldStates is null && code.FieldDefaults.Count == 0 && (!withDefaults || code.Defaults is null)))
                return state;

            var organization = await OrganizationAsync();
            // Defaults fill the first request: only fields the requester may edit.
            if (withDefaults && code.Defaults is not null)
            {
                var form = values.ToForm(code);
                if (Call(code, code.Defaults, typeof(PageRequest<>), ctx => [form, ctx], design, step, who, organization, null, out _) is string failure)
                    state.Failure = failure;
                else // a list from elsewhere: its grid rows get new Ids (FormValues, rule 3)
                    values.FromForm(code, form, fields, modes.Where(m => FieldModes.CanEdit(m.Value)).Select(m => m.Key), newRowIds: true);
            }
            // [FieldDefault]: a field read-only on this step gets the code's value, written here on the
            // server (the page cannot send a read-only value): while it is empty, or on every step when
            // the attribute says Refresh (e.g. the person acting now; the step's action saves it).
            foreach (var (fieldId, method) in code.FieldDefaults)
            {
                var refresh = method.GetCustomAttributes(typeof(FieldDefaultAttribute), false).OfType<FieldDefaultAttribute>().First().Refresh;
                if (!modes.TryGetValue(fieldId, out var mode) || FieldModes.CanEdit(mode) || !fields.TryGetValue(fieldId, out var field)
                    || (!refresh && values.Get(fieldId) is { ValueKind: not (JsonValueKind.Null or JsonValueKind.Undefined) }))
                    continue;
                var form = values.ToForm(code);
                if (Call(code, method, typeof(PageRequest<>), ctx => [form, ctx], design, step, who, organization, null, out var answer) is string failure)
                    state.Failure = failure;
                else if (answer is not null)
                    values.TrySet(field, answer);
            }
            if (code.FieldStates is not null)
            {
                var form = values.ToForm(code);
                object? request = null;
                if (Call(code, code.FieldStates, typeof(PageRequest<>), ctx => [form, ctx], design, step, who, organization, null, out request) is string failure)
                {
                    state.Failure = failure;
                    return state;
                }
                var asked = (IReadOnlyDictionary<Guid, FieldState>)request!.GetType().GetProperty(nameof(PageRequest<object>.States))!.GetValue(request)!;
                foreach (var (fieldId, narrowed) in asked)
                {
                    if (!modes.TryGetValue(fieldId, out var mode))
                        continue; // hidden on the step already: the code cannot show it
                    switch (narrowed)
                    {
                        case FieldState.Hidden:
                            modes.Remove(fieldId);
                            break;
                        case FieldState.ReadOnly:
                            modes[fieldId] = FieldModes.ReadOnly;
                            break;
                        case FieldState.Required when FieldModes.CanEdit(mode):
                            modes[fieldId] = FieldModes.Required;
                            break;
                        case FieldState.Computed:
                            modes[fieldId] = FieldModes.ReadOnly;
                            state.Computed.Add(fieldId);
                            break;
                    }
                }
                // A column the code computes (SDK 1.17): only in a table still shown and editable here; that table is taken
                // back whole from the form, so its rows carry the cells the code set.
                foreach (var (fieldId, narrowed) in asked)
                    if (narrowed == FieldState.Computed && fields.TryGetValue(fieldId, out var column) && column.Parentfieldid is Guid table
                        && modes.TryGetValue(table, out var tableMode) && FieldModes.CanEdit(tableMode))
                        state.ComputedColumns.Add(fieldId);
                state.Lookups.RemoveWhere(id => !Shown(id, modes, fields));
                values.FromForm(code, form, fields, state.Computed.Concat(TablesOf(state.ComputedColumns, fields)).ToList());
            }
            return state;
        }

        // A field the step shows: itself, or - a table's column - its table (SDK 1.17: a [Lookup] on a column, one choice per row).
        private static bool Shown(Guid fieldId, IReadOnlyDictionary<Guid, string> modes, IReadOnlyDictionary<Guid, TemplateWorkflowField> fields) =>
            modes.ContainsKey(fieldId) || (fields.TryGetValue(fieldId, out var field) && field.Parentfieldid is Guid table && modes.ContainsKey(table));

        // The tables these columns belong to.
        private static IEnumerable<Guid> TablesOf(IEnumerable<Guid> columns, IReadOnlyDictionary<Guid, TemplateWorkflowField> fields) =>
            columns.Select(c => fields[c].Parentfieldid).OfType<Guid>().Distinct();

        // A value a choice may fill: a field the person may edit here, or a column of a table they may edit that the code
        // does not compute (a choice made in a table's row fills that row, SDK 1.17).
        private static bool CanFill(PageState state, IReadOnlyDictionary<Guid, TemplateWorkflowField> fields, Guid target) =>
            state.Modes.TryGetValue(target, out var mode)
                ? FieldModes.CanEdit(mode)
                : fields.TryGetValue(target, out var column) && column.Parentfieldid is Guid table
                    && state.Modes.TryGetValue(table, out var tableMode) && FieldModes.CanEdit(tableMode) && !state.ComputedColumns.Contains(target);

        public async Task<(PageState State, List<string> Errors)> TakeAsync(TemplateWorkflow design, TemplateWorkflowStep step, FormValues values,
            IReadOnlyDictionary<Guid, JsonElement>? submitted, PageSubject who)
        {
            var fields = design.TemplateWorkflowFields.ToDictionary(f => f.Id);
            var fileErrors = new List<string>();
            foreach (var (fieldId, raw) in submitted ?? new Dictionary<Guid, JsonElement>())
                if (fields.TryGetValue(fieldId, out var field) && field.Datatype == FieldDataTypes.Files)
                    fileErrors.AddRange(await fileGate.CheckAsync(field.Label, raw, values.Get(fieldId), who.ActorId));
            if (fileErrors.Count > 0)
                return (await EvaluateAsync(design, step, values, who, withDefaults: false), fileErrors);
            // The grids whose rows carry an Id (SDK 1.18): a row keeps one only when this process's stored rows have it.
            var rowIds = catalog.Check(design).Code?.RowIdTables;
            var trial = values.Clone();
            trial.Accept(step, fields, submitted, rowIds);
            var decided = await EvaluateAsync(design, step, trial, who, withDefaults: false);
            // A column the code computes takes nothing typed into it: the code sets it again below.
            var errors = values.Accept(decided.Modes, fields, submitted, decided.ComputedColumns, rowIds);
            var after = await EvaluateAsync(design, step, values, who, withDefaults: false);
            if ((decided.Failure ?? after.Failure) is string failure)
                errors.Insert(0, failure);
            return (after, errors);
        }

        public async Task<PageCallResult> CallAsync(TemplateWorkflow design, TemplateWorkflowStep step, string name, FormValues values,
            IReadOnlyDictionary<string, JsonElement>? args, PageSubject who)
        {
            var code = catalog.Check(design) is { Available: true, Code: { } compiled } ? compiled : null;
            if (code is null || !code.Commands.TryGetValue(name, out var method))
                return new PageCallResult(null, Text.Of("pages.noCommand", new { name }), true);

            var form = values.ToForm(code);
            var plain = Plain(args);
            var organization = await OrganizationAsync();
            // A command may write; whether it does is the process developer's call. What it wrote is
            // kept only when it finishes without failing (CommandResult.Fail keeps nothing). One marked ReadOnly
            // (SDK 1.17) never writes, whoever runs it: readers of the process may run it.
            await using var transaction = await dataStore.BeginAsync();
            if (Call(code, method, typeof(CommandRequest<>), ctx => [form, ctx, plain], design, step, who, organization, null, out var answer,
                    write: !code.ReadOnlyCommands.Contains(name)) is string failure)
                return new PageCallResult(null, failure, false);
            if (answer is CommandResult { Failed: true } refused)
                return new PageCallResult(null, refused.Message ?? Text.Of("pages.commandRefused"), false);
            await transaction.CommitAsync();
            return new PageCallResult(answer is CommandResult done ? done.Data : answer, null, false);
        }

        public bool IsReadOnlyCommand(TemplateWorkflow design, string name) =>
            catalog.Check(design) is { Available: true, Code: { } code } && code.ReadOnlyCommands.Contains(name);

        // page.js's arguments as plain values: strings, decimals, booleans, null; lists and objects stay JSON text.
        private static Dictionary<string, object?> Plain(IReadOnlyDictionary<string, JsonElement>? args) =>
            (args ?? new Dictionary<string, JsonElement>()).ToDictionary(a => a.Key, a => a.Value.ValueKind switch
            {
                JsonValueKind.String => (object?)a.Value.GetString(),
                JsonValueKind.Number => a.Value.TryGetDecimal(out var number) ? number : a.Value.GetDouble(),
                JsonValueKind.True => true,
                JsonValueKind.False => false,
                JsonValueKind.Null or JsonValueKind.Undefined => null,
                _ => a.Value.GetRawText()
            }, StringComparer.OrdinalIgnoreCase);

        public async Task ChooseAsync(TemplateWorkflow design, TemplateWorkflowStep step, Guid fieldId, FormValues values, PageSubject who)
        {
            if (values.Get(fieldId) is not JsonElement stored)
                return;
            // What the box would hold: a text's value, a chosen record's text.
            var query = stored.ValueKind == JsonValueKind.String ? stored.GetString() ?? ""
                : stored.ValueKind == JsonValueKind.Object && stored.TryGetProperty("text", out var text) ? text.GetString() ?? "" : "";
            var state = await EvaluateAsync(design, step, values, who, withDefaults: false);
            var code = catalog.Check(design).Code;
            var fields = ActiveFields(design);
            if (query.Length == 0 || !state.Lookups.Contains(fieldId) || code is null || !code.Lookups.TryGetValue(fieldId, out var method) || !fields.TryGetValue(fieldId, out var field))
                return;
            var form = values.ToForm(code);
            if (Call(code, method, typeof(LookupRequest<>), ctx => [form, ctx, query], design, step, who, await OrganizationAsync(), null, out var answer) is not null)
                return;
            foreach (var item in ((System.Collections.IEnumerable)answer!).Cast<object>())
            {
                var type = item.GetType();
                var value = type.GetProperty("Value")!.GetValue(item);
                var scratch = FormValues.Parse(null);
                if (!scratch.TrySet(field, value) || scratch.Get(fieldId) is not JsonElement candidate || !Same(candidate, stored))
                    continue;
                values.TrySet(field, value);
                foreach (var (target, filled) in (IReadOnlyDictionary<Guid, object?>)type.GetProperty("Fills")!.GetValue(item)!)
                    if (state.Modes.TryGetValue(target, out var mode) && FieldModes.CanEdit(mode) && fields.TryGetValue(target, out var other))
                        values.TrySet(other, filled, fields);
                return;
            }
        }

        // The same value: equal text, or the same record (its Id).
        private static bool Same(JsonElement a, JsonElement b) =>
            a.ValueKind == JsonValueKind.Object && b.ValueKind == JsonValueKind.Object
                ? a.TryGetProperty("id", out var x) && b.TryGetProperty("id", out var y) && x.ToString().Equals(y.ToString(), StringComparison.OrdinalIgnoreCase)
                : a.ToString().Equals(b.ToString(), StringComparison.OrdinalIgnoreCase);

        public async Task<(List<LookupItemDto> Items, string? Failure)> LookupAsync(TemplateWorkflow design, TemplateWorkflowStep step, Guid fieldId, FormValues values, string query, PageSubject who)
        {
            var state = await EvaluateAsync(design, step, values, who, withDefaults: false);
            var code = catalog.Check(design).Code;
            if (!state.Lookups.Contains(fieldId) || code is null || !code.Lookups.TryGetValue(fieldId, out var method))
                return ([], null);

            var fields = ActiveFields(design);
            var form = values.ToForm(code);
            if (Call(code, method, typeof(LookupRequest<>), ctx => [form, ctx, query.Trim()], design, step, who, await OrganizationAsync(), null, out var answer) is string failure)
                return ([], failure);

            var items = new List<LookupItemDto>();
            foreach (var item in ((System.Collections.IEnumerable)answer!).Cast<object>())
            {
                var type = item.GetType();
                var fills = new Dictionary<Guid, object?>();
                foreach (var (target, value) in (IReadOnlyDictionary<Guid, object?>)type.GetProperty("Fills")!.GetValue(item)!)
                {
                    // Only fields this person may edit here are filled (a table's columns: the chosen row's), in their stored
                    // form (dates as yyyy-MM-dd).
                    if (!CanFill(state, fields, target) || !fields.TryGetValue(target, out var field))
                        continue;
                    var scratch = FormValues.Parse(null);
                    if (scratch.TrySet(field, value, fields))
                        fills[target] = scratch.Get(target) is JsonElement normal ? FormValues.ForScreen(field.Datatype, normal) : null;
                }
                items.Add(new LookupItemDto
                {
                    Value = type.GetProperty("Value")!.GetValue(item),
                    Text = (string)type.GetProperty("Text")!.GetValue(item)!,
                    Detail = (string?)type.GetProperty("Detail")!.GetValue(item),
                    Fills = fills
                });
            }
            return (items, null);
        }

        public async Task<List<string>> ValidateAsync(TemplateWorkflow design, TemplateWorkflowStep step, FormValues values, PageSubject who, Guid? actionId)
        {
            var code = catalog.Check(design).Code;
            if (code?.Validate is null)
                return [];
            var form = values.ToForm(code);
            if (Call(code, code.Validate, typeof(ValidationRequest<>), ctx => [form, ctx, null], design, step, who, await OrganizationAsync(), actionId, out var request) is string failure)
                return [failure];

            var labels = ActiveFields(design).ToDictionary(f => f.Key, f => f.Value.Label);
            var errors = (IReadOnlyList<(Guid? Field, string Message)>)request!.GetType().GetProperty("Errors")!.GetValue(request)!;
            return errors.Select(e => e.Field is Guid id && labels.TryGetValue(id, out var label) ? $"\"{label}\": {e.Message}" : e.Message).ToList();
        }

        // ---- Shared --------------------------------------------------------------------------------

        private static Dictionary<Guid, TemplateWorkflowField> ActiveFields(TemplateWorkflow design) =>
            design.TemplateWorkflowFields.Where(f => !f.Isdeleted).ToDictionary(f => f.Id);

        private async Task<OrganizationView> OrganizationAsync() =>
            new(await userRepository.GetAllAsync(), await positionRepository.GetAllAsync(), await departmentRepository.GetAllAsync());

        // Builds the request (with its context) and calls the hook
        // behind the shared guard. Returns the failure message, or null; request is the request object
        // (the hooks answer through it) or, for a method with a return value, that value.
        private string? Call(CompiledProcess code, System.Reflection.MethodInfo method, Type requestType, Func<IFlowContext, object?[]> arguments,
            TemplateWorkflow design, TemplateWorkflowStep step, PageSubject who, OrganizationView organization, Guid? actionId, out object? answer, bool write = false)
        {
            var actor = organization.FindPerson(who.ActorId) ?? new PersonInfo(who.ActorId, string.Empty, string.Empty, null, null, null, null);
            var initiator = organization.FindPerson(who.InitiatorId) ?? actor;
            var context = new FlowContext(who.InstanceId, design.Id, step.Id, actionId, initiator, actor, DateTime.UtcNow, organization,
                dataStore.For(code, write), tables, taskPeople, CancellationToken.None, who.Arrival?.ToSdk(organization));
            var request = Activator.CreateInstance(requestType.MakeGenericType(code.FormType!), arguments(context))!;
            var (returned, failure) = ProcessCodeGuard.Invoke(code, method, request, step.Id, logger);
            answer = method.ReturnType == typeof(void) ? request : returned;
            return failure;
        }
    }
}
