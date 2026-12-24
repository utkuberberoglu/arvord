# Data tables

**I want to:** keep business data in tables of my own, relate them, read and write them, and change them later.

## A table is a class

A class marked `[DataModel("<guid>")]`, in the process's namespace, with `public Guid Id { get; set; }`, is a table. The
product makes it when the code compiles (and at every start of the API) in the `process` schema:
`process.<Process>_<Class>` - the process class's name without "Process", then the class name
(`process.LeaveRequest_Leave`). The GUID ties the class to its table, so renaming the class keeps the table; make a new
GUID for every new class and never change it.

The Page designer writes the class for you: **Data panel → Tables → + New table**, a singular name (Leave) and its columns -
each with a type (Text, Number, Decimal, Date, YesNo, Reference), what a Reference points to, a length for text, and
whether it is required. Every table starts with three columns, as the product's own tables have them - `IsDeleted` (Yes/No:
a record is removed from use, never deleted), `CreatedAt` and `UpdatedAt` (the product fills both when a row is added or
changed) - made with the table unless you take them off with ×; Edit table… offers the ones an older table lacks (its rows
get No, and the moment the column is added as their `CreatedAt`). It writes `Models/<Name>.cs` once and opens it; from then on the class is yours. Right click a
table → **Edit table…** opens the same dialog with the table's columns in it: add, rename, change or remove them there, and
the class and the table both follow ([Edit table](#edit-table)). Other processes can use the table too - it stays this
process's ([using another process's table](#using-another-processs-table)).

```csharp
using App.Sdk;

namespace App.Processes.LeaveRequest
{
    /// <summary>How a balance came to be (stored as its name).</summary>
    public enum BalanceSource
    {
        Yearly,
        Carried,
        Manual
    }

    /// <summary>One person's days of one leave type in one year.</summary>
    [DataModel("00000000-0000-0000-0000-000000000033"), Unique(nameof(UserId), nameof(LeaveTypeId), nameof(Year))]
    public sealed class LeaveBalance
    {
        public Guid Id { get; set; }
        [References(typeof(App.Sdk.Tables.User))] public Guid UserId { get; set; }   // a product table: [References] and a Guid
        public Guid LeaveTypeId { get; set; }                                         // the key column of the navigation below
        public LeaveType LeaveType { get; set; } = null!;                             // a navigation: never a column
        [Index] public int Year { get; set; }
        [Precision(5, 1)] public decimal Days { get; set; }
        [DefaultValue(BalanceSource.Yearly)] public BalanceSource Source { get; set; }
        [MaxLength(500)] public string? Note { get; set; }                            // "?": the column allows NULL
        public DateTime CreatedAt { get; set; }                                       // set by the product when the row is added
        public DateTime? UpdatedAt { get; set; }                                      // set by the product on every update
    }

    /// <summary>Who stands in during a leave: a link model, many-to-many between Leave and User.</summary>
    [DataModel("00000000-0000-0000-0000-000000000034"), Unique(nameof(LeaveId), nameof(UserId))]
    public sealed class LeaveSubstitute
    {
        public Guid Id { get; set; }
        [References(typeof(Leave))] public Guid LeaveId { get; set; }
        [References(typeof(App.Sdk.Tables.User))] public Guid UserId { get; set; }
    }
}
```

## Columns

| C# property | SQL Server | PostgreSQL |
| --- | --- | --- |
| `string` with `[MaxLength(n)]` (1-4000) | `NVARCHAR(n)` | `varchar(n)` |
| `string` | `NVARCHAR(MAX)` | `text` |
| `int` / `long` | `INT` / `BIGINT` | `integer` / `bigint` |
| `decimal` (with `[Precision(p, s)]`) | `DECIMAL(19,4)` (`DECIMAL(p,s)`) | `numeric(19,4)` (`numeric(p,s)`) |
| `double` | `FLOAT` | `double precision` |
| `bool` | `BIT` | `boolean` |
| `DateTime` | `DATETIME2(0)` | `timestamp(0) without time zone` |
| `Guid` | `UNIQUEIDENTIFIER` | `uuid` |
| an enum | `NVARCHAR(100)`, its name | `varchar(100)`, its name |
| `Id` | `UNIQUEIDENTIFIER` primary key | `uuid` primary key |

Text compares without regard to case: on PostgreSQL the product gives text columns its case-insensitive collation `"ci"`, on
SQL Server the database's collation decides (case-insensitive unless the server was set up otherwise). A `DateTime` keeps
whole seconds and no time zone: store UTC moments,
or a day at 00:00 ([dates](dates.md)). Any other property type makes the process unavailable; `[NotMapped]`
(`System.ComponentModel.DataAnnotations.Schema`) leaves a property out.

**NULL follows the C# type:** `int`, `Guid`, `DateTime`, `string` (nullable reference types are on) are NOT NULL; `int?`,
`Guid?`, `string?` allow NULL; `[Required]` makes any column NOT NULL.

| Attribute | Means |
| --- | --- |
| `[MaxLength(n)]` | a text column's length |
| `[Precision(p, s)]` | a decimal's precision and scale |
| `[Index]` | an index on the column |
| `[Unique]` on a property, `[Unique(nameof(A), nameof(B))]` on the class | no two rows alike; NULLs do not count |
| `[Required]` | NOT NULL even where the C# type allows null |
| `[DefaultValue(v)]` | the value rows already in the table get when this NOT NULL column is added |
| `[References(typeof(X))]` | a `Guid` column holding the Id of a row of `X` - a model of this process, of another process or of a shared module, or a product table |

These are `App.Sdk`'s attributes. `System.ComponentModel` has a `DefaultValue` and `System.ComponentModel.DataAnnotations`
a `MaxLength` and a `Required` too: do not add those usings to a table's file.

`CreatedAt` (`DateTime`) and `UpdatedAt` (`DateTime?`) are filled by the product when present. A table whose rows can change
should have `UpdatedAt`.

## Relations, written as in Entity Framework

A relation is a `Guid ...Id` column holding the other row's Id: a real foreign key, with an index.

- **Many-to-one:** the key column and, if you want the row itself, a navigation next to it:
  `public Guid LeaveTypeId { get; set; }` + `public LeaveType LeaveType { get; set; } = null!;`. The key column is found as
  EF finds it: the one `[ForeignKey]` names, else `<Navigation>Id`, else `<Class>Id`, else the one column marked
  `[References(typeof(Class))]`.
- **One-to-many:** a list on the other side, `public List<Leave> Leaves { get; set; } = [];` - never a column. Its other
  side is the one relation pointing back, or the navigation `[InverseProperty]` names.
- **Many-to-many:** a link model with two references and `[Unique(a, b)]` over both (`LeaveSubstitute` above).
- **One-to-one:** a reference with `[Unique]`.
- **A product table** (`App.Sdk.Tables.*`) is reached only by `[References]` and a `Guid` column, and joined in a query;
  navigations are between models (your process's, another process's, a shared module's). A list holds rows of your own
  process's tables only; read another's rows with a query.

**No cascade.** Removing a row never removes other rows with it: a row others point to cannot be removed, and the refusal
says which table points to it.

## Reading and writing

`Context.Data.Query<T>()` is a read-only LINQ query that runs in SQL when it is enumerated (`ToList`, `First`, `Count`...).
It can use navigations, `Include` (the SDK's own: `using App.Sdk;`) and joins with the product tables
(`Context.Query<T>()`) in the same query. Without `Include`, a navigation stays empty.

`Context.Data.Set<T>()` writes: `Add` (an empty Id gets a new GUID; returns the row), `Update` (writes every column of the
row), `Remove(id)`, and reads by `Find(id)`, `All()` and `Where("condition", new { name = value })` - a SQL condition with
`@name` parameters; never glue values into the text. A set navigation gives its key column the related row's Id; a related
row its table does not have yet is added with the row.

`Context.Data.Lock("key")` waits until no other call holds the same key and holds it until the call's transaction ends:
two calls that change the same thing run one after the other.

**A table that takes a grid's rows** ([a grid's rows](writing-to-a-table.md#a-grids-rows)) has a row per grid row of each
process: its `Id` is the grid row's Id and a Reference to `WorkflowInstance` says whose rows they are - add it with **Edit
table…** (a column of type Reference pointing to WorkflowInstance) before writing a grid to the table. Give it a yes/no
`IsDeleted` column when a row taken out of the grid should stay, marked, instead of being deleted (and when other tables point
to its rows: a row others point to is never deleted).

```csharp
using App.Sdk;

namespace App.Processes.LeaveRequest
{
    public sealed partial class LeaveRequestProcess
    {
        /// <summary>The initiator's balances this year, with their leave type loaded.</summary>
        [Command("balances", ReadOnly = true)]
        public object Balances(CommandRequest<LeaveRequestFormData> request)
        {
            var person = request.Context.Initiator.Id;
            var year = request.Context.UtcNow.Year;
            return request.Context.Data.Query<LeaveBalance>()
                .Include(b => b.LeaveType)
                .Where(b => b.UserId == person && b.Year == year)
                .OrderBy(b => b.LeaveType.Name)
                .ToList()
                .Select(b => new { b.Id, Type = b.LeaveType.Name, b.Days, Source = b.Source.ToString() });
        }

        /// <summary>
        /// "Request Check" --Accept-->: the accepted days come off the initiator's balance of that type this year.
        /// The lock keeps two acceptances for the same person from reading the same balance.
        /// </summary>
        [Action("00000000-0000-0000-0000-000000000022")] // the action's Id: "Accept"
        public ActionResult TakeFromBalanceOnAccept(ActionRequest<LeaveRequestFormData> request)
        {
            var data = request.Context.Data;
            var person = request.Context.Initiator.Id;
            if (request.Form.LeaveTypeId is not Guid type || request.Form.DayCount is not decimal days)
                return ActionResult.Continue();
            data.Lock("leave-balance:" + person);
            var balance = data.Set<LeaveBalance>()
                .Where("UserId = @person AND LeaveTypeId = @type AND Year = @year",
                    new { person, type, year = request.Context.UtcNow.Year })
                .FirstOrDefault();
            if (balance is null || balance.Days < days)
                return ActionResult.Reject("The initiator does not have enough days of this leave type left this year.");
            balance.Days -= days;
            data.Set<LeaveBalance>().Update(balance);
            return ActionResult.Continue();
        }
    }
}
```

**A change to a list's rows is a process** (owner's decision 2026-12-05): who changed what is then on record. To add, change or
take out a leave type, make a small process "Leave type": a Dropdown of `LeaveType` - this process's table or [another
process's](#using-another-processs-table) - (its fills put the record's columns into fields), the fields, and each field
written to **the record chosen in the Dropdown** ([writing to a
table](writing-to-a-table.md#the-record-chosen-in-a-dropdown)) - none chosen adds a new one. A Checkbox written to a yes/no
`IsDeleted` column takes one out of use: it stays, marked, and the rows that point to it keep pointing to it. A `[Command]`
that changes such a table directly leaves no record of who changed what.

**Where you may write:** path conditions, action methods, step code, a cancel method and commands not marked `ReadOnly`
write inside their call's transaction. Page rules, defaults, validation, choices, read-only values, list pages and read-only
commands only read; a write there fails.

## Edit table

Right click one of this process's tables in the Data panel → **Edit table…**. Every column the table has is a row (not the
Id): its name, type, what it points to, length, Required and × to remove it (↺ keeps it after all); **+ Add column** adds a
new row. **Save** first says what it will do; when a value would be lost, or other code uses a column you rename or remove,
it shows that above the buttons and waits for you. Then it changes, at once:

- **the class** (`Models/<Table>.cs`): the properties renamed (with the `nameof()` and names in the class's attributes, such
  as `[Unique(nameof(A), nameof(B))]`), changed in place (type, `?`, `[MaxLength]`, `[References]`, `[Required]`) or removed
  with the comment above them, new ones added above the closing brace. Everything else in the file stays as it is.
- **the lines the designer wrote** that use a changed column, while they are as it wrote them: a step's Post-work line
  ([writing to a table](writing-to-a-table.md)) follows a rename, a column made required or optional or a Decimal, and goes
  with a removed column (its block too when it is left empty); `Saves/<Table>Record.cs` gets the column's check renamed,
  taken out (optional, removed) or added (made required); a per-action `Saves/` file's line follows a rename and goes with
  a removed column. The same lines the designer wrote in the [other processes that use the
  table](#using-another-processs-table) - their Post-work lines and their `Saves/<Table>Record.cs` - follow it too.
- **the table, on every database**: a migration written next to the class, `Migrations/NNNN_<what>.sqlserver.sql` and
  `NNNN_<what>.postgresql.sql` (the next number; `0003_LeaveTotalRenamed`, `0004_LeaveEdited` for several changes). It runs
  once like any [migration file](#migration-files): on your database as soon as the code compiles, and on every other
  database this process's code runs on - a test or a live server - at its next start. So the code you deploy carries the
  change with it; nothing is left to do by hand. Adding a column or a reference needs no file: the product adds them.

Any other line that uses a column you rename or remove - your own code, a `Set<Leave>().Where("Total > 0")` condition, in
this process or another - is named with its file and line before anything is written and stays in the strip above the page after; change it then (until
you do, the code does not compile, and the table waits for it: the migration runs with the code that compiles).

What is done, and what is refused - with a sentence saying why and what to do:

| Change | Done when | The table |
| --- | --- | --- |
| Add | always (a required column on a table with rows: as when the product adds one, below) | the product adds it |
| Rename | the new name is not another column's now, and differs by more than capitals | renamed, values, keys and indexes kept |
| Remove | not the key of a navigation or of a list, not one of several in a `[Unique]` on the class; values lost are confirmed first | dropped with its key and indexes |
| Required | every row has a value ("N rows have no value: fill them first") | NOT NULL |
| Optional | always | NULL allowed |
| Length | shorter only when no value is longer; no limit only without an index | its type changed |
| Type | only Number to Decimal (every whole number fits); for another type add a new column, copy the values in code, remove the old one | its type changed |
| Points to | not a navigation's or a list's key; to another table only while the column holds no Id | the old foreign key dropped, the product makes the new one |

Only this process's own tables are edited here (another process's table in that process's Page designer, a shared module's
table in its module's code), and only while the process's code compiles and runs as it is written: the table is changed from
what the code compiled.

The checks look at your database; another database may hold what yours does not. There the migration stops as any failing
migration does (undone, reported, the later ones wait) - a column made required while a row is empty, a text shortened
below a longer value - and you fix the rows with a migration of your own before it. A removed column's values go on every
database: that is what removing it means.

The files are yours like any migration: read them, keep them in your version control with the class, never change one that
has run. Each change in them is made only where the column is still as it was, so the same files fit a database the
product has just made from the class as it is now (a new installation): there they change nothing.

## What the product changes by itself, and what needs a migration

When the code compiles (and at every start) the product **only adds**:

- a missing table, and records which class GUID owns it;
- a missing column - allowing NULL; NOT NULL in an empty table; NOT NULL in a table with rows only when it has a default
  (`[DefaultValue]`, or 0 / empty text / false for numbers, text and yes/no), otherwise it adds it allowing NULL and warns;
- a missing foreign key - only when every row points to an existing row (one to a table not made yet waits for the next
  start);
- a missing index or unique key - a unique key only when no rows repeat.

By itself it **never** drops or renames a column, changes a column's type or whether it allows NULL, or drops a table -
[Edit table](#edit-table) does those, with a migration. What it could not do as a class you changed in the editor says is
shown in the Page designer's Data panel, as amber notes under the table ("· N to fix"); a failed migration is shown above
the list; the API's log has every line. Those notes say what to do:

- a column whose type or NULL differs from the class - not changed; write a migration;
- a column the class no longer has - kept; drop it with a migration (while it is NOT NULL, new rows are refused);
- a required column added to a table with rows and no default - added allowing NULL; fill it and make it NOT NULL with a
  migration;
- rows that block a new foreign key or unique key - fix them with a migration.

Renaming a property in the editor is not a rename for the product: it adds the new column and keeps the old one. Rename it
with [Edit table](#edit-table) instead - or write the migration that copies the values and drops the old column.

## Migration files

A change the product does not make is an SQL file of the process: `<Process>/Migrations/NNNN_name.sql`. [Edit
table](#edit-table) writes the ones its changes need. For anything else - putting a table's starting rows in, filling a
column from another, fixing rows a new key or `NOT NULL` needs - write one yourself: a new file in the process's
`Migrations` folder (make the folder when there is none), named with the next number after the files there and a word or
two for what it does (`0005_LeaveTypes.sql`), saved as UTF-8. The build carries it (`EmbeddedResource`), and on your machine
it runs as soon as it is saved.

- Each file runs **once**, in name order, at the next compile or start: after the new tables and columns are made and
  before the new keys and indexes, so a migration can fix the data a new key needs. Each runs in one transaction; a line with
  only `GO` separates batches. `process.DataMigrations` records what ran, by file name. When a file has run, the product
  looks at its process's tables again before it makes the keys, so what the file renamed or dropped is no longer "to fix".
- A file that fails is undone and reported; the later ones wait until it is fixed. A file that ran never runs again:
  changing it changes nothing where it ran - write a new one.
- **Both databases:** the product runs on SQL Server or PostgreSQL. A plain `.sql` file runs on either, so write it in SQL
  both run, with names in double quotes (`"process"."LeaveRequest_Leave"`). Where the SQL must differ, write
  `NNNN_name.sqlserver.sql` and `NNNN_name.postgresql.sql`: each database runs its own instead of a plain file of that name,
  and skips a name that has only the other's file.

A table's starting rows, one plain file both databases run (a fixed Id keeps a row the same on every database):

```sql
-- Migrations/0005_LeaveTypes.sql
INSERT INTO "process"."LeaveRequest_LeaveType" ("Id", "Name") VALUES ('7d2f4c1e-0b8a-4c55-9a1e-2f6b9c3d4e01', 'Annual');
INSERT INTO "process"."LeaveRequest_LeaveType" ("Id", "Name") VALUES ('7d2f4c1e-0b8a-4c55-9a1e-2f6b9c3d4e02', 'Sick');
```

The examples below are what Edit table writes for you; they show the shape of a change written by hand. A property renamed
in the editor from `Total` to `Days`: the product has added `Days` and kept `Total`. One plain file, SQL both run:

```sql
-- Migrations/0002_TotalToDays.sql
UPDATE "process"."LeaveRequest_LeaveBalance" SET "Days" = "Total";
ALTER TABLE "process"."LeaveRequest_LeaveBalance" DROP COLUMN "Total";
```

A NOT NULL column the product added to a table that already had rows carries a default constraint named
`DF_<table>_<column>` (a name longer than 63 characters is cut and ends with a hash); on SQL Server it must be dropped (`ALTER TABLE ... DROP CONSTRAINT "DF_..."`) before the column, so
dropping such a column is a `.sqlserver.sql` / `.postgresql.sql` pair.

`Note` made longer (`[MaxLength(500)]` to `[MaxLength(1000)]`): the product only warns that the type differs, and changing a
type is written differently on each database - so two files of one name. On PostgreSQL the product makes text columns with
its case-insensitive collation `"ci"`; keep it when you change the type.

```sql
-- Migrations/0003_LongerNote.sqlserver.sql
ALTER TABLE "process"."LeaveRequest_LeaveBalance" ALTER COLUMN "Note" NVARCHAR(1000) NULL;
```

```sql
-- Migrations/0003_LongerNote.postgresql.sql
ALTER TABLE "process"."LeaveRequest_LeaveBalance" ALTER COLUMN "Note" TYPE varchar(1000) COLLATE "ci";
```

## Using another process's table

A table stays in the process that made it - its name (`process.LeaveRequest_LeaveType`), its rows and its class, with the
class's navigations and lists to its own process's tables - and **any other process reads and writes it** (owner's decision
2026-12-06). Nothing moves.

- **In code:** name the class by its full name - `request.Context.Data.Query<App.Processes.LeaveRequest.LeaveType>()`,
  `Set<App.Processes.LeaveRequest.LeaveType>()` - or add `using App.Processes.LeaveRequest;` to the file. A table of yours may
  point to it - `[References(typeof(App.Processes.LeaveRequest.LeaveType))] public Guid LeaveTypeId { get; set; }`, a real
  foreign key - and a navigation to it works as to your own; a list of its rows on your class does not (a list holds your own
  tables' rows: read the others with a query). It is written through the same transaction, locks and rules as your own
  tables: a row other tables point to is not removed, whichever process owns them.
- **In the Page designer:** **Records from** (a Dropdown, a list) and **Read from a table** list the other processes' tables
  in their own group, **Other processes**, each as "<Process> › <Table>" (Data panel → Tables shows the same group).
  **Write to a table…** writes one as [the record chosen in a Dropdown](writing-to-a-table.md#the-record-chosen-in-a-dropdown)
  of it, and only so. The code the designer writes names the class by its full name (`global::App.Processes.LeaveRequest.LeaveType`).
  The designer tells tables by their class names (`Saves/<Table>Record.cs`, `// bpm:fields <Table>`), so another process's
  table whose name is already one this process sees - one of its own, a shared or a product table, or another process's
  of the same name - is not offered there; use it in code by its full name.
- **The process that owns it sees who uses it:** its Tables list says **Used by: Leave type, Leave types** - the processes
  whose tables point to it or whose code names its class. While one does, the process is not deleted: the sentence names them.
  **Edit table…** on it changes their lines too, as its own: the Post-work lines and the `Saves/<Table>Record.cs` the designer
  wrote for it in each of them follow a rename or a new shape and lose a removed column's line; any other line of theirs that
  uses a renamed or removed column is named, as yours are.
- **When the owner's code has problems,** its tables are not used until it is fixed: a process whose tables point to them is
  unavailable, saying whose; one that only reads them in code gets that sentence when it does.

For example, the leave types a leave request keeps, changed by a process of their own: make a process "Leave type" with a
Dropdown "Leave type" whose **Records from** is **Other processes → Leave request › LeaveType** and a text box "Name" written to
`LeaveType.Name` of the record chosen in "Leave type" on Start - none chosen adds a new one. Make a report "Leave types" whose
list reads the same table, then right click the list → **Add a row button…** "Edit" (it starts "Leave type" with the row's
record in its Dropdown) and **Add a start button…** "New" ([commands and lists](commands-and-lists.md#from-the-page-designer)).

## Shared data: modules

Data that belongs to no single process (items, companies) goes in a module. Put its models in a folder of their own, next
to one empty class marked `[DataModule("<guid>")]`; the folder holds no process. Their tables are `process.<Class>`, without
a prefix. Every process reads and writes them as its own (`Query<T>()`, `Set<T>()`, `[References]`, navigations), and the Page
designer lists them under **Shared tables**; a module's models point only to the module's own models and to product tables.
A module has migrations as a process does, and they run before the processes' migrations. A module with a problem makes the
processes that use it unavailable. A module's table is changed in the editor, with a migration in the module's `Migrations/`.
