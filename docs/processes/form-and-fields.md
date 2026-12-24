# The form class and its fields

**I want to:** add a field, use a field in code, keep my own helpers next to the fields.

## Adding a field

Fields are added in the **Page designer**: drag an item from the **Add** list onto the page (Text box, Number, Decimal, Date,
Date & time, Checkbox, Dropdown, Started by, Acting person, Grid...) and answer the dialog. Every field gets an Id (a GUID), a label, a type and a
**code**. The code is made from the label when the field is added and never changes afterwards; it is the C# property
name, the `name` of `<bpm-field name="...">` in `page.html`, and the field's name in the database.

The designer writes the field into the form class, `<Process>FormData.cs`, between two lines it owns:

```csharp
using App.Sdk;

namespace App.Processes.LeaveRequest
{
    /// <summary>The fields of the "Leave Request" process: request.Form in its code.</summary>
    public sealed class LeaveRequestFormData
    {
        // bpm:form-fields begin - rewritten by the page designer when the fields change; your own members go outside this block
        /// <summary>"Leave type" (Reference).</summary>
        [Field("00000000-0000-0000-0000-000000000011")]
        public Reference? LeaveType { get; set; }
        /// <summary>"Leave type": the chosen record's Id.</summary>
        public Guid? LeaveTypeId => LeaveType?.Id;

        /// <summary>"Start date" (Date).</summary>
        [Field("00000000-0000-0000-0000-000000000012")]
        public DateTime? StartDate { get; set; }

        /// <summary>"End date" (Date).</summary>
        [Field("00000000-0000-0000-0000-000000000013")]
        public DateTime? EndDate { get; set; }
        // bpm:form-fields end

        /// <summary>Your own member: both dates are given. The designer never touches it.</summary>
        public bool HasDates => StartDate is not null && EndDate is not null;
    }
}
```

## What each type becomes

| Field (designer) | Kept in the form as | C# property |
| --- | --- | --- |
| Text box | text | `string?` |
| Number | a whole number | `long?` |
| Decimal | a number | `decimal?` |
| Date | a day, `yyyy-MM-dd` | `DateTime?` at 00:00, with no time zone ([dates](dates.md)) |
| Date & time | a moment in UTC | `DateTime?` in UTC ([dates](dates.md)) |
| Checkbox | yes / no | `bool?` |
| Dropdown | the chosen record: its Id and its text at that moment | `Reference?`, plus a read-only `<Code>Id` property |
| Started by, Acting person | the person: their Id and their name ([the person pieces](choices-and-values.md#who-started-and-who-acts-the-person-pieces)) | `Reference?`, plus a read-only `<Code>Id` property |
| Files | `[{ id, name }]` | `List<FileRef>?` |
| Grid | rows | `List<<Code>Row>?` and a nested class `<Code>Row` whose properties are the columns (a [Dropdown column](#a-dropdown-column) as a Dropdown: `Reference?` plus `<Column>Id`; a grid written to a table also `[RowId] Guid RowId`, [its row's Id](#a-grid-rows-id)) |

Every property is nullable: a field added later has no value in runs that started before it. The values are kept with the
run by field GUID (`WorkflowInstances.FormData`), so changing a label or moving a field changes nothing that is stored.

## Grid columns

A Grid's columns are fields too, each with its own `[Field]` GUID, and can be Text, Number, Decimal, Date, Date & time,
Checkbox or **Dropdown**. They are added in the Grid's own dialog: the **Add · Grid** dialog opens it once the grid is made, and
✎ (or a double-click) on the grid opens it later - a label and a type per column. Outside the form class the row class is named
through it:

```csharp
using App.Sdk;

namespace App.Processes.Expenses
{
    public sealed class ExpensesFormData
    {
        // bpm:form-fields begin - rewritten by the page designer when the fields change; your own members go outside this block
        /// <summary>"Lines" (Table): one LinesRow per row.</summary>
        [Field("00000000-0000-0000-0000-000000000102")]
        public List<LinesRow>? Lines { get; set; }

        /// <summary>A row of "Lines".</summary>
        public sealed class LinesRow
        {
            /// <summary>"Item" (Text).</summary>
            [Field("00000000-0000-0000-0000-000000000103")]
            public string? Item { get; set; }

            /// <summary>"Quantity" (Decimal).</summary>
            [Field("00000000-0000-0000-0000-000000000104")]
            public decimal? Quantity { get; set; }

            /// <summary>"Supplier" (Reference).</summary>
            [Field("00000000-0000-0000-0000-000000000105")]
            public Reference? Supplier { get; set; }
            /// <summary>"Supplier": the chosen record's Id.</summary>
            public Guid? SupplierId => Supplier?.Id;
        }
        // bpm:form-fields end

        /// <summary>Your own member: the lines that name an item.</summary>
        public IEnumerable<LinesRow> FilledLines => (Lines ?? []).Where(l => !string.IsNullOrWhiteSpace(l.Item));
    }

    public static class ExpenseLines
    {
        public static decimal TotalQuantity(ExpensesFormData form) =>
            form.FilledLines.Sum((ExpensesFormData.LinesRow line) => line.Quantity ?? 0);

        /// <summary>The suppliers the lines name, each once: by the chosen record's Id, never by its text.</summary>
        public static List<Guid> Suppliers(ExpensesFormData form) =>
            form.FilledLines.Select(line => line.SupplierId).OfType<Guid>().Distinct().ToList();
    }
}
```

### A Dropdown column

A **Dropdown** column is a record chosen in each row - by its name, as a Dropdown field is - whose Id is kept: the row class
holds it as a `Reference?` (the record's Id and the text it read as when it was chosen) with a read-only `<Column>Id`, as the
form holds a Dropdown field. Use it whenever a line names a record of a table: an item, a supplier, a tax, a person. In the
Grid's dialog choose the type **Dropdown**, then - as in the Dropdown dialog - **Records from** (this process's tables, the
shared tables, the product's; people are the `User` table) and the columns a record is **Shown by**, and **Add column**. The
designer writes its choices once, `Fields/<Grid><Column>.cs` (`Fields/LinesSupplier.cs` here), the same code as a Dropdown
field's choices ([choices](choices-and-values.md#a-dropdown-column)) bound to the column's GUID; from then on the file is
yours. It has no read-only value (`[FieldDefault]`): a column has no step modes, so none would ever run - give a row its
record by a choice of another column (`FillColumn`), by `[Defaults]`, or in your code.

On the page each Supplier cell lists the choices as the person types and shows the chosen record's name; the record is what
is sent and kept (`{ "id": ..., "text": ... }`, row by row). Text typed and not chosen is no value: leaving the cell empties it,
and a paste from a spreadsheet empties a Dropdown cell it lands on - the person chooses there. A done step and a read-only
grid show the record's name. In your code: `request.Form.Lines[i].Supplier?.Id` (or `.SupplierId`).

**Before this column type** a line carried a record in two Text columns - the name, with a `[Lookup]` on it, and its Id in a
second column hidden by the page's CSS (the inventory and trade package's Tax and Tax Id still do, and keep working). For new
work use a Dropdown column: one column, the Id kept with the name, nothing to hide, and pasted text never passes for a record.

A column's type changes only while no process has stored a value for it, as a field's. In the Grid's dialog a column does not
become a Dropdown or stop being one: delete it (its choices file goes with it) and add the column you want.

### A grid row's Id

A grid row can carry an **Id that stays the same row's** from step to step - when the row is edited, the rows are put in another
order, other rows are taken out, the page is drawn again, a choice fills one of its cells, or your code changes the list. It is
what lets a table row written from a grid row be found again ([a grid's rows](writing-to-a-table.md#a-grids-rows)). Only a grid
whose row class asks for it has one: a `Guid` property marked `[RowId]` (SDK 1.18). The page designer adds it - the first line
of the row class - when the grid is written to a table, and keeps it from then on:

```csharp
        /// <summary>A row of "Lines".</summary>
        public sealed class LinesRow
        {
            /// <summary>The row's Id: kept from step to step; the table row written from this row has the same Id.</summary>
            [RowId]
            public Guid RowId { get; set; }

            /// <summary>"Item" (Text).</summary>
            [Field("00000000-0000-0000-0000-000000000103")]
            public string? Item { get; set; }
            ...
```

Who gives the Id:

- **A row typed on the page** gets its Id from the product when the step's action is taken. A row sent back keeps its Id only
  when this process's grid has that row already; an Id this grid never had - made up, or another process's row's - and the
  second row sent with the same Id get new ones. The browser is never trusted with an Id.
- **Your code** may set any Id (`row.RowId = ...`). A row it adds without one, or with an Id a row above it in the list has,
  gets a new Id when the code is done - and, in an action's code, before the step's Post-work runs, so the Post-work finds
  the row by it.
- **A list that comes from elsewhere** gets new Ids: a sub-process's start form, `[Defaults]`, a lookup's `Fill` of the whole
  list, `?fill=` and a row or start button's `Fill`.

The page keeps a row's Id with the row and never shows it; a row added there has none until the action is taken, and a paste
never copies one. In the stored form a row is `{ "id": "<guid>", "<column-guid>": value, ... }` - `id` is never a column's key.
A grid without `[RowId]` stores its rows exactly as before. A custom component on such a grid gets each row with its `id`: it
keeps it on the row and sends it back (`App.Sdk/web/bpm-component.d.ts`); a row it sends without one is a new row.

## The rules of the file

- The designer rewrites **only** the block between `// bpm:form-fields begin` and `// bpm:form-fields end`, each time the
  fields change. Everything outside it - your usings, comments, properties and methods - is kept as it is.
- Never edit inside the block. To change a field, change it in the Page designer.
- Keep one begin line and one end line, each on a line of its own among the class's members (not inside a nested class).
  If the designer cannot read the file safely - it does not parse, the class is missing or there twice, the lines are
  wrong - it writes nothing and says why.
- A deleted field leaves the block. Code that still uses it stops compiling at that line, and the error strip shows where.
  Its stored values stay in the runs that have them. What else goes with it: [Deleting a field](#deleting-a-field).
- A property you add without `[Field]` is not stored; it is yours to compute from the fields.
- The product makes the form object itself, so the class needs a public constructor without parameters.

The Page designer opens the file from its toolbar: **Open file ▾ → Form data**.

## Deleting a field

Right click a field in the Page designer → **Delete field…**. Everything the designer wrote for the field goes with it, in
every file it is in, as long as it is still as the designer wrote it:

| Where | What goes |
| --- | --- |
| `<Process>FormData.cs` | its property, from the designer's block |
| `Fields/` | its own file - its choices (`[Lookup]`) and its read-only value (`[FieldDefault]`) - when the file binds nothing else; and the line of another Dropdown's choices that fills it (`.Fill(f => f.Field, r.Column)`) |
| `Steps/On<Step>Exit.cs` | its line in each step's Post-work block; a block left with no line goes whole ([writing to a table](writing-to-a-table.md#deleting-a-bound-field)) |
| `Saves/` | its line in a file that writes a row on one action |
| `Steps/On<Step>Exit.cs` - a grid's loop | a grid column's line; the loop when its last line goes, or when the grid is deleted |
| every page - the shared one and each step's own | its `<bpm-field name="...">` in `page.html`, and its rule in the designer's block of `page.css` (the block too when no rule is left in it) |

A grid's column goes the same way from the form class (and its own `Fields/` file, if any - a Dropdown column's choices,
`Fields/<Grid><Column>.cs`); nothing of a top-level field with the same code is touched. A column whose grid is written to a
table loses its line in the grid's loop in each step's Post-work, and the loop goes with its last line; a grid deleted takes
its loops ([a grid's rows](writing-to-a-table.md#a-grids-rows)). `Saves/<Table>Rows.cs` stays, as a record file does.

Nothing you wrote is changed. What still names the field is listed before you confirm (the lines of code and of `page.js`)
and, after the delete, at the top of the designer with its file and line - "The code still uses "Start date":
LeaveRequest/Steps/OnStartExit.cs:17, LeaveRequest/Pages/Default/page.js:4":

- a C# line naming `request.Form.<Property>` (or a record's `form.<Property>`), a line of yours left in a Post-work block, a
  `Fill` of a `[RowAction]` or `[StartButton]` - of any process - that names it (the process holding that button is
  unavailable until it is changed);
- a `page.js` line holding its code as a string (`page.field("StartDate")`) and a `page.css` rule outside the designer's block
  naming it (`[name="StartDate"]`), on any page of the process.

Change those lines. C# that still uses the field does not compile, so the error strip shows each one too, also a use through a
lambda (`f => f.StartDate`) the list does not find. A page's lines do not stop anything, which is why they matter: a field added
later gets its code from its label, so a new "Start date" is `StartDate` again, and a `page.field("StartDate")` or a
`[name="StartDate"]` rule left behind would take it over. The designer's own place and style of the old field never do:
they are gone.

What stays on purpose: the field's row in the database, marked deleted (runs that have its values still read them, and the
`WorkflowInstanceValues` views show them with `IsDeleted`), its steps' modes, the saved versions, a table's column it was
written to and the table, the record file `Saves/<Table>Record.cs` (yours once written; another field or an action may use
it), a file that writes a row on one action even with no field left in it (it still adds the row), and a custom component
(`Components/<name>.js`, which other fields may use).

## Using fields in code

Every request object has the form: `request.Form.StartDate`. Where a method names a field - a page rule, a validation error,
a choice that fills another field - it takes a lambda on the form, `f => f.StartDate`. The product reads the `[Field]` GUID
behind the property; a lambda that names a property without `[Field]` fails when it runs.

Next: [page rules](page-rules.md) narrow how a step shows the fields.
