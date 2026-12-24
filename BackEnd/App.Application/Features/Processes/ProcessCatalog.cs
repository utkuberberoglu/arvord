using App.Application.Features.Engine;
using App.Domain.Entities;
using App.Sdk;
using Microsoft.Extensions.Logging;
using System.Reflection;

namespace App.Application.Features.Processes
{
    /// <summary>The process-code assembly handed over by the composition root (WebApp.API).</summary>
    public sealed record ProcessCodeAssembly(Assembly? Assembly);

    /// <summary>
    /// The process code (App.Processes) as the core sees it: found by reflection, tied to the design by
    /// GUID. Structural mistakes (bad GUID, wrong signature, duplicate) and mismatches with a template
    /// make only that process unavailable; other processes and the core keep working (README decision 8).
    /// </summary>
    public interface IProcessCatalog
    {
        /// <summary>Problems that affect every process (SDK major version, unreadable assembly).</summary>
        IReadOnlyList<string> AssemblyProblems { get; }

        IReadOnlyCollection<CompiledProcess> Processes { get; }

        /// <summary>The shared data modules (SDK 1.14): models several processes use.</summary>
        IReadOnlyCollection<CompiledModule> Modules { get; }

        /// <summary>Whether a path has a condition in code (a path without one is unconditional).</summary>
        bool HasCondition(Guid transitionId);

        /// <summary>Whether a step's enter (exit: false) or exit code runs (SDK 1.10).</summary>
        bool HasStepCode(Guid stepId, bool exit);

        /// <summary>Whether a sub-process's start forms code runs (SDK 1.15; by the relation's Id).</summary>
        bool HasSubProcessCode(Guid relationId);

        /// <summary>Whether an action has [Action] code that runs (the Flow designer's action panel, 2026-12-01).</summary>
        bool HasActionCode(Guid actionId);

        /// <summary>Whether the process can run with this design, and its code if it has any.</summary>
        ProcessCheck Check(TemplateWorkflow design);

        /// <summary>
        /// From now on the core sees this process-code assembly (a development machine compiles the code
        /// again when it changes). Calls already running finish on the code they started with.
        /// </summary>
        void Use(Assembly assembly);
    }

    /// <summary>
    /// Available: may be started and acted on. Code is null for a process without code (all paths
    /// unconditional, values stored as entered). Warnings do not block (e.g. code for a deleted path).
    /// </summary>
    public sealed record ProcessCheck(bool Available, CompiledProcess? Code, IReadOnlyList<string> Problems, IReadOnlyList<string> Warnings);

    public sealed class CompiledProcess
    {
        public Guid TemplateId { get; init; }
        public string ClassName { get; init; } = string.Empty;
        public Type? FormType { get; init; }
        public object? Instance { get; init; }
        public IReadOnlyDictionary<Guid, PropertyInfo> Fields { get; init; } = new Dictionary<Guid, PropertyInfo>();
        /// <summary>
        /// SDK 1.18: the grids (field Ids) whose row class has a [RowId] - their rows carry an Id kept from step to step
        /// (FormValues, its rules in one place).
        /// </summary>
        public IReadOnlySet<Guid> RowIdTables { get; init; } = new HashSet<Guid>();
        public IReadOnlyDictionary<Guid, MethodInfo> Transitions { get; init; } = new Dictionary<Guid, MethodInfo>();
        /// <summary>SDK 1.10 [StepEnter] / [StepExit]: a step's code on arriving and on leaving (one each per step).</summary>
        public IReadOnlyDictionary<Guid, MethodInfo> StepEnters { get; init; } = new Dictionary<Guid, MethodInfo>();
        public IReadOnlyDictionary<Guid, MethodInfo> StepExits { get; init; } = new Dictionary<Guid, MethodInfo>();
        /// <summary>SDK 1.15 [SubProcess]: the start forms of a sub-process a step starts, by the relation's Id (one each).</summary>
        public IReadOnlyDictionary<Guid, MethodInfo> SubProcesses { get; init; } = new Dictionary<Guid, MethodInfo>();
        /// <summary>An action's handlers (SDK 1.8: several), in method-name order.</summary>
        public IReadOnlyDictionary<Guid, IReadOnlyList<MethodInfo>> Actions { get; init; } = new Dictionary<Guid, IReadOnlyList<MethodInfo>>();

        // Page hooks (SDK 1.1): each optional, at most one per process (lookups: one per field).
        public MethodInfo? FieldStates { get; init; }
        public MethodInfo? Defaults { get; init; }
        public MethodInfo? Validate { get; init; }
        public IReadOnlyDictionary<Guid, MethodInfo> Lookups { get; init; } = new Dictionary<Guid, MethodInfo>();
        /// <summary>SDK 1.5 [FieldDefault]: a field's value where it is read-only and empty (one per field).</summary>
        public IReadOnlyDictionary<Guid, MethodInfo> FieldDefaults { get; init; } = new Dictionary<Guid, MethodInfo>();

        /// <summary>SDK 1.17 [Cancelled]: the process's code when an administrator cancels it (at most one).</summary>
        public MethodInfo? Cancelled { get; init; }

        // Named queries and commands of the pages (SDK 1.2), by name (case does not matter).
        public IReadOnlyDictionary<string, MethodInfo> Commands { get; init; } = new Dictionary<string, MethodInfo>(StringComparer.OrdinalIgnoreCase);

        /// <summary>
        /// The commands marked [Command(ReadOnly = true)] (SDK 1.17), by name: they run without writing, and anyone who may
        /// see the process may run them on its task pages.
        /// </summary>
        public IReadOnlySet<string> ReadOnlyCommands { get; init; } = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        /// <summary>SDK 1.17 [StartButton]s: the buttons on the process's pages that start another process.</summary>
        public IReadOnlyList<ListAction> StartButtons { get; init; } = [];

        /// <summary>A command's [RowAction]s (a report's rows, SDK 1.14): the buttons on the rows it answers, by command name.</summary>
        public IReadOnlyDictionary<string, IReadOnlyList<ListAction>> CommandActions { get; init; } =
            new Dictionary<string, IReadOnlyList<ListAction>>(StringComparer.OrdinalIgnoreCase);

        /// <summary>SDK 1.14 [DataList]: the process's list pages, by list GUID.</summary>
        public IReadOnlyDictionary<Guid, ProcessList> Lists { get; init; } = new Dictionary<Guid, ProcessList>();

        /// <summary>The process's data models (SDK 1.2), each with its table in the process schema.</summary>
        public IReadOnlyList<DataModelInfo> DataModels { get; init; } = [];

        /// <summary>The shared modules' models (SDK 1.14) the process reads and writes as its own (modules without problems).</summary>
        public IReadOnlyList<DataModelInfo> SharedModels { get; init; } = [];

        /// <summary>
        /// Every process's models the process reads and writes as its own (2026-12-06: a process uses another process's tables, which
        /// stay that process's) - those of the processes whose code has no problems, its own among them; the same list for every process
        /// of one assembly.
        /// </summary>
        public IReadOnlyList<DataModelInfo> ProcessModels { get; init; } = [];

        /// <summary>The process's migration files (SDK 1.7), in name order; each runs once at start.</summary>
        public IReadOnlyList<DataMigration> Migrations { get; init; } = [];

        /// <summary>Mistakes in the code itself; any of them makes the process unavailable.</summary>
        public IReadOnlyList<string> Problems { get; init; } = [];
    }

    /// <summary>A list page a process declares ([DataList], SDK 1.14): its settings and the method that answers its rows.</summary>
    public sealed record ProcessList(DataListAttribute Attribute, MethodInfo Method, IReadOnlyList<ListAction> Actions);

    /// <summary>
    /// A [RowAction]: start TemplateId with its start form filled from the row; shown where the row's When is true. A
    /// [StartButton] (SDK 1.17) is the same without a row: filled from the page's fields, When always null.
    /// </summary>
    public sealed record ListAction(string Label, Guid TemplateId, IReadOnlyList<ListFill> Fills, string? When);

    /// <summary>
    /// From goes into FieldId (a table's: its ColumnId, one row): a row button's From is the row's property, a start
    /// button's the Id ("D") of the page's field whose value goes in.
    /// </summary>
    public sealed record ListFill(Guid FieldId, Guid? ColumnId, string From);

    /// <summary>
    /// A shared data module (SDK 1.14): the [DataModule] class and the models in its namespace, used by every process.
    /// A module with problems shares nothing; a process that points to its models is unavailable until it is fixed.
    /// </summary>
    public sealed class CompiledModule
    {
        /// <summary>The [DataModule] GUID; its migrations are recorded under it (process.DataMigrations).</summary>
        public Guid ModuleId { get; init; }
        public string ClassName { get; init; } = string.Empty;
        public IReadOnlyList<DataModelInfo> DataModels { get; init; } = [];
        public IReadOnlyList<DataMigration> Migrations { get; init; } = [];
        public IReadOnlyList<string> Problems { get; init; } = [];
    }

    public sealed class ProcessCatalog : IProcessCatalog
    {
        /// <summary>What one assembly gives; replaced as a whole, never changed in place.</summary>
        private sealed class Loaded
        {
            public Dictionary<Guid, CompiledProcess> ByTemplate { get; } = new();
            public List<CompiledModule> Modules { get; } = new();
            public Dictionary<Guid, Guid> ConditionOwner { get; } = new(); // transition -> template
            public List<string> AssemblyProblems { get; } = new();
        }

        private readonly ILogger<ProcessCatalog> logger;
        private volatile Loaded current;

        public ProcessCatalog(ProcessCodeAssembly code, ILogger<ProcessCatalog> logger)
        {
            this.logger = logger;
            current = Read(code.Assembly);
        }

        public IReadOnlyList<string> AssemblyProblems => current.AssemblyProblems;
        public IReadOnlyCollection<CompiledProcess> Processes => current.ByTemplate.Values;
        public IReadOnlyCollection<CompiledModule> Modules => current.Modules;

        public bool HasCondition(Guid transitionId) => current.ConditionOwner.ContainsKey(transitionId);

        public bool HasStepCode(Guid stepId, bool exit) =>
            current.ByTemplate.Values.Any(p => (exit ? p.StepExits : p.StepEnters).ContainsKey(stepId));

        public bool HasSubProcessCode(Guid relationId) => current.ByTemplate.Values.Any(p => p.SubProcesses.ContainsKey(relationId));

        public bool HasActionCode(Guid actionId) => current.ByTemplate.Values.Any(p => p.Actions.ContainsKey(actionId));

        public void Use(Assembly assembly) => current = Read(assembly);

        private Loaded Read(Assembly? assembly)
        {
            var loaded = new Loaded();
            if (assembly is not null)
                Load(assembly, loaded);
            foreach (var problem in loaded.AssemblyProblems)
                logger.LogError("Process code: {Problem}", problem);
            foreach (var module in loaded.Modules)
                foreach (var problem in module.Problems)
                    logger.LogError("Data module {Class} ({Module}): {Problem}", module.ClassName, module.ModuleId, problem);
            foreach (var process in loaded.ByTemplate.Values)
                foreach (var problem in process.Problems)
                    logger.LogError("Process code {Class} ({Template}): {Problem}", process.ClassName, process.TemplateId, problem);
            return loaded;
        }

        public ProcessCheck Check(TemplateWorkflow design)
        {
            var state = current;
            var problems = new List<string>(state.AssemblyProblems);
            var warnings = new List<string>();
            state.ByTemplate.TryGetValue(design.Id, out var code);
            if (code is null)
                return new ProcessCheck(problems.Count == 0, null, problems, warnings);

            problems.AddRange(code.Problems);

            var fields = design.TemplateWorkflowFields.ToDictionary(f => f.Id);
            foreach (var field in fields.Values.Where(f => !f.Isdeleted && f.Parentfieldid is null))
            {
                // A field the code does not have yet (added in the designer, not built) is harmless:
                // rules just cannot read it. A wrong type would break reading it: that one is a problem.
                if (!code.Fields.TryGetValue(field.Id, out var property))
                    warnings.Add($"The form {code.FormType?.Name} has no property for the field \"{field.Label}\" yet; it appears as soon as the code compiles.");
                else if (!FieldDataTypes.Accepts(field.Datatype, property.PropertyType))
                    problems.Add($"{code.FormType?.Name}.{property.Name} cannot hold a {field.Datatype} value (field \"{field.Label}\").");
            }
            foreach (var lookupField in code.Lookups.Keys)
                if (!fields.TryGetValue(lookupField, out var listed) || listed.Isdeleted)
                    warnings.Add($"{code.ClassName}.{code.Lookups[lookupField].Name} lists choices for a field that is not in this process ({lookupField}).");
            foreach (var defaultField in code.FieldDefaults.Keys)
                if (!fields.TryGetValue(defaultField, out var given) || given.Isdeleted)
                    warnings.Add($"{code.ClassName}.{code.FieldDefaults[defaultField].Name} gives a value to a field that is not in this process ({defaultField}).");
            // The code is ahead of a version (a field added in the designer, not in a version yet) or behind it
            // (a field deleted): harmless, the value is simply not read or kept on this version.
            foreach (var (fieldId, property) in code.Fields)
                if (!fields.ContainsKey(fieldId))
                    warnings.Add($"{code.FormType?.Name}.{property.Name} is for a field that is not in this version of the process ({fieldId}); it is not read or kept here.");

            var transitions = design.TemplateWorkflowSteps.SelectMany(s => s.TemplateWorkflowTransitionFromSteps).Select(t => t.Id).ToHashSet();
            foreach (var (transitionId, method) in code.Transitions)
                if (!transitions.Contains(transitionId))
                    warnings.Add($"{code.ClassName}.{method.Name} is the condition of a path that is not in this process ({transitionId}).");

            var stepIds = design.TemplateWorkflowSteps.Select(s => s.Id).ToHashSet();
            foreach (var (stepId, method) in code.StepEnters.Concat(code.StepExits))
                if (!stepIds.Contains(stepId))
                    warnings.Add($"{code.ClassName}.{method.Name} is the code of a step that is not in this process ({stepId}).");

            var relations = design.TemplateWorkflowSteps.SelectMany(s => s.TemplateWorkflowRelations).Select(r => r.Id).ToHashSet();
            foreach (var (relationId, method) in code.SubProcesses)
                if (!relations.Contains(relationId))
                    warnings.Add($"{code.ClassName}.{method.Name} gives the start forms of a sub-process that is not in this process ({relationId}).");

            var actions = design.TemplateWorkflowSteps.SelectMany(s => s.TemplateWorkflowStepActions).Select(a => a.Id).ToHashSet();
            foreach (var (actionId, methods) in code.Actions)
                if (!actions.Contains(actionId))
                    foreach (var method in methods)
                        warnings.Add($"{code.ClassName}.{method.Name} handles an action that is not in this process ({actionId}).");

            return new ProcessCheck(problems.Count == 0, code, problems, warnings);
        }

        // ---- Loading ------------------------------------------------------------------------------

        private static void Load(Assembly assembly, Loaded into)
        {
            // The contract's major version must match the one this core ships (README decision 8).
            var sdk = typeof(IFlowContext).Assembly.GetName();
            var coreSdk = sdk.Version;
            var usedSdk = assembly.GetReferencedAssemblies().FirstOrDefault(a => a.Name == sdk.Name)?.Version;
            if (usedSdk is not null && coreSdk is not null && usedSdk.Major != coreSdk.Major)
            {
                into.AssemblyProblems.Add($"{assembly.GetName().Name} was built for App.Sdk {usedSdk.Major}.x; this version of the product supports {coreSdk.Major}.x. Rebuild it against App.Sdk {coreSdk.Major}.x.");
                return;
            }

            Type[] types;
            try
            {
                types = assembly.GetTypes();
            }
            catch (ReflectionTypeLoadException exception)
            {
                into.AssemblyProblems.Add($"{assembly.GetName().Name} could not be read: {exception.LoaderExceptions.FirstOrDefault()?.Message}");
                types = exception.Types.Where(t => t is not null).ToArray()!;
            }

            // The shared modules first: the processes' models may point to theirs.
            foreach (var type in types.Where(t => t.IsClass && !t.IsAbstract))
            {
                DataModuleAttribute? module;
                try
                {
                    module = type.GetCustomAttribute<DataModuleAttribute>();
                }
                catch (Exception exception)
                {
                    into.AssemblyProblems.Add($"{type.Name}: the [DataModule] GUID is not valid ({exception.Message}).");
                    continue;
                }
                if (module is null)
                    continue;
                var problems = new List<string>();
                if (into.Modules.FirstOrDefault(m => m.ModuleId == module.ModuleId) is { } same)
                    problems.Add($"{type.Name} and {same.ClassName} both claim module {module.ModuleId}.");
                if (types.Any(t => t.Namespace == type.Namespace && t.IsDefined(typeof(ProcessAttribute), false)))
                    problems.Add($"{type.Name}: a module's folder holds no process; put the process in a folder of its own.");
                into.Modules.Add(new CompiledModule
                {
                    ModuleId = module.ModuleId,
                    ClassName = type.Name,
                    DataModels = App.Application.Features.Processes.DataModels.Find(type, problems),
                    Migrations = App.Application.Features.Processes.DataModels.Migrations(type),
                    Problems = problems
                });
            }
            // A module's tables carry no owner's name: two modules asking for the same table both wait until one is renamed.
            var clashes = into.Modules.SelectMany(m => m.DataModels.Select(d => (Module: m, d.Table)))
                .GroupBy(x => x.Table, StringComparer.OrdinalIgnoreCase).Where(g => g.Count() > 1)
                .SelectMany(g => g.Select(x => (x.Module, Problem: $"The table process.{g.Key} is asked for by more than one data module ({string.Join(", ", g.Select(c => c.Module.ClassName))}).")))
                .ToList();
            for (var i = 0; i < into.Modules.Count; i++)
                if (clashes.Where(c => c.Module == into.Modules[i]).Select(c => c.Problem).ToList() is { Count: > 0 } found)
                    into.Modules[i] = new CompiledModule
                    {
                        ModuleId = into.Modules[i].ModuleId,
                        ClassName = into.Modules[i].ClassName,
                        DataModels = into.Modules[i].DataModels,
                        Migrations = into.Modules[i].Migrations,
                        Problems = [.. into.Modules[i].Problems, .. found]
                    };
            var shared = into.Modules.Where(m => m.Problems.Count == 0).SelectMany(m => m.DataModels).ToList();
            var broken = into.Modules.Where(m => m.Problems.Count > 0).ToList();
            // The processes' [DataModel] classes (those in a process's namespace): a process's models may point to another process's
            // (2026-12-06). IsDefined reads no GUID, so a bad one is still the owner's problem alone.
            var processSpaces = types.Where(t => t.IsClass && !t.IsAbstract && t.IsDefined(typeof(ProcessAttribute), false)).Select(t => t.Namespace).ToHashSet();
            var processModelTypes = types.Where(t => t.IsClass && processSpaces.Contains(t.Namespace) && t.IsDefined(typeof(DataModelAttribute), false)).ToList();
            // Every healthy process's models, filled once all are compiled; each process holds this one list (ProcessModels).
            var processModels = new List<DataModelInfo>();
            var problemsOf = new Dictionary<Guid, List<string>>();

            foreach (var type in types.Where(t => t.IsClass && !t.IsAbstract))
            {
                ProcessAttribute? marker;
                try
                {
                    marker = type.GetCustomAttribute<ProcessAttribute>();
                }
                catch (Exception exception)
                {
                    into.AssemblyProblems.Add($"{type.Name}: the [Process] GUID is not valid ({exception.Message}).");
                    continue;
                }
                if (marker is null)
                    continue;

                var problems = new List<string>();
                var others = processModelTypes.Where(t => t.Namespace != type.Namespace).ToList();
                var compiled = Compile(type, marker.TemplateId, shared, broken, others, processModels, problems);
                if (into.ByTemplate.TryGetValue(compiled.TemplateId, out var other))
                {
                    var duplicate = $"{type.Name} and {other.ClassName} both claim process {compiled.TemplateId}.";
                    into.ByTemplate[compiled.TemplateId] = new CompiledProcess { TemplateId = compiled.TemplateId, ClassName = type.Name, Problems = [duplicate] };
                    problemsOf.Remove(compiled.TemplateId);
                    continue;
                }
                into.ByTemplate[compiled.TemplateId] = compiled;
                problemsOf[compiled.TemplateId] = problems;
                foreach (var transitionId in compiled.Transitions.Keys)
                    into.ConditionOwner[transitionId] = compiled.TemplateId;
            }

            // A process whose models point to a model no process without problems has (its process's code has problems) waits for that
            // one to be fixed, as one pointing to a module with problems does: its own problem says whose - a table never stays unmapped
            // under a process that runs. Again until nothing changes: a process pointing to one that waits waits too.
            for (var changed = true; changed;)
            {
                changed = false;
                var usable = into.ByTemplate.Values.Where(p => p.Problems.Count == 0).SelectMany(p => p.DataModels).Select(m => m.Type).ToHashSet();
                foreach (var process in into.ByTemplate.Values.Where(p => p.Problems.Count == 0 && problemsOf.ContainsKey(p.TemplateId)).ToList())
                {
                    if (process.DataModels.SelectMany(m => m.References).Select(r => r.Target)
                            .FirstOrDefault(t => processModelTypes.Contains(t) && !usable.Contains(t)) is not { } target)
                        continue;
                    var owner = into.ByTemplate.Values.FirstOrDefault(o => o.Problems.Count > 0 && o.DataModels.Any(m => m.Type == target));
                    problemsOf[process.TemplateId].Add(owner is null
                        ? $"It uses {target.Name} of another process ({target.Namespace}), whose code has problems."
                        : $"It uses {target.Name} of the process {owner.ClassName}, whose code has problems: {owner.Problems[0]}");
                    changed = true;
                }
            }
            processModels.AddRange(into.ByTemplate.Values.Where(p => p.Problems.Count == 0).SelectMany(p => p.DataModels).DistinctBy(m => m.Type));
        }

        // problems: the process's own list (CompiledProcess.Problems), which Load adds to when a process it uses has problems.
        private static CompiledProcess Compile(Type type, Guid templateId, IReadOnlyList<DataModelInfo> shared, IReadOnlyList<CompiledModule> broken,
            IReadOnlyCollection<Type> others, IReadOnlyList<DataModelInfo> processModels, List<string> problems)
        {
            var formType = FormTypeOf(type);
            if (formType is null)
            {
                problems.Add($"{type.Name} must derive from ProcessDefinition<TForm>.");
                return new CompiledProcess { TemplateId = templateId, ClassName = type.Name, Problems = problems };
            }

            object? instance = null;
            try
            {
                instance = Activator.CreateInstance(type);
            }
            catch (Exception exception)
            {
                problems.Add($"{type.Name} could not be created (it needs a public parameterless constructor): {exception.InnerException?.Message ?? exception.Message}");
            }

            var fields = new Dictionary<Guid, PropertyInfo>();
            foreach (var property in formType.GetProperties(BindingFlags.Public | BindingFlags.Instance))
            {
                var fieldId = Read<FieldAttribute, Guid>(property, a => a.FieldId, problems, $"{formType.Name}.{property.Name}");
                if (fieldId is not Guid id)
                    continue;
                if (!property.CanRead || !property.CanWrite)
                    problems.Add($"{formType.Name}.{property.Name} needs a public getter and setter.");
                else if (!fields.TryAdd(id, property))
                    problems.Add($"{formType.Name}.{property.Name} and {fields[id].Name} point to the same field {id}.");
            }
            // The grids whose rows carry an Id (SDK 1.18): a row class with one [RowId] Guid property (FormValues.RowIdOf).
            var rowIdTables = new HashSet<Guid>();
            foreach (var (id, property) in fields)
            {
                if (!property.PropertyType.IsGenericType || property.PropertyType.GetGenericTypeDefinition() != typeof(List<>))
                    continue;
                var rowType = property.PropertyType.GetGenericArguments()[0];
                var marked = rowType.GetProperties().Where(p => p.IsDefined(typeof(RowIdAttribute), false)).ToList();
                if (marked.Count == 0)
                    continue;
                if (FormValues.RowIdOf(rowType) is null)
                    problems.Add($"{formType.Name}.{rowType.Name}: [RowId] goes on one property, \"public Guid RowId {{ get; set; }}\".");
                else
                    rowIdTables.Add(id);
            }

            var transitionRequest = typeof(TransitionRequest<>).MakeGenericType(formType);
            var actionRequest = typeof(ActionRequest<>).MakeGenericType(formType);
            var pageRequest = typeof(PageRequest<>).MakeGenericType(formType);
            var lookupRequest = typeof(LookupRequest<>).MakeGenericType(formType);
            var validationRequest = typeof(ValidationRequest<>).MakeGenericType(formType);
            var lookupItems = typeof(IEnumerable<>).MakeGenericType(typeof(LookupItem<>).MakeGenericType(formType));
            var transitions = new Dictionary<Guid, MethodInfo>();
            var actions = new Dictionary<Guid, List<MethodInfo>>();
            var stepRequest = typeof(StepRequest<>).MakeGenericType(formType);
            var stepEnters = new Dictionary<Guid, MethodInfo>();
            var stepExits = new Dictionary<Guid, MethodInfo>();
            var subProcessRequest = typeof(SubProcessRequest<>).MakeGenericType(formType);
            var subProcesses = new Dictionary<Guid, MethodInfo>();
            var models = App.Application.Features.Processes.DataModels.Find(type, problems, shared, others);
            // A process pointing to a module that has problems waits for the module to be fixed.
            foreach (var module in broken)
                foreach (var model in module.DataModels)
                    if (models.Any(m => m.References.Any(r => r.Target == model.Type)))
                        problems.Add($"It uses {model.Type.Name} of the data module {module.ClassName}, which has problems: {module.Problems[0]}");
            var lookups = new Dictionary<Guid, MethodInfo>();
            var fieldDefaults = new Dictionary<Guid, MethodInfo>();
            var commandRequest = typeof(CommandRequest<>).MakeGenericType(formType);
            var commands = new Dictionary<string, MethodInfo>(StringComparer.OrdinalIgnoreCase);
            var readOnlyCommands = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var lists = new Dictionary<Guid, ProcessList>();
            var commandActions = new Dictionary<string, IReadOnlyList<ListAction>>(StringComparer.OrdinalIgnoreCase);
            var cancelRequest = typeof(CancelRequest<>).MakeGenericType(formType);
            MethodInfo? fieldStates = null, defaults = null, validate = null, cancelled = null;
            // One method per page hook: a second one is a mistake, not a choice.
            MethodInfo? Single(MethodInfo? found, MethodInfo method, Type request, string hook, string where)
            {
                if (!Fits(method, request, typeof(void)))
                {
                    problems.Add($"{where} must be public void {method.Name}({request.Name.Split('`')[0]}<{formType.Name}> request).");
                    return found;
                }
                if (found is not null)
                {
                    problems.Add($"{where} and {found.Name} are both [{hook}]; keep one.");
                    return found;
                }
                return method;
            }
            foreach (var method in type.GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static))
            {
                var where = $"{type.Name}.{method.Name}";
                // The row buttons belong to the rows the method answers: a list's or a command's (read once).
                var rowActions = method.IsDefined(typeof(RowActionAttribute), false) ? RowActions(method, problems, where) : [];
                if (method.IsDefined(typeof(RowActionAttribute), false) && !method.IsDefined(typeof(CommandAttribute), false) && !method.IsDefined(typeof(DataListAttribute), false))
                    problems.Add($"{where}: a [RowAction] goes next to the [DataList] or [Command] that answers the rows.");
                if (Read<TransitionAttribute, Guid>(method, a => a.TransitionId, problems, where) is Guid transitionId)
                {
                    if (!Fits(method, transitionRequest, typeof(bool)))
                        problems.Add($"{where} must be public bool {method.Name}(TransitionRequest<{formType.Name}> request).");
                    else if (!transitions.TryAdd(transitionId, method))
                        problems.Add($"{where} and {transitions[transitionId].Name} are both the condition of path {transitionId}.");
                }
                if (Read<ActionAttribute, Guid>(method, a => a.ActionId, problems, where) is Guid actionId)
                {
                    if (!Fits(method, actionRequest, typeof(ActionResult)))
                        problems.Add($"{where} must be public ActionResult {method.Name}(ActionRequest<{formType.Name}> request).");
                    else if (actions.TryGetValue(actionId, out var handlers))
                        handlers.Add(method);
                    else
                        actions[actionId] = [method];
                }
                if (Read<StepEnterAttribute, Guid>(method, a => a.StepId, problems, where) is Guid enterStep)
                    OneStepCode(stepEnters, enterStep, method, stepRequest, "StepEnter", where, formType, problems);
                if (Read<StepExitAttribute, Guid>(method, a => a.StepId, problems, where) is Guid exitStep)
                    OneStepCode(stepExits, exitStep, method, stepRequest, "StepExit", where, formType, problems);
                if (Read<SubProcessAttribute, Guid>(method, a => a.RelationId, problems, where) is Guid relationId)
                {
                    if (!GivesForms(method, subProcessRequest))
                        problems.Add($"{where} must be public IEnumerable<TheStartedProcessForm> {method.Name}(SubProcessRequest<{formType.Name}> request).");
                    else if (!subProcesses.TryAdd(relationId, method))
                        problems.Add($"{where} and {subProcesses[relationId].Name} are both the [SubProcess] of {relationId}.");
                }
                if (method.IsDefined(typeof(FieldStatesAttribute), false))
                    fieldStates = Single(fieldStates, method, pageRequest, "FieldStates", where);
                if (method.IsDefined(typeof(DefaultsAttribute), false))
                    defaults = Single(defaults, method, pageRequest, "Defaults", where);
                if (method.IsDefined(typeof(ValidateAttribute), false))
                    validate = Single(validate, method, validationRequest, "Validate", where);
                if (method.IsDefined(typeof(CancelledAttribute), false))
                {
                    // One per process, answering as an action handler does (Continue / Reject).
                    if (!Fits(method, cancelRequest, typeof(ActionResult)))
                        problems.Add($"{where} must be public ActionResult {method.Name}(CancelRequest<{formType.Name}> request).");
                    else if (cancelled is not null)
                        problems.Add($"{where} and {cancelled.Name} are both [Cancelled]; keep one.");
                    else
                        cancelled = method;
                }
                if (method.GetCustomAttribute<CommandAttribute>() is { } command)
                {
                    // Any answer: data for page.js, or a CommandResult (Ok / Fail).
                    if (!Fits(method, commandRequest, method.ReturnType) || method.ReturnType == typeof(void))
                        problems.Add($"{where} must be public <any type> {method.Name}(CommandRequest<{formType.Name}> request).");
                    else if (string.IsNullOrWhiteSpace(command.Name) || !commands.TryAdd(command.Name, method))
                        problems.Add($"{where}: the command name \"{command.Name}\" is empty or used twice.");
                    else
                    {
                        if (command.ReadOnly)
                            readOnlyCommands.Add(command.Name);
                        if (rowActions.Count > 0)
                            commandActions[command.Name] = rowActions;
                    }
                }
                if (Read<DataListAttribute, Guid>(method, a => a.ListId, problems, where) is Guid listId)
                {
                    var list = method.GetCustomAttribute<DataListAttribute>()!;
                    if (!Fits(method, commandRequest, method.ReturnType) || method.ReturnType == typeof(void))
                        problems.Add($"{where} must be public <rows> {method.Name}(CommandRequest<{formType.Name}> request).");
                    else if (string.IsNullOrWhiteSpace(list.Title) || string.IsNullOrWhiteSpace(list.Columns))
                        problems.Add($"{where}: a [DataList] needs a title and Columns.");
                    else if (!lists.TryAdd(listId, new ProcessList(list, method, rowActions)))
                        problems.Add($"{where} and {lists[listId].Method.Name} are both list {listId}.");
                }
                if (Read<LookupAttribute, Guid>(method, a => a.FieldId, problems, where) is Guid lookupField)
                {
                    // Any sequence of choices will do (an array, a List, a yield method).
                    if (!Fits(method, lookupRequest, method.ReturnType) || !lookupItems.IsAssignableFrom(method.ReturnType))
                        problems.Add($"{where} must be public IEnumerable<LookupItem<{formType.Name}>> {method.Name}(LookupRequest<{formType.Name}> request).");
                    else if (!lookups.TryAdd(lookupField, method))
                        problems.Add($"{where} and {lookups[lookupField].Name} both list the choices of field {lookupField}.");
                }
                if (Read<FieldDefaultAttribute, Guid>(method, a => a.FieldId, problems, where) is Guid defaultField)
                {
                    if (!Fits(method, pageRequest, method.ReturnType) || method.ReturnType == typeof(void))
                        problems.Add($"{where} must be public <the field's type> {method.Name}(PageRequest<{formType.Name}> request).");
                    else if (!fieldDefaults.TryAdd(defaultField, method))
                        problems.Add($"{where} and {fieldDefaults[defaultField].Name} both give field {defaultField} its value.");
                }
            }

            return new CompiledProcess
            {
                TemplateId = templateId,
                ClassName = type.Name,
                FormType = formType,
                Instance = instance,
                Fields = fields,
                RowIdTables = rowIdTables,
                Transitions = transitions,
                Actions = actions.ToDictionary(a => a.Key, a => (IReadOnlyList<MethodInfo>)a.Value.OrderBy(m => m.Name, StringComparer.Ordinal).ToList()),
                FieldStates = fieldStates,
                Defaults = defaults,
                Validate = validate,
                StepEnters = stepEnters,
                StepExits = stepExits,
                SubProcesses = subProcesses,
                Lookups = lookups,
                FieldDefaults = fieldDefaults,
                Cancelled = cancelled,
                Commands = commands,
                ReadOnlyCommands = readOnlyCommands,
                StartButtons = StartButtons(type, formType, problems),
                CommandActions = commandActions,
                Lists = lists,
                DataModels = models,
                SharedModels = shared,
                ProcessModels = processModels,
                Migrations = App.Application.Features.Processes.DataModels.Migrations(type),
                Problems = problems
            };
        }

        // A list's [RowAction]s: the target process (its [Process] GUID) and its form's fields by property name (GUIDs).
        private static List<ListAction> RowActions(MethodInfo method, List<string> problems, string where)
        {
            var actions = new List<ListAction>();
            foreach (var action in method.GetCustomAttributes<RowActionAttribute>())
                if (Button(action.Process, action.Label, action.Fill, $"{where} [RowAction \"{action.Label}\"]", "RowProperty", name => name, problems) is { } button)
                    actions.Add(button with { When = string.IsNullOrWhiteSpace(action.When) ? null : action.When.Trim() });
            return actions;
        }

        // A process's [StartButton]s (SDK 1.17): as a row button, filled from this process's own fields - each From is the Id
        // of the field whose value the page has.
        private static List<ListAction> StartButtons(Type type, Type formType, List<string> problems)
        {
            var buttons = new List<ListAction>();
            foreach (var start in type.GetCustomAttributes<StartButtonAttribute>())
                if (Button(start.Process, start.Label, start.Fill, $"{type.Name} [StartButton \"{start.Label}\"]", "ThisFormField",
                        name => FieldIdOf(formType, name)?.ToString("D"), problems) is { } button)
                    buttons.Add(button);
            return buttons;
        }

        // The [Field] GUID of a form property by its name; null when there is none or it is not valid (reported elsewhere).
        private static Guid? FieldIdOf(Type formType, string property)
        {
            try
            {
                return formType.GetProperty(property)?.GetCustomAttribute<FieldAttribute>()?.FieldId;
            }
            catch (Exception)
            {
                return null;
            }
        }

        // A button that starts process with its start form filled: "Field=Source" pairs (a table's column "Table.Column=Source")
        // read into the target form's field GUIDs; source turns a Source into what the button's From carries (null: not one).
        private static ListAction? Button(Type process, string label, string fill, string what, string sourceName, Func<string, string?> source, List<string> problems)
        {
            ProcessAttribute? target;
            try
            {
                target = process.GetCustomAttribute<ProcessAttribute>();
            }
            catch (Exception)
            {
                target = null;
            }
            var form = FormTypeOf(process);
            if (target is null || form is null)
            {
                problems.Add($"{what}: {process.Name} is not a process ([Process] class).");
                return null;
            }
            var fills = new List<ListFill>();
            foreach (var pair in fill.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            {
                var parts = pair.Split('=', 2, StringSplitOptions.TrimEntries);
                var path = parts[0].Split('.', 2, StringSplitOptions.TrimEntries);
                var field = parts.Length == 2 && parts[1].Length > 0 ? form.GetProperty(path[0]) : null;
                var fieldId = field?.GetCustomAttribute<FieldAttribute>()?.FieldId;
                Guid? columnId = null;
                if (fieldId is not null && path.Length == 2)
                {
                    var row = field!.PropertyType.IsGenericType ? field.PropertyType.GetGenericArguments()[0] : null;
                    columnId = row?.GetProperty(path[1])?.GetCustomAttribute<FieldAttribute>()?.FieldId;
                    if (columnId is null)
                        fieldId = null;
                }
                if (fieldId is not Guid id)
                {
                    problems.Add($"{what}: \"{pair}\" is not Field={sourceName} (or Table.Column={sourceName}) of {form.Name}.");
                    continue;
                }
                if (source(parts[1]) is not string carried)
                {
                    problems.Add($"{what}: \"{parts[1]}\" is not a field of this process's form.");
                    continue;
                }
                fills.Add(new ListFill(id, columnId, carried));
            }
            return new ListAction(label, target.TemplateId, fills, null);
        }

        // A step has at most one enter and one exit method, each public StepResult Name(StepRequest<TForm>).
        private static void OneStepCode(Dictionary<Guid, MethodInfo> into, Guid stepId, MethodInfo method, Type stepRequest,
            string kind, string where, Type formType, List<string> problems)
        {
            if (!Fits(method, stepRequest, typeof(StepResult)))
                problems.Add($"{where} must be public StepResult {method.Name}(StepRequest<{formType.Name}> request).");
            else if (into.TryGetValue(stepId, out var other))
                problems.Add($"{where} and {other.Name} are both the [{kind}] of step {stepId}.");
            else
                into[stepId] = method;
        }

        // A [SubProcess] method: public, one SubProcessRequest<TForm>, answering a sequence of form objects (any class).
        private static bool GivesForms(MethodInfo method, Type requestType)
        {
            var parameters = method.GetParameters();
            if (!method.IsPublic || method.IsStatic || parameters.Length != 1 || parameters[0].ParameterType != requestType)
                return false;
            return new[] { method.ReturnType }.Concat(method.ReturnType.GetInterfaces())
                .Any(t => t.IsGenericType && t.GetGenericTypeDefinition() == typeof(IEnumerable<>)
                    && t.GetGenericArguments()[0] is { IsClass: true } item && item != typeof(string));
        }

        private static Type? FormTypeOf(Type type)
        {
            for (var current = type.BaseType; current is not null; current = current.BaseType)
                if (current.IsGenericType && current.GetGenericTypeDefinition() == typeof(ProcessDefinition<>))
                    return current.GetGenericArguments()[0];
            return null;
        }

        private static bool Fits(MethodInfo method, Type requestType, Type returnType)
        {
            var parameters = method.GetParameters();
            return method.IsPublic && !method.IsStatic && parameters.Length == 1
                && parameters[0].ParameterType == requestType && method.ReturnType == returnType;
        }

        // Reading an attribute runs its constructor, which parses the GUID; a bad GUID is a problem, not a crash.
        private static TValue? Read<TAttribute, TValue>(MemberInfo member, Func<TAttribute, TValue> value, List<string> problems, string where)
            where TAttribute : Attribute where TValue : struct
        {
            try
            {
                var attribute = member.GetCustomAttribute<TAttribute>();
                return attribute is null ? null : value(attribute);
            }
            catch (Exception exception)
            {
                problems.Add($"{where}: the [{typeof(TAttribute).Name.Replace("Attribute", "")}] GUID is not valid ({exception.InnerException?.Message ?? exception.Message}).");
                return null;
            }
        }
    }
}
