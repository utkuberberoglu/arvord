using App.Application.Features.Designer;
using App.Application.Features.Engine;
using App.Application.Features.Processes;
using System.Reflection;

namespace App.Application.Features.PageDesigner
{
    /// <summary>
    /// A table the page designer offers: one of the process's own tables (IsOwn: a [DataModel] class, SDK 1.7), another
    /// process's table (Process: that process's name - 2026-12-06, the table stays that process's and this one reads and writes
    /// it), a shared module's table (IsShared: a [DataModel] of a [DataModule], SDK 1.14 - every process reads it) or a product
    /// table (an App.Sdk.Tables class).
    /// </summary>
    public sealed record DataTableInfo(Type Type, IReadOnlyList<DataColumnInfo> Columns, bool IsOwn = false, bool IsShared = false, string? Process = null)
    {
        public string Name => Type.Name;

        /// <summary>A model's table - the process's own, another process's or a shared module's (false: a product table).</summary>
        public bool IsModel => IsOwn || IsShared || Process is not null;

        /// <summary>
        /// How generated code reads it, as LINQ that runs in SQL (the one place for this choice). Another process's or a shared
        /// module's table by its full name: the process's namespace may have a folder of the same name, which would hide it
        /// (Inventory.Purchase).
        /// </summary>
        public string Query => IsModel ? $"request.Context.Data.Query<{TypeName}>()" : $"request.Context.Query<{Name}>()";

        /// <summary>The type as generated code names it (typeof, Query): another process's or a shared module's by its full name.</summary>
        public string TypeName => IsModel && !IsOwn ? "global::" + Type.FullName : Name;

        /// <summary>Has an Id column (a record can be picked; a list sends it). Link tables have none.</summary>
        public bool HasId => Column("Id") is { IsGuid: true };

        /// <summary>
        /// Its rows are deleted softly: a yes/no IsDeleted column (the product's tables since SDK 1.16, a process table that
        /// has one). A choice list and a read-only value leave the deleted rows out.
        /// </summary>
        public bool HasDeletedFlag => Column("IsDeleted") is { } flag && flag.Type == typeof(bool);

        public DataColumnInfo? Column(string? name) =>
            Columns.FirstOrDefault(c => c.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>A column: its name (the property), its CLR type, and the field data type it fills (null: none, e.g. a Guid).</summary>
    public sealed record DataColumnInfo(string Name, Type Type, string? FieldType)
    {
        public bool IsText => Type == typeof(string);
        public bool IsGuid => (Nullable.GetUnderlyingType(Type) ?? Type) == typeof(Guid);
    }

    /// <summary>
    /// The tables and columns the page designer's Data panel shows (user decision 2026-11-09: every table but the chat's,
    /// without the sign-in secrets): the process's own, the shared modules', and the product's - read from the
    /// App.Sdk.Tables classes themselves (the contract is the one source: a new SDK table shows up here with nothing to add;
    /// what it leaves out is ProductTables').
    /// </summary>
    public static class DataCatalog
    {
        public static readonly IReadOnlyList<DataTableInfo> Tables =
            typeof(App.Sdk.Tables.User).Assembly.GetTypes()
                .Where(t => t.IsClass && t.IsPublic && t.Namespace == typeof(App.Sdk.Tables.User).Namespace)
                .OrderBy(t => t.Name)
                .Select(t => new DataTableInfo(t, t.GetProperties(BindingFlags.Public | BindingFlags.Instance)
                    .Select(p => new DataColumnInfo(p.Name, p.PropertyType, FieldTypeOf(p.PropertyType)))
                    .ToList()))
                .ToList();

        /// <summary>The two people a page knows on its own (Data panel → People): who started the request, who acts now.</summary>
        /// <summary>
        /// Whose value ("Read from a table" → a person): who started the request, who acts on the step now,
        /// the manager of who started - or the person chosen in a record-picking field (its code). The code
        /// takes the person from the core's ready view (IFlowContext.Initiator / Actor / Organization), so
        /// what "the person" means stays in one place.
        /// </summary>
        public static class People
        {
            public const string Initiator = "Initiator";
            public const string Actor = "Actor";
            public const string InitiatorManager = "InitiatorManager";
            public static readonly string[] All = [Initiator, Actor, InitiatorManager];

            /// <summary>
            /// The person themself as a field's value (the PersonColumns entry of this name, a Reference): their name shows, their Id
            /// is kept - the Add list's person pieces (owner's request 2026-12-02), Started by (Initiator) and Acting person (Actor).
            /// Only those two (Pieces): the manager of who started is one of a list (ManagersOf), so which one is not plain.
            /// </summary>
            public const string Itself = "Person";
            public static readonly string[] Pieces = [Initiator, Actor];

            /// <summary>The C# that gives the person (a PersonInfo, null when there is none).</summary>
            public static string Expression(string who) => who switch
            {
                Initiator => "request.Context.Initiator",
                Actor => "request.Context.Actor",
                InitiatorManager => "request.Context.Organization.ManagersOf(request.Context.Initiator.Id).FirstOrDefault()",
                _ => $"request.Form.{who} is {{ }} chosen ? request.Context.Organization.FindPerson(chosen.Id) : null"
            };

            /// <summary>Who the person is, for the generated code's comment.</summary>
            public static string Describe(string who) => who switch
            {
                Initiator => "who started the process",
                Actor => "who acts on the step now",
                InitiatorManager => "the manager of who started the process",
                _ => $"the person chosen in {who}"
            };
        }

        /// <summary>
        /// What of a person a value can be: the person themself (People.Itself - a Reference, only for the person pieces),
        /// Name, Email, the position and department (as their name, or as the record) straight from the person the core knows,
        /// then the User table's other columns (by Id).
        /// </summary>
        public static readonly IReadOnlyList<DataColumnInfo> PersonColumns =
            new[]
            {
                new DataColumnInfo(People.Itself, typeof(App.Sdk.Reference), FieldDataTypes.Reference),
                new DataColumnInfo("Name", typeof(string), FieldDataTypes.Text),
                new DataColumnInfo("Email", typeof(string), FieldDataTypes.Text),
                new DataColumnInfo("Position", typeof(string), FieldDataTypes.Text),
                new DataColumnInfo("Position", typeof(App.Sdk.Reference), FieldDataTypes.Reference),
                new DataColumnInfo("Department", typeof(string), FieldDataTypes.Text),
                new DataColumnInfo("Department", typeof(App.Sdk.Reference), FieldDataTypes.Reference)
            }.Concat(Find("User")!.Columns.Where(c => c.FieldType is not null && c.Name is not "Email" and not "Name"))
            .ToList();

        public static DataTableInfo? Find(string? name) =>
            Tables.FirstOrDefault(t => t.Name.Equals(name, StringComparison.OrdinalIgnoreCase));

        /// <summary>Whether a table is the product's people (App.Sdk.Tables.User): a Dropdown of it reads the person who started.</summary>
        public static bool IsPeople(DataTableInfo table) => table.Type == typeof(App.Sdk.Tables.User);

        /// <summary>
        /// The tables a process's page can use: its own (compiled) tables first, then the other processes' (others: each
        /// process's name and models - 2026-12-06), then the shared modules' (the modules without problems - what every process
        /// reads, compiled or not yet), then the product's. The designer and the code it writes tell a table by its class name
        /// (Saves/&lt;Table&gt;Record.cs, "// bpm:fields &lt;Table&gt;"), so another process's table is offered only while its name is
        /// no other table's here: not one of the process's own, a shared module's or a product table's name, nor two other
        /// processes' - such a table is read and written in code by its full name.
        /// </summary>
        public static IReadOnlyList<DataTableInfo> For(CompiledProcess? process, IEnumerable<CompiledModule> modules,
            IEnumerable<(string Process, IReadOnlyList<DataModelInfo> Models)>? others = null)
        {
            var own = Models(process?.DataModels ?? [], own: true).ToList();
            var shared = Models(modules.Where(m => m.Problems.Count == 0).SelectMany(m => m.DataModels).OrderBy(m => m.Type.Name), own: false).ToList();
            var taken = own.Concat(shared).Concat(Tables).Select(t => t.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
            var other = (others ?? [])
                .SelectMany(o => o.Models.Select(m => (o.Process, Model: m)))
                .Where(o => !taken.Contains(o.Model.Type.Name))
                .GroupBy(o => o.Model.Type.Name, StringComparer.OrdinalIgnoreCase)
                .Where(g => g.Select(o => o.Model.Type).Distinct().Count() == 1)
                .Select(g => g.First())
                .OrderBy(o => o.Process, StringComparer.OrdinalIgnoreCase).ThenBy(o => o.Model.Type.Name, StringComparer.Ordinal)
                .Select(o => Table(o.Model, own: false, process: o.Process));
            return own.Concat(other).Concat(shared).Concat(Tables).ToList();
        }

        /// <summary>A table by name for this process (its own tables win, then another process's, a shared module's, a product table).</summary>
        public static DataTableInfo? Find(string? name, CompiledProcess? process, IEnumerable<CompiledModule> modules,
            IEnumerable<(string Process, IReadOnlyList<DataModelInfo> Models)>? others = null) =>
            For(process, modules, others).FirstOrDefault(t => t.Name.Equals(name, StringComparison.OrdinalIgnoreCase));

        private static IEnumerable<DataTableInfo> Models(IEnumerable<DataModelInfo> models, bool own) => models.Select(m => Table(m, own));

        // A model's table: its key and columns (never a navigation); own - the process's own, else (process null) a shared module's.
        private static DataTableInfo Table(DataModelInfo model, bool own, string? process = null) =>
            new(model.Type, new[] { model.Key }.Concat(model.Columns).Select(p => new DataColumnInfo(p.Name, p.PropertyType, FieldTypeOf(p.PropertyType))).ToList(),
                IsOwn: own, IsShared: !own && process is null, Process: process);

        /// <summary>
        /// The other processes that use a process's tables (2026-12-06): each of its tables by class name, with the processes (template
        /// Ids) whose code uses it - their [DataModel]s pointing to it (the running code, on every server) and, where the code is
        /// written (a development machine), each file of theirs naming its class (IProcessCodeWriter.TableUsers). The one rule for the
        /// Tables list's "Used by", Edit table's lines in other processes and deleting a process.
        /// </summary>
        public static IReadOnlyDictionary<string, IReadOnlyList<Guid>> UsersOf(CompiledProcess owner, IEnumerable<CompiledProcess> processes,
            IProcessCodeWriter code)
        {
            var found = owner.DataModels.GroupBy(m => m.Type.Name).ToDictionary(g => g.Key, _ => new List<Guid>());
            var types = owner.DataModels.Select(m => m.Type).ToHashSet();
            foreach (var other in processes.Where(p => p.TemplateId != owner.TemplateId))
                foreach (var model in owner.DataModels)
                    // A process of the same folder has these models as its own: never a user of them.
                    if (other.DataModels.All(m => !types.Contains(m.Type)) && other.DataModels.Any(m => m.References.Any(r => r.Target == model.Type))
                        && !found[model.Type.Name].Contains(other.TemplateId))
                        found[model.Type.Name].Add(other.TemplateId);
            if (owner.DataModels.Count > 0 && owner.DataModels[0].Type.Namespace is string space)
                foreach (var (table, users) in code.TableUsers(owner.TemplateId, space, found.Keys.ToList()))
                    if (found.TryGetValue(table, out var list))
                        list.AddRange(users.Where(u => u != owner.TemplateId && !list.Contains(u)));
            return found.ToDictionary(f => f.Key, f => (IReadOnlyList<Guid>)f.Value);
        }

        /// <summary>The columns a record reads as when chosen (FirstName + LastName, Name, Code...).</summary>
        public static IReadOnlyList<string> DefaultText(DataTableInfo table)
        {
            if (table.Column("FirstName") is not null && table.Column("LastName") is not null)
                return ["FirstName", "LastName"];
            foreach (var name in new[] { "Name", "Label", "ActionName", "Code", "Username" })
                if (table.Column(name) is { IsText: true } column)
                    return [column.Name];
            return table.Columns.FirstOrDefault(c => c.IsText) is { } text ? [text.Name] : [];
        }

        // The field data type a column's value fits (a lookup's fill target, a new field's type).
        private static string? FieldTypeOf(Type clr) => (Nullable.GetUnderlyingType(clr) ?? clr) switch
        {
            var t when t == typeof(string) => FieldDataTypes.Text,
            var t when t == typeof(int) || t == typeof(long) => FieldDataTypes.Number,
            var t when t == typeof(decimal) || t == typeof(double) => FieldDataTypes.Decimal,
            var t when t == typeof(DateTime) => FieldDataTypes.Date,
            var t when t == typeof(bool) => FieldDataTypes.Bool,
            _ => null
        };
    }
}
