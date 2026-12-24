# Writing to a table

**I want to:** keep what a process decided in a business table - a leave, an order line, a balance - so reports and other
processes can read it.

## The rule

**What is written to a business table, and when, is code you can see and change** (`Saves/` and the steps' Post-work in
`Steps/`). The Page designer writes the starting code for you; **the product never copies form data to a table by itself** -
the code it wrote does, in your process folder, and you can change or remove it.

Two kinds of data, two places:

| The form | A business table |
| --- | --- |
| The process's own record: what it needs to run, and to open its pages and steps later | The company's business data: what the rest of the company reads |
| Kept by the product with the run, by field GUID | Your `[DataModel]` class, a table in the `process` schema ([data tables](data-tables.md)) |
| Every field, on every step | Only what your code writes, when it writes it |

To look at the form's values in SQL, the database has views that show each with its field's code and label
(`WorkflowInstanceValues`, `WorkflowStepValues`, `WorkflowInstanceTableValues`; `db/README.md` "Reading form data by name").
They are for looking; a business report reads the business table your process writes.

A process has no "accepted" or "rejected" status. Its status is **Running**, **Completed** or **Cancelled** - nothing
else. An outcome a report needs (accepted, rejected, approved amount) is a column the process writes itself, in the action
that decides it ([setting an outcome](#setting-an-outcome)).

## This process's row

Most processes keep **one row per process** in a table: a leave request keeps one `Leave`, a purchase one `Purchase`. That
row's `Id` **is the process's Id** (`request.Context.InstanceId`), so no column has to hold the process, and any code of the
process finds its row with `LeaveRecord.Open(request.Context)`.

**What a step saves is decided in that step's Post-work** (owner's decision 2026-12-01): each step writes only the fields
chosen for it. In a leave request the dates are given by the first person and need no later update, so only Start writes
them; the manager's step writes only the manager's note - a later step can never overwrite what an earlier one decided.

### Binding a field to a column

Page designer:

- **A field already on the form:** right click it → **Write to a table…** → the table (one of this process's own), the
  column, and **the steps** whose Post-work writes it. Ticked at first: the steps where the field is typed (Editable or
  Required on that step); tick others, untick some.
- **A new field:** in the **Add** dialog (or the **Dropdown** dialog) choose **Write to a table**, the table and the column,
  keep **This process's row - on the steps ticked** (the default) and tick the steps; a new field is typed on Start, so Start
  is ticked at first.

Only columns whose type can hold the field's value are offered. On a step, a column is written from one field (or one
[ready value](#ready-values-a-value-without-a-field)). When no column fits, the dialog says why in one sentence: "A text box
holds text, and Leave has no text column. To write an Id, use a Dropdown (a person: Started by or Acting person)."

**A Dropdown's column.** A Dropdown writes the chosen record's Id, so only a column that **points to the table it picks
from** is offered - a Dropdown of `User` into `[References(typeof(App.Sdk.Tables.User))] public Guid EmployeeId`, a Dropdown
of `LeaveType` into `LeaveTypeId`. Another table's Id in it would be refused by the database; the designer refuses it first,
saying what the column points to ("Leave.LeaveTypeId points to LeaveType, but this Dropdown picks from User: choose a column
that points to User."). In the Dropdown dialog the table is the one under **Records from**; for a Dropdown already on the
form it is read from its choices' code (`Fields/<Code>.cs`: the one table its `[Lookup]` method reads with `Query<T>()`).
When that code reads no table or several, every Id column is offered, each saying what it points to, and the choice is
yours.

**Who started and who acts.** The Add list's **👤 Started by** and **👤 Acting person** ([the person
pieces](choices-and-values.md#who-started-and-who-acts-the-person-pieces)) hold a person's Id like a Dropdown of `User`: only a
column that points to `User` is offered, and the line is a Dropdown's - `leave.EmployeeId = request.Form.StartedBy?.Id ??
leave.EmployeeId;`. Nobody types them, so no step is "where it is typed": ticked at first, Started by on the start and Acting
person on no step - tick the step whose actor you want (`leave.ApproverId` on Request Check: who took its action).

### Ready values: a value without a field

Some columns need a value nobody types: who sent the leave, when it was sent. Page designer → **Tables → This process** →
click the table → **Write a ready value…** → the column, the value and the steps:

| Value | Into | The line in the step's block |
| --- | --- | --- |
| **The person who started** | an Id column that points to `User`, or to no table | `leave.EmployeeId = request.Context.Initiator.Id;` |
| **Now** - the moment the step is done (UTC) | a date-time column | `leave.SentAt = request.Context.UtcNow;` |

Only the columns a ready value fits are offered, with the values each takes. Ticked at first: the steps that write it
now; else the start for "the person who started", and no step for "now" - tick the step whose moment it is.

It is one line in the step's block for the table, like a field's: the same block, the same `Saves/<Table>Record.cs`, the
same refusals with the lines to add by hand, and the first ticked step's Post-work opens in your editor at the line. On a
step a column is written from one field or one ready value. Tick another step to add the line there, untick one to take it
off - while it is as the designer wrote it -; untick every step to stop writing it. The table's row in the Tables list says
how many ready values it has, its hover which column gets which on which steps, and its menu's **Go to code…** lists each
line.

**The person acting is not offered:** a timer or a schedule acts too, and its Id is not a person's - the row would be
refused. Use the **Acting person** piece instead (above): its code finds the person, and when no person acts it gives
nothing. **A ready value or a piece?** "The person who started" needs no field; the Started by piece shows the person on
the page too - both write the same Id.

### The code the designer writes

Two kinds of file, both in your process folder:

- **`Saves/<Table>Record.cs`, once per table** - the shared part: `<Table>Record.Open` (this process's row as last saved,
  or a new one - **one row per press of a button**: the action's own code and the step's Post-work get the same row) and
  `<Table>Record.Save` (adds or updates it). No field is in it.
- **Each chosen step's Post-work, `Steps/On<Step>Exit.cs`** - the step's `[StepExit]` ([steps and paths](steps-and-paths.md)):
  a block per table that says what it does, opens the row, sets one column per field written on that step, and saves it.
  The designer writes the file when the step has no Post-work yet, and adds the block to the Post-work it has (yours too,
  below). The next field written to the same table on that step is one more line above the block's `// bpm:fields Leave`
  line.

When it has written them, the designer **opens the first ticked step's Post-work in your editor** (the one chosen in the
toolbar's **Open file ▾**) at the field's line, and the status line says which file opened; when several steps were ticked,
it names the others. Nothing opens when nothing changed (the same steps saved again).

For a `Leave` with `StartDate` and `EndDate` (dates, required), `CheckNote` (text, may be empty) and `Outcome` (text, may be
empty), after "Start date" and "End date" are bound on Start and "Check note" on Request Check, `Saves/LeaveRecord.cs` reads:

```csharp
using App.Sdk;
using System.Runtime.CompilerServices;

namespace App.Processes.LeaveRequest
{
    /// <summary>
    /// This process's Leave row: the row whose Id is the process's Id. A step's Post-work (Steps/On&lt;Step&gt;Exit.cs)
    /// opens it, sets the fields chosen for that step and saves it - the page designer writes those lines; an action's own
    /// code opens the same row and sets what its button changes. Written by the page designer; yours to change.
    /// </summary>
    public static class LeaveRecord
    {
        /// <summary>
        /// Opens the row: as it was last saved, or a new one while this process has none. A press of a button opens it once:
        /// the action's code and the step's Post-work get the same row, so what the action sets is saved with the step's fields.
        /// </summary>
        public static Leave Open(IFlowContext context) =>
            Opened.GetValue(context.Data, _ =>
                context.Data.Set<Leave>().Find(context.InstanceId) ?? new Leave { Id = context.InstanceId });

        // The row each press of a button opened (a press has one context.Data), forgotten when the press ends.
        private static readonly ConditionalWeakTable<IProcessData, Leave> Opened = new();

        /// <summary>
        /// Saves the row and answers null. A new row is saved only with every required column filled: when one is
        /// empty, Save answers why and the step returns that answer - the person sees the sentence on the page and
        /// nothing is saved.
        /// </summary>
        public static StepResult? Save(IFlowContext context, Leave leave)
        {
            var rows = context.Data.Set<Leave>();
            if (rows.Find(leave.Id) is not null)
            {
                rows.Update(leave); // saved before: updated
                return null;
            }
            // A new row: a required column left empty (0001-01-01, an empty Guid, 0, "") is not saved.
            // Where 0 is a real value, change its line.
            if (leave.StartDate == default) return NotSaved("Start date must be filled.");
            if (leave.EndDate == default) return NotSaved("End date must be filled.");
            rows.Add(leave);
            return null;
        }

        // Why the row is not saved: the person sees this sentence on the page, and nothing is saved.
        private static StepResult NotSaved(string sentence) => StepResult.Reject(sentence);
    }
}
```

and Start's Post-work, `Steps/OnStartExit.cs` (the skeleton the Flow designer writes, with the block before its
`return`):

```csharp
using App.Sdk;

namespace App.Processes.LeaveRequest
{
    public sealed partial class LeaveRequestProcess
    {
        /// <summary>Post-work of "Start": runs when the step is left, whatever the action - after the action's own code, before the paths.</summary>
        [StepExit("00000000-0000-0000-0000-000000000002")] // the step's Id: "Start"
        public StepResult OnStartExit(StepRequest<LeaveRequestFormData> request)
        {
            // request.Form holds the fields; what you set on it is saved.
            // To stop the action, return StepResult.Reject("your sentence"): the person sees the sentence and nothing is saved.

            // Saves this step's fields to the Leave table (Saves/LeaveRecord.cs).
            var leave = LeaveRecord.Open(request.Context);
            leave.StartDate = request.Form.StartDate ?? leave.StartDate;
            leave.EndDate = request.Form.EndDate ?? leave.EndDate;
            // bpm:fields Leave
            if (LeaveRecord.Save(request.Context, leave) is StepResult notSaved) return notSaved;
            return StepResult.Continue();
        }
    }
}
```

Read the block as: open this process's Leave row, set the step's columns, save it - and when `Save` could not save it, return
its answer, so the step stops there. Request Check's Post-work, `Steps/OnRequestCheckExit.cs`, has the same block with one
line, `leave.CheckNote = request.Form.CheckNote;`.

**One row per press.** `Open` keeps the row it opened for the press of the button (`Opened`, by the call's `context.Data`:
one per press, gone with it), so an action's own code, which runs first, and the step's Post-work set the same row, and the
Post-work's `Save` saves it once, at the end - the "must be filled" checks run then, on everything the press set. The next
press, another process, a page rule or a command reads the row again; nothing of one press reaches another. Keep the
`Opened` line: without it each `Open` reads its own copy, and what an action sets on the step that first makes the row is
refused there ("Start date must be filled.") before the Post-work has set the fields.

- **When it runs:** a step's Post-work runs every way the step is left - a person's action, a timer's, "Sub-processes" done,
  the start itself (a scheduled start and a sub-process's start too), the initiator's Start reached again - after the action's
  own `[Action]` code and before the paths are decided, in the action's transaction ([actions](actions.md#what-happens-when-someone-takes-an-action)).
  Not on an administrator's cancel: that is `[Cancelled]` ([sub-processes and cancel](sub-processes-and-cancel.md)).
- **Only the chosen steps write:** a later step leaves the columns it does not write as an earlier step saved them, even when
  the form's value changed since. A step added to the flow later writes nothing until you tick it for a field.
- **A column that allows NULL** takes the field's value as it is: an empty field writes NULL (`leave.CheckNote = request.Form.CheckNote;`).
- **A NOT NULL column** keeps its stored value when the field is empty (`?? leave.StartDate`). **The step that makes the row**
  - the first whose Post-work saves it, usually Start - must give each required column a value: `Save` does not save a new row
  while one is empty ("Start date must be filled.", the column's name in words) - it is never written as 0001-01-01, 0, an
  empty Guid or "". The step returns `Save`'s answer, so the action is refused and nothing of it is kept. **What the person
  sees:** that sentence, in red above the page's buttons (in the phone app too), with the page still as they filled it. A
  yes/no column is never refused (No is a value); where 0 is a real value of a number column, change its line in `Save`.
- **A required column no field is written to yet** has a reminder above its check in `Save`, `// Days: no field is written to
  it yet - set it in the Post-work of the step that makes the row.`; it goes when a field or a ready value is written to the
  column on a step. Set such a column in that Post-work yourself (`leave.Days = ...;` above the marker).
- **A required column added to the table after `Saves/<Table>Record.cs` was written** has no check in `Save`. When a field or
  a ready value is written to it, the designer adds the check on a line of its own above `Save`'s `rows.Add(leave);` - in the
  file's own shape: `if (leave.EmployeeId == default) return NotSaved("Employee must be filled.");`, or in a record file of the
  first shape `return "Employee must be filled.";`. It adds nothing when `Save` names the column already (your own check
  counts), and when it cannot find that line safely it says so and gives you the line to add by hand.
- **Several tables** in one step's Post-work are several blocks, one after the other; each is saved or refuses on its own
  (the second one's answer is named `notSaved2`), and a refusal of the second undoes the first too (one transaction).
- **Types** fit as everywhere: a number is cast to the column's type (a Number field is `long`, an `int` column gets
  `(int?)`), a Dropdown gives its record's Id (`request.Form.LeaveType?.Id`).
- **A table with a reference to `WorkflowInstance`** gets it filled on the new row too (`Open`: `WorkflowInstanceId =
  context.InstanceId`); a table needs no such column.

### Your own Post-work

When the step already has Post-work - written by the Flow designer's ⚡ Post-work, or by hand - the designer adds the table's
block to it, just before its closing `return StepResult.Continue();`, and leaves everything else as it is (your lines, your
comments, the file's line ends). Once the block is there you may move it; the designer adds the next field above its
`// bpm:fields Leave` line wherever it is.

It changes nothing - and its message gives you the lines to add by hand - when it cannot do that safely:

- the file's code does not parse;
- the method returns before its end with anything but a refusal - `StepResult.Reject(...)`, or another block's save line
  returning `Save`'s answer - (a `return StepResult.Continue();` in an `if` would skip the block), or does not end with
  `return StepResult.Continue();` on a line of its own, or is one expression (`=> ...`);
- the step's `[StepExit]` names its Id another way (a constant): the designer finds a Post-work by `[StepExit("<step Id>")]`
  and never writes a second one for a step - two make the process unavailable.

When one step of a change is refused, no step's file is written.

### Files written before the code was made plain

The designer's first files (2026-12-01) had `public static string? Save(...)` in `Saves/<Table>Record.cs` - it answered the
sentence - and in the Post-work `if (LeaveRecord.Save(request.Context, leave) is string leaveProblem)` /
`return StepResult.Reject(leaveProblem);`. They keep working as they are: the designer reads their blocks, adds and takes out
fields' lines at their marker, and **a new block saves the way the table's record file does**, so a record file and its
blocks always compile together.

To have the plain shape, delete nothing: right click one of the table's fields → **Write to a table…** → **Write** as it is
(the same column and steps; **Write a ready value…** saved as it is does the same). In that one write the designer changes
the record file in place - `Save` answers `StepResult?`, each sentence it returns goes through `NotSaved(...)`, the
`NotSaved` line is added and the summary above `Save` is the present one; your own lines in it stay - and the table's blocks
it wrote (the comment above the open line, the plain open line, the one save line); the first ticked step's Post-work opens
in your editor. The code compiles before and after: nothing is ever left half changed.

When a line uses `LeaveRecord.Save` in a way the designer did not write - a block's save lines changed by hand, an action's
code with `is string problem` - it changes nothing at all, and its message names each such line ("file:line"): write it as
`if (LeaveRecord.Save(request.Context, leave) is StepResult notSaved) return notSaved;` (in an action's code:
`if (LeaveRecord.Save(request.Context, leave) is StepResult notSaved) return ActionResult.Reject(notSaved.Message!);`) and
write the field as it is again - the designer then changes the rest. Until then the code keeps working in the first shape.
The save line the Flow designer itself wrote into an action's code for such a record
(`... is string notSaved) return ActionResult.Reject(notSaved);`) is changed with the rest.

(The way of 2026-12-01 still works too: a record file deleted is written new by the next write and brings the blocks along -
but until that write the code does not compile, and a development machine's API cannot be built and started again in
between. Do not delete it.)

**Record files written before 2026-12-02** open the row anew on every call: an action's own code and the step's Post-work
each got a copy, so the action had to save its own - and on the step that first makes the row that save came before the
fields and was refused. They keep working as they are. The same **Write** as it is brings them to one row per press in place:
`Open` gets the `Opened` line around what it read (the line kept, one level in), the `Opened` member and its using are
added, the designer's summary above `Open` becomes the present one - your own lines stay. In the same write, each action's
code on a step whose Post-work saves the row leaves the save to it: its save line, while as the Flow designer wrote it,
becomes `// The step's Post-work (Steps/On<Step>Exit.cs) saves the Leave row after this code, with the step's fields.` (and
the skeleton's old warning line goes). A save you changed stays; it keeps working (on a later step the row is saved twice,
which is harmless; on the step that first makes the row take it out yourself). The Flow designer does the same when it
writes a new action's code on such a step. When `Open` is not one expression (`=> ...`) the designer changes nothing and
says why.

### Setting an outcome

The outcome (Accepted, Rejected; or a yes/no `IsAccepted`) depends on the action taken, not on a field. What a button does
goes in the button's code ([where code goes](actions.md#where-code-goes)) - not in the If on its path, which only decides
whether that path is followed:

- **In the action's own code:** in the Flow designer click the **⚡** in the action's tab (Reject); the designer writes
  `Saves/On<Step><Action>.cs` with the action's Id, ready to open this process's row, and opens it. You write the one line
  under the hint (`leave.Outcome = "Rejected";`, or `leave.IsAccepted = true;` on Accept):

  ```csharp
  [Action("00000000-0000-0000-0000-000000000023")] // the action's Id: "Request Check" -> "Reject"
  public ActionResult OnRequestCheckReject(ActionRequest<LeaveRequestFormData> request)
  {
      // request.Form holds the fields; what you set on it is saved.
      var leave = LeaveRecord.Open(request.Context);
      leave.Outcome = "Rejected";

      // The step's Post-work (Steps/OnRequestCheckExit.cs) saves the Leave row after this code, with the step's fields.
      // To stop the action, return ActionResult.Reject("your sentence"): the person sees the sentence and nothing is saved.
      return ActionResult.Continue();
  }
  ```

  The action's code runs **before** the step's Post-work, on the same row: Request Check's Post-work then writes the note
  and saves the row once - both are kept. It works the same on the step that first makes the row (Start's Send): the action
  sets its column on the new row and Start's Post-work saves it with the fields. On a step whose Post-work does not save the
  row, the code saves it itself instead
  (`if (LeaveRecord.Save(request.Context, leave) is StepResult notSaved) return ActionResult.Reject(notSaved.Message!);` -
  `Save` answers a step's result, so its sentence goes into `ActionResult.Reject`) - [actions](actions.md#the-method).
- **Also possible, in the step's Post-work by the action taken:** `request.Context.ActionId` is the action that leaves the
  step (null when an automatic path does), compared with the action's Id (from the `[Action]` line the designer wrote, or
  the design: [worked example](example-leave-request.md#where-each-id-comes-from)). Above the block's marker:
  `leave.Outcome = request.Context.ActionId == RejectActionId ? "Rejected" : "Accepted";`. The action's own code needs no Id
  of yours, and it is where the next developer looks.

### Where you see it

- The field's **Settings** panel says "Written to Leave.StartDate on Start"; so does its hover in **Fields on this form**.
- The table's row under **Tables → This process** says how many fields and ready values write to it; its hover names them.
- Right click the field → **Go to code…** lists each line that writes it ("Write · LeaveRequest/Steps/OnStartExit.cs:17").

The binding **is** the code: the designer reads it from the steps' Post-work as the files are now - the lines between a
block's `var leave = LeaveRecord.Open(...)` and its `// bpm:fields Leave`, a field's (`request.Form.<Field>`) or a ready
value's (`request.Context.Initiator.Id`, `request.Context.UtcNow`). A line you change by hand is yours; the designer no
longer counts it as a binding.

### Adding or taking off a step

Right click the field → **Write to a table…**: the steps ticked are those whose Post-work writes it now. Tick a step and its
Post-work gets the line (an action's code of that step that saved the row itself, as the designer wrote it, now leaves the
save to the Post-work); untick one and the line goes - while it is as the designer wrote it; a block left with no line goes
whole, so the step no longer makes or saves the row - unless an action's code of the step opens the row: then the block
stays, saving what the action sets. A line of it you changed stays, and the designer names it with its file and line; take
it out yourself. Untick every step to stop writing the field to that column.

### Deleting a bound field

When a field is deleted, the designer takes out the lines it wrote for it - in the steps' Post-work and in `Saves/` - while
they are still as it wrote them. A line you changed stays, and the designer lists it with its file and line ("The code
still uses "Start date": LeaveRequest/Steps/OnStartExit.cs:17"); change it, or the code does not compile. What else a delete
takes and names: [deleting a field](form-and-fields.md#deleting-a-field).

## A grid's rows

A grid is many rows from one form: a leave request with a line per day off, an order with a line per item. **Each grid row can
be a row of one of this process's tables** - the table row's `Id` **is** the grid row's Id ([a grid row's
Id](form-and-fields.md#a-grid-rows-id)), so a row changed on a later step updates the same table row, a row added adds one,
and a row taken out of the grid is taken out of the table. No column has to hold the grid row; the table only has to say
**whose rows these are**: a Reference to `WorkflowInstance` (right-click the table → **Edit table…** → a column of type
Reference pointing to WorkflowInstance; the dialog says so when the table has none).

Page designer: right click the grid (or its **Settings**) → **Write to a table…** → the table (one of this process's own), and
for each column of the grid the table column it goes into - only the columns that can hold it are offered, by the same rules
as a field's (a Dropdown column only into a column that points to the table it picks from), never the column that says whose
rows they are; "(not written)" leaves a column out - and **the steps** whose Post-work writes the rows. Ticked at first: the
steps where the grid is typed (Editable or Required there).

The designer writes, in your process folder:

- **`Saves/<Table>Rows.cs`, once per table** - the shared part: `Open`, `Save` and `RemoveGone`.
- **Each ticked step's Post-work, `Steps/On<Step>Exit.cs`** - the grid's loop, and `[RowId]` on the grid's row class.

For a grid **Leaves** (Day, Hours) written to a `LeaveDay` table (`Day` a required date, `Hours` a number that may be empty,
`RequestId` a Reference to `WorkflowInstance`), `Saves/LeaveDayRows.cs` reads:

```csharp
using App.Sdk;
using System.Runtime.CompilerServices;

namespace App.Processes.LeaveRequest
{
    /// <summary>
    /// This process's LeaveDay rows: one per row of the grid "Leaves" (request.Form.Leaves) - a row's Id is its grid row's Id (RowId). A
    /// step's Post-work (Steps/On&lt;Step&gt;Exit.cs) opens each grid row's row, sets the columns chosen for that step and saves it,
    /// then takes out the rows whose grid row is gone - the page designer writes those lines; an action's own code opens the same
    /// rows and sets what its button changes. Written by the page designer; yours to change.
    /// </summary>
    public static class LeaveDayRows
    {
        /// <summary>
        /// Opens the row of a grid row: as it was last saved, or a new one while it has none. A press of a button reads this
        /// process's rows once: the action's code and the step's Post-work get the same rows, so what the action sets is saved
        /// with the step's columns.
        /// </summary>
        public static LeaveDay Open(IFlowContext context, Guid rowId)
        {
            var rows = Read(context);
            if (!rows.TryGetValue(rowId, out var leaveDay))
                rows[rowId] = leaveDay = new LeaveDay { Id = rowId, RequestId = context.InstanceId };
            return leaveDay;
        }

        /// <summary>
        /// Saves the row and answers null. A new row is saved only with every required column filled: when one is empty,
        /// Save answers why, with the grid row's number, and the step returns that answer - the person sees the sentence on
        /// the page and nothing is saved.
        /// </summary>
        public static StepResult? Save(IFlowContext context, LeaveDay leaveDay, int number)
        {
            var rows = context.Data.Set<LeaveDay>();
            if (rows.Find(leaveDay.Id) is not null)
            {
                rows.Update(leaveDay); // saved before: updated
                return null;
            }
            // A new row: a required column left empty (0001-01-01, an empty Guid, 0, "") is not saved.
            // Where 0 is a real value, change its line.
            if (leaveDay.Day == default) return NotSaved(number, "Day must be filled.");
            rows.Add(leaveDay);
            return null;
        }

        /// <summary>
        /// Takes out this process's rows whose grid row was taken out of "Leaves" (deleted from the table); rowIds: the
        /// Ids of the grid's rows now. To keep them, change the lines below - or take this call out of the step's Post-work.
        /// </summary>
        public static void RemoveGone(IFlowContext context, IEnumerable<Guid>? rowIds)
        {
            var kept = (rowIds ?? []).ToHashSet();
            var rows = Read(context);
            foreach (var gone in rows.Values.Where(r => !kept.Contains(r.Id)).ToList())
            {
                context.Data.Set<LeaveDay>().Remove(gone.Id); // deleted from the table - refused while another row points to it
                rows.Remove(gone.Id);
            }
        }

        // This process's rows each press of a button read (a press has one context.Data), forgotten when the press ends.
        private static readonly ConditionalWeakTable<IProcessData, Dictionary<Guid, LeaveDay>> Opened = new();

        private static Dictionary<Guid, LeaveDay> Read(IFlowContext context) =>
            Opened.GetValue(context.Data, _ => context.Data.Query<LeaveDay>()
                .Where(r => r.RequestId == context.InstanceId)
                .ToDictionary(r => r.Id));

        // Why the row is not saved: the person sees this sentence on the page, and nothing is saved.
        private static StepResult NotSaved(int number, string sentence) => StepResult.Reject($"Leaves, row {number}: {sentence}");
    }
}
```

and Start's Post-work gets, before its closing `return`:

```csharp
            // Saves each row of "Leaves" to the LeaveDay table and takes out the rows taken out of it (Saves/LeaveDayRows.cs).
            var number = 0;
            foreach (var row in request.Form.Leaves ?? [])
            {
                number++;
                var leaveDay = LeaveDayRows.Open(request.Context, row.RowId);
                leaveDay.Day = row.Day ?? leaveDay.Day;
                leaveDay.Hours = (int?)row.Hours;
                // bpm:fields LeaveDay
                if (LeaveDayRows.Save(request.Context, leaveDay, number) is StepResult notSaved) return notSaved;
            }
            LeaveDayRows.RemoveGone(request.Context, request.Form.Leaves?.Select(row => row.RowId));
```

Read it as: for each row of the grid, open its LeaveDay row, set the columns, save it - and when a new row cannot be saved,
return the answer, so the step stops there; then take out the rows taken out of the grid. The lines per column are a field's
lines ([the code the designer writes](#the-code-the-designer-writes)) read from the grid row (`row.Day`) instead of the form.

- **When it writes:** as a field's - in the Post-work of the steps ticked, after the action's own code, in the action's
  transaction. Adding or taking out a row on the page writes nothing until an action is taken. Everything of one press is one
  transaction: a refusal of row 3 keeps nothing of rows 1 and 2.
- **What the person sees** when a new row misses a required column: "Leaves, row 2: Day must be filled." (the grid's label and
  the row's number), in red above the page's buttons, the page as they filled it.
- **A row taken out of the grid** is taken out of the table: `RemoveGone` deletes this process's rows whose grid row is gone. A
  table with a yes/no `IsDeleted` column gets `IsDeleted = true` instead (the row stays, marked; the designer writes those two
  lines). Change the lines in `RemoveGone` to do something else, or take the `RemoveGone` call out of a step's Post-work to keep
  every row there. A row another table points to is not deleted: the data layer refuses it, the action fails and nothing is
  saved (the log names the table that points to it) - give such a table an `IsDeleted` column, so its rows are marked instead.
- **Only this process's rows:** `Open` and `RemoveGone` read the rows whose `RequestId` is this process; another process's rows
  are never opened or taken out, whatever the page sends (an Id this grid never had gets a new one).
- **One set of rows per press:** as `<Table>Record.Open` shares its row, `Open` reads this process's rows once per press and
  gives the action's code and the step's Post-work the same objects; the next press reads them again.
- **A step ticked later** gets the loop with the columns written; a step unticked loses its loop; a column set to "(not
  written)" loses its line - each while it is as the designer wrote it. A required column written later gets its check in
  `Save` (`if (leaveDay.X == default) return NotSaved(number, "X must be filled.");`), and a reminder stands above the check of
  a required column no grid column is written to yet - set it in the loop yourself (`leaveDay.EmployeeId =
  request.Context.Initiator.Id;` above the marker): ready values are not offered for a grid's rows.
- **Where you see it:** the grid's Settings and hover say "Written to LeaveDay, a row each, on Start"; each column's, its table
  column; the table's row in the Tables list names the grid; a column's **Go to code…** lists its lines.
- **Deleting** a column takes its line out of every loop (the loop goes with its last line); deleting the grid takes its loops.
  **Edit table…** renaming or changing a column follows into the loop's line and `Save`'s check, as for this process's row.
- **One table, one kind of rows:** a table that takes a grid's rows takes no other row of this process (no field's "This
  process's row", no new row on one action, no record chosen in a Dropdown - `RemoveGone` would take them out), and one grid's
  rows only; a table holding this process's one row, or the record chosen in a Dropdown, takes no grid's. The designer refuses
  each in a sentence.

### Setting something on every row

What a button does on every row goes in the button's code, as an outcome does. With a grid written to a table, the Flow
designer's **⚡** on an action comes ready to set something on every grid row's table row:

```csharp
        [Action("00000000-0000-0000-0000-000000000023")] // the action's Id: "Request Check" -> "Accept"
        public ActionResult OnRequestCheckAccept(ActionRequest<LeaveRequestFormData> request)
        {
            // request.Form holds the fields; what you set on it is saved.
            foreach (var row in request.Form.Leaves ?? [])
            {
                var leaveDay = LeaveDayRows.Open(request.Context, row.RowId);
                // e.g. leaveDay.IsAccepted = true;
            }

            // The step's Post-work (Steps/OnRequestCheckExit.cs) saves the LeaveDay rows after this code, with the step's columns.
            // To stop the action, return ActionResult.Reject("your sentence"): the person sees the sentence and nothing is saved.
            return ActionResult.Continue();
        }
```

Write the line under the hint (`leaveDay.IsAccepted = true;`). **An action's code never saves a grid's rows: the step's
Post-work does**, after it, with the step's columns - so the "must be filled" checks run once, on everything the press set,
and a row the action adds is saved with the others. When the step's Post-work has no loop for the table yet, the designer
gives it one (with no column) as it writes the action's code. While an action of the step opens the rows, unticking the step
in the grid's dialog leaves its loop (it saves what the action sets). A row your code adds to `request.Form.Leaves` gets its Id
before the Post-work runs; to set something on one row only, test it in the loop (`if (row.Hours > 8) ...`).

## The record chosen in a Dropdown

Some processes change **one record of a list** - a leave type, a warehouse - instead of keeping a row of their own (owner's
decision 2026-12-05: a change to a row is a process, so who changed what is on record). The form has a **Dropdown** of the
table - the record being changed - and its fields; each field is written to **the record chosen in the Dropdown**: a record
chosen is updated, none chosen adds a new one. The table is one of this process's, [another process's](data-tables.md#using-another-processs-table)
or a [shared module's](data-tables.md#shared-data-modules).

Page designer: right click the field → **Write to a table…** → the table, the column, **Row: The record chosen in "Leave
type" - a new one when none is chosen**, and the steps (the same choice is in the Add and Dropdown dialogs' "Write to a
table"). It is offered for each Dropdown of the form that picks from the table; another process's or a shared table is offered
only so. Give the
Dropdown fills for the columns the form changes, so choosing a record shows its values (an empty field writes an empty value
into a column that allows NULL, and keeps the stored one in a NOT NULL column). To take a record out of use, write a Checkbox to
the table's yes/no `IsDeleted` column like any field.

The designer writes `Saves/<Table>Record.cs` in its "opened record" shape - for another process's or a shared table it names
the class by its full name (`global::App.Processes.LeaveRequest.LeaveType`):

```csharp
        /// <summary>
        /// Opens the record chosen (chosen: the Dropdown's value) as it was last saved, or a new one when none is chosen. A
        /// press of a button opens it once: the action's code and the step's Post-work get the same record.
        /// </summary>
        public static LeaveType Open(IFlowContext context, Reference? chosen) =>
            Opened.GetValue(context.Data, _ => chosen is null
                ? new LeaveType { Id = Guid.NewGuid() } // none chosen: a new record
                : context.Data.Set<LeaveType>().Find(chosen.Id) ?? new LeaveType()); // not in the table: no Id, Save refuses it

        public static StepResult? Save(IFlowContext context, LeaveType leaveType)
        {
            if (leaveType.Id == Guid.Empty)
                return NotSaved("The leave type chosen is not there any more: choose another one.");
            ... // then as this process's row: updated, or a new row after its required columns' checks
        }
```

and each ticked step's Post-work gets the block, the record named after it is saved:

```csharp
            // Saves this step's fields to the LeaveType table (Saves/LeaveTypeRecord.cs).
            var leaveType = LeaveTypeRecord.Open(request.Context, request.Form.LeaveType);
            leaveType.Name = request.Form.Name ?? leaveType.Name;
            leaveType.IsDeleted = request.Form.Removed ?? leaveType.IsDeleted;
            // bpm:fields LeaveType
            if (LeaveTypeRecord.Save(request.Context, leaveType) is StepResult notSaved) return notSaved;
            request.Form.LeaveType = new Reference(leaveType.Id, leaveType.Name); // the Dropdown names the record saved (a new one too)
```

- **A new record is named on the page:** after it is saved the Dropdown is set to it, so the finished process's page shows the
  record it made, and a later step's Post-work opens the same one.
- **An Id that is not a record** (taken out since, or one a page never offered) is refused - "The leave type chosen is not
  there any more: choose another one." - and nothing is written; no row is ever made or changed by it.
- **One record per press,** as this process's row: the action's own code and the step's Post-work get the same record.
- **The Dropdown offers every record:** when the first field is written to the record it chooses, the designer writes its
  choices again - while they are as it wrote them - so the records removed from use are offered too, after the others and
  marked "Removed from use", and it has no read-only value (its first record would stand on a finished "new record" page).
  Choices you changed are not written again: the designer names the lines to change (the `[FieldDefault]` method, the
  `.Where(r => !r.IsDeleted)` line) and writes nothing.
- **One table, one kind of rows:** a table that takes the record chosen in a Dropdown takes no "this process's row" and no
  grid's rows of this process, and one Dropdown's record only.

## A new row on one action

When an action should **add a row each time** (a log line, a movement), choose **A new row** in the "Write to a table"
block of the Add or Dropdown dialog, and the action that writes it. The designer writes `Saves/Save<Table>On<Action>.cs`,
one `[Action]` method of the same name; the next field written to the same table on the same action is one more line above
`// bpm:fields`.

- `Set<Table>().Add(new Table { ... })`. When the table has a reference to `WorkflowInstance`, the row is linked to this run:
  `WorkflowInstanceId = request.Context.InstanceId`. A required column that no field fills yet gets a reminder comment,
  `// Column = ...,  (required)`; delete it once the column has its line.
- One line per field: `Note = request.Form.Note,` (allows NULL), `Days = request.Form.DayCount ?? default,` (NOT NULL),
  `LeaveTypeId = request.Form.LeaveType?.Id ?? default,` (a Dropdown).

Processes made before 2026-12-01 may also have `Saves/Update<Table>OfProcessOn<Action>.cs` (this process's row on one action,
found by the table's reference to `WorkflowInstance`): it keeps working as it is; the designer no longer offers it - "This
process's row" is the row whose Id is the process's.

## After that, the code is yours

The designer never rewrites a `Saves/` file or a Post-work; it only adds lines above a `// bpm:fields` line (a block's in a
step's Post-work, `// bpm:fields <Table>`), adds a table's block to a step's Post-work, adds a required column's check to a
record file's `Save` that has none, and takes a field's or a ready value's lines out while they are as it wrote them (and,
when you write a field as it is, brings a record file of an earlier shape and the lines it wrote for it to the present shape -
above; and turns an action's save line it wrote into the line saying the step's Post-work saves the row, once that Post-work
does).
Change the files as the process needs: write a second table, refuse with `StepResult.Reject` or `ActionResult.Reject`,
write only in some cases. You can also write such code by hand, without the designer - the same
`<Table>Record.Open` / `Save` from any step's or action's code.

## Good to know

- Writes join the action's transaction: when the action is refused or fails, nothing written stays.
- Write on the step that makes the data true: the leave on the step that sends it, the decision on the step that decides it
  (its Post-work, or the action's own code on **Accept** or **Reject**).
- "Write to a table" writes into this process's own tables, and into another process's or a shared table the record chosen in
  a Dropdown ([above](#the-record-chosen-in-a-dropdown)). Any other write to such a table is your code (`Context.Data.Set<T>()`);
  the product's own tables are never written by process code.
- A grid's rows are written as [a grid's rows](#a-grids-rows); files are not written by the designer: write them in your code.
