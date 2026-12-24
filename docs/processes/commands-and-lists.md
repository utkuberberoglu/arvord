# Commands and lists

**I want to:** show a list on a page, let `page.js` ask the C# code for data or save something, add a list page to the menu,
or put buttons on rows that start another process.

## Commands: `[Command("name")]`

`public <any type> Name(CommandRequest<TForm> request)`. A command is the one way a page's script reaches the process's
C# code. `page.js` calls it by name - `page.command("myLeaves", { year: 2026 })` - and only by name: no SQL and no table name
ever comes from the browser.

- `request.Args` holds the arguments page.js sent: strings, numbers (as `decimal`), booleans or null; a list or an object
  arrives as its JSON text. `request.Arg<T>("name")` reads one as the type you ask for (default when missing or not
  convertible).
- `request.Form` holds the values typed on the page so far.
- The answer is anything that serializes to JSON - a list, an object, a number. Property names reach JavaScript with a small
  first letter (`RequestNumber` becomes `requestNumber`).
- To refuse, return `CommandResult.Fail("one plain sentence")`: page.js's promise is rejected with that message. To answer
  data and keep the option of refusing, return `CommandResult.Ok(data)`.
- A command may read and write. Its writes share one transaction and are kept only when it finishes without failing; a
  `Fail` or an exception keeps nothing.
- **Who may run it:** on a start form, whoever may start the process; on a task page, only the person who can act on that
  step now. A command marked `ReadOnly = true` runs without writing (a write fails it) and may be run by anyone who may see
  the process - its initiator, the people above them, earlier actors, watchers - which is what a page needs to show where a
  process stands. On the page of a step already done, no script and no command runs.
- `request.Context.StepId` is the step whose page is shown; `InstanceId` is `Guid.Empty` on a start form.

```csharp
using App.Sdk;
using App.Sdk.Tables;
using System.Globalization;

namespace App.Processes.LeaveRequest
{
    public sealed partial class LeaveRequestProcess
    {
        /// <summary>The initiator's leaves, newest first, with their outcome as a state in the list.</summary>
        [Command("leaveHistory", ReadOnly = true)]
        public object LeaveHistory(CommandRequest<LeaveRequestFormData> request)
        {
            var person = request.Context.Initiator.Id;
            var rows = (from l in request.Context.Data.Query<Leave>()
                        join i in request.Context.Query<WorkflowInstance>() on l.Id equals i.Id
                        where i.InitiatorUserId == person
                        orderby l.StartDate descending
                        select new { l.Id, i.RequestNumber, i.Status, Type = l.LeaveType.Name, l.StartDate, l.Days, l.Outcome })
                .Take(50)
                .ToList();
            return rows.Select(r => new
            {
                r.Id,
                No = r.RequestNumber,
                r.Type,
                From = r.StartDate.ToString("d MMM yyyy", CultureInfo.InvariantCulture),
                r.Days,
                Outcome = r.Status == "Cancelled" ? new CellState("Cancelled", StateTone.Stopped)
                    : r.Outcome == "Accepted" ? new CellState("Accepted", StateTone.Done)
                    : r.Outcome == "Rejected" ? new CellState("Rejected", StateTone.Stopped)
                    : new CellState("Waiting", StateTone.Waiting, "Request Check")
            });
        }

        /// <summary>Adds a leave type (args: name); refuses an empty or a repeated name.</summary>
        [Command("addLeaveType")]
        public object AddLeaveType(CommandRequest<LeaveRequestFormData> request)
        {
            var name = request.Arg<string>("name")?.Trim() ?? "";
            if (name.Length == 0)
                return CommandResult.Fail("Write the leave type's name.");
            var data = request.Context.Data;
            if (data.Query<LeaveType>().Any(t => t.Name == name))
                return CommandResult.Fail($"There is already a leave type named {name}.");
            var added = data.Set<LeaveType>().Add(new LeaveType { Name = name });
            return CommandResult.Ok(new { added.Id, added.Name });
        }
    }
}
```

## A list on a page

`<bpm-list>` and `<bpm-tree>` in `page.html` fill themselves from a command called with no arguments (a tree also with
`{ parent }` when a row is opened). `columns` names the rows' properties as written in C#, `labels` the headings in the same
order. A row's `Id` goes to the row as `data-id`.

```html
<section class="bpm-section" data-bpm-section data-columns="1">
  <h2 class="bpm-section-title">Earlier leaves</h2>
  <div class="bpm-grid">
    <bpm-list command="leaveHistory" columns="No,Type,From,Days,Outcome"
              labels="Process No.,Leave type,From,Days,Outcome" empty="No leaves yet."></bpm-list>
  </div>
</section>
```

With `empty`, the list says that sentence when it has no row, says "Loading…" while it waits, and shows the command's own
message with **Try again** when the command fails. The Page designer writes a list for you: drop **List** on the page,
choose the table and the columns; it writes `Commands/<Name>.cs` once and places the list. Under an Id column that points to
another table, **Also show from <table>** offers that table's columns: the list then shows, say, the leave type's name instead
of `LeaveTypesId` (`LeaveTypesLeaveType = ....Where(x => x.Id == r.LeaveTypesId).Select(x => x.LeaveType).FirstOrDefault()`,
read in the same query); the Id stays in the row. To change its columns, order or
filter later, right click the list (or Settings) → **Edit list…**: the same choices, as the code has them now; Save writes the
command's body again and the list takes the columns (save the page). Its row buttons stay; a column a button fills from cannot
go until the button does. Once you change the command's query by hand, the designer leaves it to you ("changed by hand"). A
list leaves out the rows removed from use (`.Where(r => !r.IsDeleted)`) when its table has a yes/no `IsDeleted`.

**Add New / Edit / Delete…** (right click a list): the designer makes a process for the list's records - a Dropdown that opens
a record, a field for each column, "Removed from use" (`IsDeleted`; a record is never deleted) and **Save**, each field written
to the record chosen ([writing to a table](writing-to-a-table.md) "The record chosen in a Dropdown"; none chosen makes a new
one) - and puts **Edit** on the list's rows and **New …** on the page. Save its version and put it to use; then change it as
any process. The same can be built by hand with Write to a table…, Add a row button… and Add a start button….

A **state** in a cell: return `new CellState("Waiting for approval", StateTone.Waiting, "Request Check")` as a row's
property. The list draws the product's pill; its colour is the page's CSS by the tone, never code. The tones: `Draft`,
`Waiting`, `Open`, `Part`, `Done`, `Stopped`, `Problem`, `Warning`.

A list that only shows a date gives text it formats itself, as above; a moment goes out in UTC ([dates](dates.md)).

## A list page in the menu: `[DataList]`

A method with a command's signature, marked
`[DataList("<list-guid>", "Title", Columns = "...", Labels = "...", Filters = "...")]`, is a page of its own in the menu, in
its process's group. Its arguments are `filter` (one of `Filters`; empty means the first), `q` (the search box) and `parent`
(a row's Id when it is opened: answer the rows under it). Each row has an `Id`; a row with `HasChildren = true` can be
opened. Whoever may start the process sees the list, and administrators. The list's GUID is a new one you make.

## Buttons that start another process

- `[RowAction(typeof(TargetProcess), "Label", Fill = "Field=RowProperty;...", When = "BoolProperty")]` next to a
  `[DataList]`, or next to a `[Command]` whose rows a `<bpm-tree>` shows: a button on each row that opens the target's start
  form filled from the row. `Fill` uses the target form's property names; a Grid's column is `Table.Column=RowProperty`
  (one row). A filled field that has choices (`[Lookup]`) is taken as chosen, so what comes with the choice is filled too.
  `When` names a yes/no property of the row: the button shows only where it is true.
- `[StartButton(typeof(TargetProcess), "Label", Fill = "Field=ThisFormField")]` on the process class: a button on the
  process's pages, filled from this page's fields.

Only people who may start the target process see either button.

```csharp
using App.Sdk;

namespace App.Processes.LeaveRequest
{
    [StartButton(typeof(LeaveRequestProcess), "New leave request", Fill = "LeaveType=LeaveType")]
    public sealed partial class LeaveRequestProcess
    {
        /// <summary>A menu page: the leave types, how many leaves each has, and a button to ask for one.</summary>
        [DataList("00000000-0000-0000-0000-000000000041", "Leave types", Columns = "Name,Taken", Labels = "Leave type,Leaves")]
        [RowAction(typeof(LeaveRequestProcess), "Ask for this leave", Fill = "LeaveType=Choice")]
        public object LeaveTypes(CommandRequest<LeaveRequestFormData> request)
        {
            var search = request.Arg<string>("q") ?? "";
            return request.Context.Data.Query<LeaveType>()
                .Where(t => t.Name.Contains(search))
                .OrderBy(t => t.Name)
                .Select(t => new { t.Id, t.Name, Taken = t.Leaves.Count })
                .ToList()
                .Select(t => new { t.Id, t.Name, t.Taken, Choice = new Reference(t.Id, t.Name) });
        }
    }
}
```

`Fill = "LeaveType=Choice"` puts the row's `Reference` into the Dropdown field `LeaveType`; its `[Lookup]` then takes it as
chosen.

### From the Page designer

Right click a list → **Add a row button…**, or the page → **Add a start button…**: choose the process, the button's label and
what fills each field of its start form. The designer writes the attribute line itself, under the command's (or the process
class's) attributes. For a list it writes, it also marks the command `ReadOnly = true` and gives each row the record a Dropdown
of the list's table takes - `LeaveType = new Reference(r.Id, r.Name)`, read as that Dropdown shows a record - so "Edit" opens the
editing process on the row's record; a query changed by hand is told the line to add instead. A `<bpm-list>` with row buttons
becomes a `<bpm-tree>` (a list draws no buttons). A button whose line is still as the designer wrote it is taken out from the
same menus; otherwise remove it in the editor. A command's row buttons show on start forms - a report's page -; a task page draws
none.

## Reports

A process made as a **Report** (Design → New process → Report) has a page and fields (its parameters) but no actions or
paths. Its page shows **Refresh** instead of actions, and **Download** above every list. Its lists are commands like any
other; `page.refreshLists()` fills them again from `page.js`.
