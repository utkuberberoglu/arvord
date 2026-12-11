using App.Sdk;
using System.Globalization;
using System.Reflection;
using System.Text.RegularExpressions;
using Annotations = System.ComponentModel.DataAnnotations.Schema;

namespace App.Application.Features.Processes
{
    /// <summary>
    /// One [DataModel] class of a process (SDK 1.2, keys and relations 1.7, navigations 1.17): its GUID, its table in the
    /// process schema, its key (Id), its columns (every other supported public property), the relations it holds, the
    /// indexes it asks for and its navigations (EF's: another model, or a list of one - never a column).
    /// </summary>
    public sealed record DataModelInfo(
        Guid ModelId,
        Type Type,
        string Table,
        PropertyInfo Key,
        IReadOnlyList<PropertyInfo> Columns,
        IReadOnlyList<DataColumn> Schema,
        IReadOnlyList<DataReference> References,
        IReadOnlyList<DataIndex> Indexes,
        IReadOnlyList<PropertyInfo> Navigations);

    /// <summary>
    /// A column of a process model as code describes it; the database's own type for it is the engine's (DatabaseEngine.ColumnType).
    /// Default: the value rows already there get when a NOT NULL column is added (bool, number or text; DataModels.Now for a CreatedAt
    /// moment); null when there is none.
    /// </summary>
    public sealed record DataColumn(PropertyInfo Property, bool IsNullable, object? Default)
    {
        public string Name => Property.Name;

        /// <summary>The property's type without Nullable&lt;&gt;.</summary>
        public Type Type => Nullable.GetUnderlyingType(Property.PropertyType) ?? Property.PropertyType;

        /// <summary>A text column's [MaxLength] (SDK 1.7); null: unlimited.</summary>
        public int? Length => Type == typeof(string) ? Property.GetCustomAttribute<MaxLengthAttribute>()?.Length : null;

        /// <summary>A decimal column's [Precision] (SDK 1.7); without it 19, 4.</summary>
        public int Precision => Property.GetCustomAttribute<PrecisionAttribute>()?.Precision ?? 19;

        public int Scale => Property.GetCustomAttribute<PrecisionAttribute>()?.Scale ?? 4;
    }

    /// <summary>
    /// A relation: this column holds the Id of a row of Target (a model of the same process, of another process or of a shared
    /// module, or an App.Sdk.Tables class).
    /// Navigation: the property holding that row itself (SDK 1.17, EF's way); Inverse: the list on Target of the rows that
    /// point to it. Both are optional; neither is a column.
    /// </summary>
    public sealed record DataReference(PropertyInfo Property, Type Target, PropertyInfo? Navigation = null, PropertyInfo? Inverse = null);

    /// <summary>An index over these columns (in order); Unique: no two rows alike (NULLs do not count).</summary>
    public sealed record DataIndex(IReadOnlyList<string> Columns, bool Unique);

    /// <summary>A process's migration file (embedded in the build): it runs once, in name order.</summary>
    public sealed record DataMigration(string Name, string Sql);

    /// <summary>
    /// A column as its class declares it (the page designer's "Edit table", 2026-12-02): its C# type without Nullable&lt;&gt;,
    /// whether it may be empty, a text's length (null: no limit) and a decimal's precision and scale.
    /// </summary>
    public sealed record ColumnShape(Type Type, bool IsNullable, int? Length = null, int Precision = 19, int Scale = 4)
    {
        public static ColumnShape Of(DataColumn column) => new(column.Type, column.IsNullable, column.Length, column.Precision, column.Scale);
    }

    /// <summary>
    /// A change of one column the page designer's "Edit table" makes in the database, with its class (2026-12-02): Remove - the
    /// column goes with its values; else RenameTo - its new name, the values kept -, After - its new shape (null: as it is) -
    /// and DropReference - its foreign key goes (it points to no table now, or to another one, whose key the product makes).
    /// </summary>
    public sealed record TableColumnChange(string Column, ColumnShape Before, bool Remove = false, string? RenameTo = null, ColumnShape? After = null,
        bool DropReference = false)
    {
        /// <summary>Its name once the change is made.</summary>
        public string Name => RenameTo ?? Column;
    }

    /// <summary>
    /// What a process table holds now ("Edit table" checks a change with it): its name in the database, its rows, and for each
    /// column asked for, the rows with a value in it and a text's longest value.
    /// </summary>
    public sealed record TableFacts(string Table, int Rows, IReadOnlyDictionary<string, ColumnFacts> Columns)
    {
        public ColumnFacts Of(string column) => Columns.TryGetValue(column, out var facts) ? facts : new ColumnFacts(0, null);
    }

    /// <summary>Filled: the rows whose value is not NULL; Longest: a text column's longest value, in characters (null: none, or not text).</summary>
    public sealed record ColumnFacts(int Filled, int? Longest);

    /// <summary>
    /// Where process data models live and how their properties become SQL columns, keys and indexes -
    /// the one place for this rule (the catalog checks models with it, the store makes tables with it).
    /// </summary>
    public static partial class DataModels
    {
        public const string Schema = "process";

        /// <summary>Whether a property of this type can be stored: text, numbers, yes/no, a moment, an id or an enum (kept by its name).</summary>
        public static bool IsStorable(Type type)
        {
            var t = Nullable.GetUnderlyingType(type) ?? type;
            return t.IsEnum || t == typeof(string) || t == typeof(int) || t == typeof(long) || t == typeof(decimal)
                || t == typeof(double) || t == typeof(bool) || t == typeof(DateTime) || t == typeof(Guid);
        }

        /// <summary>The column of a property: NULL follows the C# type unless [Required].</summary>
        public static DataColumn Column(PropertyInfo property)
        {
            var type = Nullable.GetUnderlyingType(property.PropertyType) ?? property.PropertyType;
            var nullable = property.GetCustomAttribute<RequiredAttribute>() is null && AllowsNull(property);
            return new DataColumn(property, nullable, DefaultValue(property, type));
        }

        // NULL or not as C# says: Nullable<T> and (with nullable enabled) string? allow it; a plain string
        // in code without nullable annotations is taken as allowing it too.
        private static bool AllowsNull(PropertyInfo property)
        {
            if (property.PropertyType.IsValueType)
                return Nullable.GetUnderlyingType(property.PropertyType) is not null;
            return new NullabilityInfoContext().Create(property).WriteState != NullabilityState.NotNull;
        }

        /// <summary>
        /// The default of a CreatedAt moment added to a table that has rows (2026-12-06: every table the designer makes has one, and
        /// Edit table adds it to an older one): the database's own "now" in UTC (DatabaseEngine.UtcNow) - the rows already there get
        /// the moment the column is added, their own is not known; new rows get theirs from the data store.
        /// </summary>
        public static readonly object Now = new();

        // The value rows already there get when a NOT NULL column is added: [DefaultValue], else 0 / "" /
        // false for numbers, text and yes/no, Now for CreatedAt; null when there is no sensible one (Guid, another DateTime, enum).
        private static object? DefaultValue(PropertyInfo property, Type type)
        {
            var value = property.GetCustomAttribute<DefaultValueAttribute>()?.Value;
            if (value is null)
            {
                if (type == typeof(string)) return "";
                if (type == typeof(bool)) return false;
                if (type == typeof(int) || type == typeof(long) || type == typeof(decimal) || type == typeof(double)) return 0;
                if (type == typeof(DateTime) && property.Name == "CreatedAt") return Now;
                return null;
            }
            return value switch
            {
                bool or string or IFormattable and not Enum => value,
                Enum named => named.ToString(),
                _ => null
            };
        }

        /// <summary>
        /// The models declared next to a process class or a [DataModule] class (same namespace), checked; problems
        /// make the process (the module) unavailable. shared: the modules' models a process may point to (SDK 1.14);
        /// others: the other processes' [DataModel] classes a process may point to as well (2026-12-06: a process uses another
        /// process's tables, which stay that process's); a module's models point only to its own and to the product tables.
        /// </summary>
        public static List<DataModelInfo> Find(Type ownerType, List<string> problems, IReadOnlyList<DataModelInfo>? shared = null,
            IReadOnlyCollection<Type>? others = null)
        {
            var process = OwnerName(ownerType);
            var module = ownerType.IsDefined(typeof(DataModuleAttribute), false);
            var models = new List<DataModelInfo>();
            Type[] types;
            try
            {
                types = ownerType.Assembly.GetTypes();
            }
            catch (ReflectionTypeLoadException exception)
            {
                types = exception.Types.Where(t => t is not null).ToArray()!;
            }
            var modelTypes = new List<(Type Type, DataModelAttribute Marker)>();
            foreach (var type in types.Where(t => t.IsClass && t.Namespace == ownerType.Namespace))
            {
                try
                {
                    if (type.GetCustomAttribute<DataModelAttribute>() is { } marker)
                        modelTypes.Add((type, marker));
                }
                catch (Exception exception)
                {
                    problems.Add($"{type.Name}: the [DataModel] GUID is not valid ({exception.Message}).");
                }
            }
            // A navigation leads to a model of the same owner or, from a process, to a shared module's (SDK 1.17) or another process's.
            bool IsModel(Type candidate) => modelTypes.Any(m => m.Type == candidate) || shared?.Any(m => m.Type == candidate) == true
                || others?.Contains(candidate) == true;

            var drafts = new List<Draft>();
            foreach (var (type, marker) in modelTypes)
            {
                if (type.GetConstructor(Type.EmptyTypes) is null)
                    problems.Add($"{type.Name} needs a public parameterless constructor.");
                var properties = type.GetProperties(BindingFlags.Public | BindingFlags.Instance)
                    .Where(p => p.CanRead && p.CanWrite && !p.IsDefined(typeof(Annotations.NotMappedAttribute), true)).ToList();
                var key = properties.FirstOrDefault(p => p.Name == "Id" && p.PropertyType == typeof(Guid));
                if (key is null)
                {
                    problems.Add($"{type.Name} needs a key: public Guid Id {{ get; set; }}.");
                    continue;
                }
                // Each property is a column, a navigation (another model, or a list of one: EF's way, SDK 1.17) or a mistake.
                var columns = new List<PropertyInfo>();
                var navigations = new List<PropertyInfo>();
                var lists = new List<PropertyInfo>();
                foreach (var property in properties.Where(p => p != key))
                {
                    var element = ElementOf(property.PropertyType);
                    if (IsStorable(property.PropertyType))
                        columns.Add(property);
                    else if (IsModel(property.PropertyType))
                        navigations.Add(property);
                    else if (element is not null && IsModel(element))
                        lists.Add(property);
                    else if (IsProductTable(property.PropertyType) || element is not null && IsProductTable(element))
                        problems.Add($"{type.Name}.{property.Name}: a product table ({(element ?? property.PropertyType).Name}) is reached by its Id - a Guid column "
                            + $"with [References(typeof(App.Sdk.Tables.{(element ?? property.PropertyType).Name}))] - and a join; navigations are between data models.");
                    else
                        problems.Add($"{type.Name}.{property.Name}: {Shown(property.PropertyType)} cannot be stored (use string, numbers, bool, DateTime, Guid "
                            + "or an enum; another data model, or a List of one, is a navigation).");
                }
                // A module's tables are its models' names (shared data: Item, Stock...; user decision 2026-10-11); a
                // process's own tables carry its name (Leave_Request), so two processes never ask for the same table.
                var table = module ? type.Name : $"{process}_{type.Name}";
                if (!Identifier().IsMatch(table))
                    problems.Add($"{type.Name}: the table name {table} is not a plain identifier.");
                if (Reserved.Contains(table))
                    problems.Add($"{type.Name}: the table name {table} is the core's own (process.{table}); name the model otherwise.");
                if (drafts.Any(d => d.ModelId == marker.ModelId))
                    problems.Add($"{type.Name}: another model already uses {marker.ModelId}.");

                var schema = new List<DataColumn>();
                var references = new List<DataReference>();
                var indexes = new List<DataIndex>();
                foreach (var property in columns)
                {
                    var column = Column(property);
                    schema.Add(column);
                    var type2 = Nullable.GetUnderlyingType(property.PropertyType) ?? property.PropertyType;
                    if (property.GetCustomAttribute<MaxLengthAttribute>() is { } length && (type2 != typeof(string) || length.Length is < 1 or > 4000))
                        problems.Add($"{type.Name}.{property.Name}: [MaxLength] is for text, from 1 to 4000.");
                    if (property.GetCustomAttribute<PrecisionAttribute>() is { } precision && (type2 != typeof(decimal) || precision.Precision is < 1 or > 38 || precision.Scale < 0 || precision.Scale > precision.Precision))
                        problems.Add($"{type.Name}.{property.Name}: [Precision] is for decimals: precision 1-38, scale 0-precision.");
                    if (property.GetCustomAttribute<ReferencesAttribute>() is { } reference)
                    {
                        if (type2 != typeof(Guid))
                            problems.Add($"{type.Name}.{property.Name}: a reference holds an Id - make it Guid (or Guid?).");
                        else if (!IsProductTable(reference.Target) && !IsModel(reference.Target))
                            problems.Add($"{type.Name}.{property.Name}: {reference.Target.Name} is neither a [DataModel] of {(shared is null ? "this module" : "a process or of a shared module")} nor a product table (App.Sdk.Tables).");
                        else
                            references.Add(new DataReference(property, reference.Target));
                    }
                    if (property.GetCustomAttribute<IndexAttribute>() is not null)
                        indexes.Add(new DataIndex([property.Name], Unique: false));
                    foreach (var unique in property.GetCustomAttributes<UniqueAttribute>())
                    {
                        if (unique.Columns.Count > 0)
                            problems.Add($"{type.Name}.{property.Name}: on a property [Unique] takes no names; put [Unique(a, b)] on the class for several columns.");
                        indexes.Add(new DataIndex([property.Name], Unique: true));
                    }
                }
                foreach (var unique in type.GetCustomAttributes<UniqueAttribute>())
                {
                    var names = unique.Columns.Select(n => columns.FirstOrDefault(c => c.Name.Equals(n, StringComparison.OrdinalIgnoreCase))?.Name).ToList();
                    if (names.Count == 0 || names.Any(n => n is null))
                        problems.Add($"{type.Name}: [Unique({string.Join(", ", unique.Columns)})] must name columns of the model.");
                    else
                        indexes.Add(new DataIndex(names!, Unique: true));
                }
                drafts.Add(new Draft(type, marker.ModelId, table, key, columns, schema, references, indexes, navigations, lists));
            }

            // The relations written as in EF (SDK 1.17): every navigation finds its key column, then every list its other side.
            foreach (var draft in drafts)
                foreach (var navigation in draft.Navigations)
                    Relate(draft, navigation, problems);
            foreach (var draft in drafts)
                foreach (var list in draft.Lists)
                    RelateList(draft, list, drafts, problems);

            foreach (var draft in drafts)
            {
                // A reference is searched by: it gets an index unless one already starts with its column.
                foreach (var reference in draft.References.Where(r => !draft.Indexes.Any(i => i.Columns[0] == r.Property.Name)))
                    draft.Indexes.Add(new DataIndex([reference.Property.Name], Unique: false));
                var navigations = draft.References.Select(r => r.Navigation).OfType<PropertyInfo>().Concat(draft.Lists).ToList();
                models.Add(new DataModelInfo(draft.ModelId, draft.Type, draft.Table, draft.Key, draft.Columns, draft.Schema, draft.References, draft.Indexes, navigations));
            }
            return models;
        }

        // A model while its relations are worked out: its references grow (a navigation's key column) and change (a list's other side).
        private sealed record Draft(Type Type, Guid ModelId, string Table, PropertyInfo Key, List<PropertyInfo> Columns, List<DataColumn> Schema,
            List<DataReference> References, List<DataIndex> Indexes, List<PropertyInfo> Navigations, List<PropertyInfo> Lists);

        // A navigation's key column, found as EF finds it: the one [ForeignKey] names (on the navigation, or on the column
        // naming the navigation), else <Navigation>Id, else <Model>Id (when only this navigation goes to that model), else
        // the one column marked [References] to that model. It holds a Guid, and is one navigation's only.
        private static void Relate(Draft draft, PropertyInfo navigation, List<string> problems)
        {
            var target = navigation.PropertyType;
            var at = $"{draft.Type.Name}.{navigation.Name}";
            var named = navigation.GetCustomAttribute<Annotations.ForeignKeyAttribute>()?.Name
                ?? draft.Columns.FirstOrDefault(c => c.GetCustomAttribute<Annotations.ForeignKeyAttribute>()?.Name.Equals(navigation.Name, StringComparison.OrdinalIgnoreCase) == true)?.Name;
            var marked = draft.References.Where(r => r.Navigation is null && r.Target == target).ToList();
            var key = named is not null ? ColumnOf(draft, named)
                : ColumnOf(draft, navigation.Name + "Id")
                  ?? (draft.Navigations.Count(n => n.PropertyType == target) == 1 ? ColumnOf(draft, target.Name + "Id") : null)
                  ?? (marked.Count == 1 ? marked[0].Property : null);
            if (key is null)
            {
                problems.Add(named is not null
                    ? $"{at}: [ForeignKey] names {named}, which is not a column of {draft.Type.Name}."
                    : $"{at}: no column holds the Id of its {target.Name} - add public Guid {navigation.Name}Id {{ get; set; }} (or name one with [ForeignKey]).");
                return;
            }
            if ((Nullable.GetUnderlyingType(key.PropertyType) ?? key.PropertyType) != typeof(Guid))
            {
                problems.Add($"{draft.Type.Name}.{key.Name}: it holds the Id of {navigation.Name} - make it Guid (or Guid?).");
                return;
            }
            var existing = draft.References.FirstOrDefault(r => r.Property == key);
            if (existing is not null && existing.Target != target)
            {
                problems.Add($"{draft.Type.Name}.{key.Name}: [References] points to {existing.Target.Name}, but its navigation {navigation.Name} is a {target.Name}.");
                return;
            }
            if (existing?.Navigation is not null)
            {
                problems.Add($"{draft.Type.Name}.{key.Name} is the key column of both {existing.Navigation.Name} and {navigation.Name}; give each its own.");
                return;
            }
            var related = new DataReference(key, target, navigation);
            if (existing is null)
                draft.References.Add(related);
            else
                draft.References[draft.References.IndexOf(existing)] = related;
        }

        // A list's other side: the relation of the listed model pointing back to this one - the one there is, or the one whose
        // navigation [InverseProperty] names; with none, a Guid column <Model>Id of the listed model becomes it (as in EF).
        private static void RelateList(Draft owner, PropertyInfo list, List<Draft> drafts, List<string> problems)
        {
            var element = ElementOf(list.PropertyType)!;
            var listed = drafts.FirstOrDefault(d => d.Type == element);
            if (listed is null)
            {
                // Another owner's model (a shared module's, another process's): its rows are read with a query, never listed here.
                problems.Add($"{owner.Type.Name}.{list.Name}: {element.Name} is another process's or a shared module's table, and a list holds rows of "
                    + $"this process's own tables - read the {element.Name} rows with request.Context.Data.Query<{element.Name}>() instead.");
                return;
            }
            var inverse = list.GetCustomAttribute<Annotations.InversePropertyAttribute>()?.Property;
            var back = listed.References.Where(r => r.Target == owner.Type && r.Inverse is null
                && (inverse is null || r.Navigation?.Name.Equals(inverse, StringComparison.OrdinalIgnoreCase) == true)).ToList();
            if (back.Count == 0 && inverse is null && ColumnOf(listed, owner.Type.Name + "Id") is { } column
                && (Nullable.GetUnderlyingType(column.PropertyType) ?? column.PropertyType) == typeof(Guid)
                && listed.References.All(r => r.Property != column))
            {
                listed.References.Add(new DataReference(column, owner.Type, null, list));
                return;
            }
            if (back.Count != 1)
            {
                problems.Add(back.Count == 0
                    ? $"{owner.Type.Name}.{list.Name}: {element.Name} has no relation to {owner.Type.Name} - add public Guid {owner.Type.Name}Id {{ get; set; }} to {element.Name}"
                      + (inverse is null ? "." : $" with its navigation {inverse}.")
                    : $"{owner.Type.Name}.{list.Name}: {element.Name} points to {owner.Type.Name} more than once - name its navigation with [InverseProperty].");
                return;
            }
            listed.References[listed.References.IndexOf(back[0])] = back[0] with { Inverse = list };
        }

        private static PropertyInfo? ColumnOf(Draft draft, string name) =>
            draft.Columns.FirstOrDefault(c => c.Name.Equals(name, StringComparison.OrdinalIgnoreCase));

        /// <summary>
        /// The model a list property holds (List&lt;X&gt;, ICollection&lt;X&gt;, IList&lt;X&gt;, HashSet&lt;X&gt;: what EF fills); null when
        /// the type is not such a list.
        /// </summary>
        public static Type? ElementOf(Type type)
        {
            if (!type.IsGenericType || type.GetGenericArguments() is not [var element])
                return null;
            return typeof(ICollection<>).MakeGenericType(element).IsAssignableFrom(type) && (type.IsInterface || type.GetConstructor(Type.EmptyTypes) is not null)
                ? element
                : null;
        }

        // A type as code writes it (List<Leave>, not List`1).
        private static string Shown(Type type) =>
            type.IsGenericType ? $"{type.Name[..type.Name.IndexOf('`')]}<{string.Join(", ", type.GetGenericArguments().Select(Shown))}>" : type.Name;

        /// <summary>The tables' prefix: the class name without "Process" (a process) or "Module" (a shared module).</summary>
        // The core's own tables in the process schema (the registry of models, the migrations run).
        private static readonly HashSet<string> Reserved = new(StringComparer.OrdinalIgnoreCase) { "DataModels", "DataMigrations" };

        /// <summary>Whether a table name is one of the core's own in the process schema (a model may not take it; Find refuses it).</summary>
        public static bool IsReserved(string table) => Reserved.Contains(table);

        public static string OwnerName(Type ownerType)
        {
            foreach (var suffix in new[] { "Process", "Module" })
                if (ownerType.Name.EndsWith(suffix, StringComparison.Ordinal) && ownerType.Name.Length > suffix.Length)
                    return ownerType.Name[..^suffix.Length];
            return ownerType.Name;
        }

        /// <summary>A product table class (App.Sdk.Tables) - a reference may point to one.</summary>
        public static bool IsProductTable(Type type) => type.Namespace == typeof(App.Sdk.Tables.User).Namespace;

        /// <summary>
        /// The migration files of a process or a module: SQL embedded in the assembly under its namespace's
        /// Migrations folder (&lt;Process&gt;/Migrations/*.sql), in name order.
        /// </summary>
        public static List<DataMigration> Migrations(Type ownerType)
        {
            var prefix = ownerType.Namespace + ".Migrations.";
            var assembly = ownerType.Assembly;
            return assembly.GetManifestResourceNames()
                .Where(n => n.StartsWith(prefix, StringComparison.Ordinal) && n.EndsWith(".sql", StringComparison.OrdinalIgnoreCase))
                .OrderBy(n => n, StringComparer.Ordinal)
                .Select(n =>
                {
                    using var stream = assembly.GetManifestResourceStream(n)!;
                    using var reader = new StreamReader(stream);
                    return new DataMigration(n[prefix.Length..], reader.ReadToEnd());
                })
                .ToList();
        }

        /// <summary>
        /// A constraint or index name within 63 characters, PostgreSQL's limit and so every engine's (a long one is cut and
        /// keeps a hash, so two long names never become one).
        /// </summary>
        public static string ConstraintName(string prefix, string table, IEnumerable<string> columns)
        {
            var name = $"{prefix}_{table}_{string.Join("_", columns)}";
            if (name.Length <= 63)
                return name;
            var hash = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(name)))[..8];
            return name[..54] + "_" + hash;
        }

        [GeneratedRegex("^[A-Za-z][A-Za-z0-9_]{0,100}$")]
        private static partial Regex Identifier();
    }

    /// <summary>
    /// The process data store (infrastructure; implemented in App.Persistence on the product's database
    /// connection, so model writes join the engine's transaction).
    /// </summary>
    public interface IProcessDataStore
    {
        /// <summary>
        /// The data models of one process, as its code sees them (IFlowContext.Data). canWrite: the engine's
        /// calls (conditions, action handlers) and commands write, inside a transaction
        /// (BeginAsync); the page rules (field states, defaults, validation, lookups) only read.
        /// </summary>
        IProcessData For(CompiledProcess code, bool canWrite);

        /// <summary>A transaction the engine's save and the models' writes share; disposed without Commit, nothing is kept.</summary>
        Task<IProcessDataTransaction> BeginAsync();

        /// <summary>
        /// Creates missing tables and adds missing columns (never drops or changes one) - the shared modules' first,
        /// then the processes'; returns what it did and warnings.
        /// </summary>
        Task<IReadOnlyList<string>> EnsureTablesAsync(IEnumerable<CompiledModule> modules, IEnumerable<CompiledProcess> processes);

        /// <summary>
        /// What a model's table holds now (the page designer's "Edit table"): its name, its rows and, for each column given that
        /// the table has, how many rows have a value and a text's longest value. Null: the model has no table yet.
        /// </summary>
        Task<TableFacts?> FactsAsync(DataModelInfo model, IReadOnlyCollection<string> columns);

        /// <summary>
        /// The migration that makes these changes to a model's table (table: its name in the database), one text per database
        /// (DatabaseEngine.Names: written as NNNN_name.&lt;engine&gt;.sql, each database running its own): every change made only
        /// where the column is still as it was, so it fits a database the product has just made from the class too.
        /// </summary>
        IReadOnlyDictionary<string, string> TableEditScripts(DataModelInfo model, string table, IReadOnlyList<TableColumnChange> changes);
    }

    public interface IProcessDataTransaction : IAsyncDisposable
    {
        Task CommitAsync();
    }
}
