using System.Linq.Expressions;

namespace App.Sdk
{
    // Process data models (SDK 1.2; relations and keys SDK 1.7): model first, the core makes the table.
    // A process keeps its own business data (leaves, balances, lines, master data) in classes marked
    // [DataModel]; the core creates the table in the "process" schema (process.<Process>_<Model>) when
    // the API starts, and adds what is new: a column, a foreign key, an index. It never drops or
    // changes anything by itself - that is a migration file of the process (see below).
    //
    //   [DataModel("<model-guid>")]
    //   public sealed class LeaveType
    //   {
    //       public Guid Id { get; set; }                              // the key (required; set by Add when empty)
    //       [MaxLength(100), Unique] public string Name { get; set; } = "";
    //       public int DefaultDays { get; set; }
    //   }
    //
    //   [DataModel("<model-guid>")]
    //   public sealed class Leave
    //   {
    //       public Guid Id { get; set; }
    //       [References(typeof(Tables.WorkflowInstance))] public Guid RequestId { get; set; }   // many-to-one
    //       [References(typeof(Tables.User)), Index]      public Guid UserId { get; set; }      // many-to-one
    //       [References(typeof(LeaveType))]               public Guid LeaveTypeId { get; set; } // many-to-one
    //       public DateTime StartDate { get; set; }
    //       [Precision(5, 1)] public decimal Days { get; set; }
    //       public string? Note { get; set; }                         // nullable: the column allows NULL
    //   }
    //
    //   [DataModel("<model-guid>"), Unique(nameof(LeaveId), nameof(UserId))]
    //   public sealed class LeaveSubstitute                           // many-to-many: a link model of its own
    //   {
    //       public Guid Id { get; set; }
    //       [References(typeof(Leave))]       public Guid LeaveId { get; set; }
    //       [References(typeof(Tables.User))] public Guid UserId { get; set; }
    //   }
    //
    // A relation is a Guid ...Id column holding the other row's Id - a real foreign key with an index. It is written
    // as in Entity Framework (SDK 1.17, 2026-11-27): a navigation to the other model next to its key column, and on the
    // other side, if wanted, the list of the rows that point to it:
    //
    //   [DataModel("<model-guid>")]
    //   public sealed class Leave
    //   {
    //       public Guid Id { get; set; }
    //       public Guid LeaveTypeId { get; set; }                     // the key column, found by its name
    //       public LeaveType LeaveType { get; set; } = null!;         // the navigation (never a column)
    //   }
    //   ...and in LeaveType: public List<Leave> Leaves { get; set; } = [];   // the rows pointing to it (never a column)
    //
    // A navigation's key column is found as EF finds it: the one [ForeignKey] names (on the navigation, or on the
    // column naming the navigation; System.ComponentModel.DataAnnotations.Schema), else <Navigation>Id, else
    // <Model>Id, else the one column marked [References(typeof(Model))]. A list's other side is the one relation
    // pointing back (with or without a navigation), or the navigation [InverseProperty] names. [NotMapped] leaves a
    // property out. [References] alone, without a navigation (SDK 1.7), is a relation too, and the only one to a product
    // table (App.Sdk.Tables): navigations are between data models (the process's own, or a shared module's).
    // Many-to-many is a link model with two relations and [Unique] over both; one-to-one is a relation with [Unique].
    // Removing never removes other rows with it: a row others point to cannot be removed (no cascade).
    //
    // Shared data (SDK 1.14): data several processes use (items, stock, companies) belongs to no single
    // process. Its models sit in a module folder (<Module>/), next to one empty class marked
    // [DataModule("<module-guid>")]; a module's tables are named by the model alone, without a prefix
    // (process.Item, process.Stock; a process's own are process.<Process>_<Model>). Any process may point
    // to a module's models with [References], read them with Query<T>() and write them with Set<T>(), as
    // its own. A module has migrations as a process does (<Module>/Migrations/*.sql) and they run before
    // the processes' ones.
    // A module's models point only to its own models and the product tables.
    //
    // NULL or not follows the C# type: int, Guid, DateTime, string (with nullable enabled) are NOT
    // NULL; int?, Guid?, string? allow NULL; [Required] makes any column NOT NULL. A NOT NULL column
    // added to a table that already has rows needs [DefaultValue(...)] (numbers, text and yes/no get
    // 0 / empty / false by themselves); otherwise it is added as NULL and the start-up log says so.
    //
    //   var data = request.Context.Data;
    //   var mine = (from l in data.Query<Leave>()                              // read: LINQ, runs in SQL
    //               join t in data.Query<LeaveType>() on l.LeaveTypeId equals t.Id
    //               where l.UserId == request.Context.Initiator.Id
    //               select new { t.Name, l.StartDate, l.Days }).ToList();
    //   var annual = data.Query<Leave>().Where(l => l.LeaveType.Name == "Annual").ToList();   // a navigation in a query
    //   var loaded = data.Query<Leave>().Include(l => l.LeaveType).ToList();   // l.LeaveType filled (else empty, as in EF)
    //   data.Set<Leave>().Add(new Leave { ... });                              // write
    //   data.Set<Leave>().Add(new Leave { LeaveType = annualType, ... });       // LeaveTypeId is taken from the navigation
    //
    // Writing with navigations (SDK 1.17): Add and Update take a key column's value from its navigation when that is set.
    // A related row the table does not have yet - through a navigation, or in a list - is added with the row (a list's row
    // pointing to it); a related row the table has is only pointed to, never changed.
    //
    // Migrations: a change the core does not make (drop or rename a column, change a type, move data)
    // is an SQL file next to the process: <Process>/Migrations/0001_name.sql (embedded in the build).
    // At start each file runs once, in name order, in one transaction (GO separates batches) - after
    // the new tables and columns are made and before the new keys and indexes, so a migration can fix
    // the data a new key needs. process.DataMigrations records what ran.
    //
    // Where things are kept: the product's own tables (dbo) are written only by the core; a request's
    // form values stay in the request (FormData); the process's business data is in its models.
    // Path conditions, action handlers and [Command] may write; the writes join the call's
    // transaction: if it is refused or fails, nothing written is kept. Page rules only read.
    // Supported property types: string, int, long, decimal, double, bool, DateTime, Guid, enums
    // (stored as their name), and their nullable forms; and navigations: another data model, or a list of one (SDK 1.17).
    //
    // A row's own times (SDK 1.16): a model property "DateTime CreatedAt" is set by the core when the row is added
    // (unless the code gave it) and an update never changes it; "DateTime? UpdatedAt" is set by the core on every
    // update (null: never updated). A model whose rows are or may be updated should have UpdatedAt.

    /// <summary>Marks a process data model; the GUID ties the class to its table even if the class is renamed.</summary>
    [AttributeUsage(AttributeTargets.Class, Inherited = false)]
    public sealed class DataModelAttribute(string modelId) : Attribute
    {
        public Guid ModelId { get; } = Guid.Parse(modelId);
    }

    /// <summary>
    /// Marks the one class of a shared data module (SDK 1.14): the models in its namespace are shared by every
    /// process. The GUID keeps the module's migration record even if the class is renamed.
    /// </summary>
    [AttributeUsage(AttributeTargets.Class, Inherited = false)]
    public sealed class DataModuleAttribute(string moduleId) : Attribute
    {
        public Guid ModuleId { get; } = Guid.Parse(moduleId);
    }

    /// <summary>
    /// A relation (SDK 1.7): this Guid / Guid? property holds the Id of a row of target - a [DataModel] of
    /// the same process or a product table (App.Sdk.Tables). The core makes it a foreign key with an index.
    /// </summary>
    [AttributeUsage(AttributeTargets.Property, Inherited = false)]
    public sealed class ReferencesAttribute(Type target) : Attribute
    {
        public Type Target { get; } = target;
    }

    /// <summary>The column never holds NULL (SDK 1.7); needed only where the C# type allows null.</summary>
    [AttributeUsage(AttributeTargets.Property, Inherited = false)]
    public sealed class RequiredAttribute : Attribute;

    /// <summary>A text column's length (SDK 1.7): NVARCHAR(length) instead of NVARCHAR(MAX).</summary>
    [AttributeUsage(AttributeTargets.Property, Inherited = false)]
    public sealed class MaxLengthAttribute(int length) : Attribute
    {
        public int Length { get; } = length;
    }

    /// <summary>A decimal column's precision and scale (SDK 1.7); without it DECIMAL(19,4).</summary>
    [AttributeUsage(AttributeTargets.Property, Inherited = false)]
    public sealed class PrecisionAttribute(int precision, int scale) : Attribute
    {
        public int Precision { get; } = precision;
        public int Scale { get; } = scale;
    }

    /// <summary>The value a new NOT NULL column gets in the rows a table already has (SDK 1.7).</summary>
    [AttributeUsage(AttributeTargets.Property, Inherited = false)]
    public sealed class DefaultValueAttribute(object value) : Attribute
    {
        public object Value { get; } = value;
    }

    /// <summary>An index on the column (SDK 1.7), for columns searched or sorted on often.</summary>
    [AttributeUsage(AttributeTargets.Property, Inherited = false)]
    public sealed class IndexAttribute : Attribute;

    /// <summary>
    /// No two rows have the same value (SDK 1.7): on a property, that column; on the class, the columns
    /// named together (e.g. [Unique(nameof(LeaveId), nameof(UserId))] for a many-to-many link).
    /// NULLs do not count.
    /// </summary>
    [AttributeUsage(AttributeTargets.Property | AttributeTargets.Class, AllowMultiple = true, Inherited = false)]
    public sealed class UniqueAttribute(params string[] columns) : Attribute
    {
        public IReadOnlyList<string> Columns { get; } = columns;
    }

    /// <summary>The process's data models and the shared modules' models (IFlowContext.Data).</summary>
    public interface IProcessData
    {
        /// <summary>The rows of one of this process's [DataModel] classes, or of a shared module's.</summary>
        IDataSet<T> Set<T>() where T : class, new();

        /// <summary>
        /// One of this process's [DataModel] classes as a read-only LINQ query (SDK 1.7). It runs in SQL
        /// when enumerated and joins with the other models and the product tables (Context.Query). Navigations may be
        /// used in it, and Include loads related rows with the ones read (SDK 1.17).
        /// </summary>
        IQueryable<T> Query<T>() where T : class;

        /// <summary>
        /// Waits until no other call holds the same key, then holds it until this call's transaction ends
        /// (SDK 1.14): two calls that change the same thing (e.g. one item's stock) run one after the other,
        /// so what one reads is not changed by the other before it writes. Only where data is written.
        /// </summary>
        void Lock(string key);
    }

    /// <summary>
    /// One model's rows. Where takes a SQL condition written in the process's code, with @names taken
    /// from args (always parameters - never glue values into the text).
    /// </summary>
    public interface IDataSet<T> where T : class, new()
    {
        /// <summary>The row with this Id, without its related rows (Query with Include loads them).</summary>
        T? Find(Guid id);
        IReadOnlyList<T> All();
        IReadOnlyList<T> Where(string condition, object? args = null);
        /// <summary>
        /// Adds the row (an empty Id gets a new GUID); returns it. A navigation that is set gives its key column the related
        /// row's Id, and related rows the tables do not have yet are added with it (SDK 1.17).
        /// </summary>
        T Add(T item);
        /// <summary>Writes the row's columns; its navigations as Add does (SDK 1.17).</summary>
        void Update(T item);
        /// <summary>Removes the row; refused while other rows point to it - never removed with it (SDK 1.17: the message says which).</summary>
        void Remove(Guid id);
    }

    /// <summary>
    /// Include (SDK 1.17), as Entity Framework's: the rows a query reads come with the related rows a navigation names -
    /// data.Query&lt;Leave&gt;().Include(l =&gt; l.LeaveType), data.Query&lt;LeaveType&gt;().Include(t =&gt; t.Leaves). A path goes
    /// further (l =&gt; l.LeaveType.Group; through a list as text: "Leaves.Approver"). Without it a navigation stays empty.
    /// </summary>
    public static class DataQueries
    {
        // Set by the core (App.Persistence) when it starts: its database layer's Include. Never by process code.
        internal static Func<IQueryable, LambdaExpression, IQueryable>? IncludeNavigation { get; set; }
        internal static Func<IQueryable, string, IQueryable>? IncludePath { get; set; }

        public static IQueryable<T> Include<T, TProperty>(this IQueryable<T> source, Expression<Func<T, TProperty>> navigation) where T : class =>
            (IQueryable<T>)(IncludeNavigation ?? throw NotConnected())(source, navigation);

        public static IQueryable<T> Include<T>(this IQueryable<T> source, string navigationPath) where T : class =>
            (IQueryable<T>)(IncludePath ?? throw NotConnected())(source, navigationPath);

        private static InvalidOperationException NotConnected() =>
            new("Include works on Context.Data.Query<T>() inside the product, which connects it when it starts.");
    }
}
