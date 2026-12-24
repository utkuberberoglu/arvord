# Worked example: a leave request

A person asks for leave; their manager accepts or rejects it. The leave is kept in a business table with its outcome, so a
report can read it. This page builds it on a development machine, the way you would: first in the designers, then in code.

What the process does:

- **Start** - the initiator chooses a leave type and two dates; the day count is worked out; **Send**.
- **Request Check** - the initiator's manager reads it, may write a note, and chooses **Accept** or **Reject**.
- The process keeps one `Leave` row - its Id is the process's Id. Each step writes its own part of it in its Post-work: Start
  the leave the initiator sends, Request Check the manager's note; **Accept** and **Reject** write the outcome into it.

Every GUID below (`00000000-0000-0000-0000-...`) is a placeholder; the [last section](#where-each-id-comes-from) says where
each real one comes from.

**The finished process** comes with a first install, to read or to run: its code is `BackEnd/App.Processes/LeaveRequest/`,
its design `db/sample-leave-request.sql` (run it once, then restart the API). It goes a little further than this page: a
Result step brings the decision back to the initiator, and its page has a look of its own - `page.css`, a calendar drawn
by `page.js`, and a component for the manager's note. If you build the one below beside it, give yours another name.

## 1. Create the process

**Design → New process**, name "Leave Request", kind **Process**. It opens in the Flow designer with a Start step. Who may
start it is the Start step's list (click Start; a new process starts with Everyone).

The first time a designer writes code for the process, it makes the folder `BackEnd/App.Processes/LeaveRequest/` with the
process class `LeaveRequestProcess.cs` and the form class `LeaveRequestFormData.cs` (shown at the end of step 4).

## 2. The flow

In the Flow designer:

1. Right click **Start** → add the action **Send**.
2. Right click **Send** → add the step it leads to: a Task step **Request Check**.
3. Click Request Check → **Assigned to**: the initiator's manager.
4. Right click Request Check → add the actions **Accept** and **Reject**.

Accept and Reject get **no path**. An action without a path ends its branch, and a process with no open task is Completed -
so whichever is chosen, the process ends Completed. "Completed" does not say accepted or rejected; that is step 6.

## 3. The tables

Page designer → **Data panel → Tables → + New table**.

`LeaveType`: one column `Name` - Text, length 100, required. The designer writes `Models/LeaveType.cs`.

`Leave`, its columns in this order:

| Column | Type | Points to | Length | Required |
| --- | --- | --- | --- | --- |
| LeaveTypeId | Reference | LeaveType | | yes |
| StartDate | Date | | | yes |
| EndDate | Date | | | yes |
| Days | Decimal | | | yes |
| CheckNote | Text | | 500 | |
| Outcome | Text | | 20 | |

`Leave` has no column for its process: the row's `Id` is the process's Id (step 4), so the process finds its row by
`Find(request.Context.InstanceId)` and a report joins it to the run by `Id`.

As soon as the files are saved they compile, and the API makes `process.LeaveRequest_LeaveType` and
`process.LeaveRequest_Leave`. Then add the two navigations by hand (the dialog writes only columns), so code can go from a
leave to its type and back. The two classes, as they are now:

```csharp
using App.Sdk;

namespace App.Processes.LeaveRequest
{
    /// <summary>
    /// The table process.LeaveRequest_LeaveType, made from this class: add a property and the table gets the column.
    /// A column may be empty when its type has "?" (int?, string?). Other settings: [MaxLength], [Precision],
    /// [Index], [Unique], [Required], and [References(typeof(...))] on a Guid ...Id column.
    /// To rename, change or remove a column, use Edit table (Data panel → right-click the table): it changes this class
    /// and writes the migration that changes the table on every database.
    /// </summary>
    [DataModel("00000000-0000-0000-0000-000000000031")]
    public sealed class LeaveType
    {
        public Guid Id { get; set; }
        [MaxLength(100)] public string Name { get; set; } = "";

        /// <summary>Added by hand: the leaves of this type (a list, never a column).</summary>
        public List<Leave> Leaves { get; set; } = [];
    }
}
```

```csharp
using App.Sdk;

namespace App.Processes.LeaveRequest
{
    /// <summary>
    /// The table process.LeaveRequest_Leave, made from this class: add a property and the table gets the column.
    /// A column may be empty when its type has "?" (int?, string?). Other settings: [MaxLength], [Precision],
    /// [Index], [Unique], [Required], and [References(typeof(...))] on a Guid ...Id column.
    /// To rename, change or remove a column, use Edit table (Data panel → right-click the table): it changes this class
    /// and writes the migration that changes the table on every database.
    /// </summary>
    [DataModel("00000000-0000-0000-0000-000000000032")]
    public sealed class Leave
    {
        public Guid Id { get; set; }
        [References(typeof(LeaveType))] public Guid LeaveTypeId { get; set; }
        public DateTime StartDate { get; set; }
        public DateTime EndDate { get; set; }
        public decimal Days { get; set; }
        [MaxLength(500)] public string? CheckNote { get; set; }
        [MaxLength(20)] public string? Outcome { get; set; }

        /// <summary>Added by hand: the leave's type (a navigation, never a column; LeaveTypeId holds its Id).</summary>
        public LeaveType LeaveType { get; set; } = null!;
    }
}
```

`Outcome` stays empty until the manager decides. Leave types need rows before anyone can choose one. One way to give them
their first rows: a migration file of your own - add `Migrations/0001_LeaveTypes.sql` to the process's folder
([migration files](data-tables.md#migration-files)) - in SQL both databases run, with fixed Ids:

```sql
INSERT INTO "process"."LeaveRequest_LeaveType" ("Id", "Name") VALUES ('00000000-0000-0000-0000-000000000051', 'Annual');
INSERT INTO "process"."LeaveRequest_LeaveType" ("Id", "Name") VALUES ('00000000-0000-0000-0000-000000000052', 'Sick');
```

It runs once, at the next compile.

## 4. The fields

Page designer, **All steps**. Each field below is added with **Write to a table** → **This process's row - on the steps
ticked**, so the designer also writes the code that saves it into the process's `Leave` row, in the Post-work of the steps
ticked ([writing to a table](writing-to-a-table.md#this-processs-row)). What a step saves is decided in that step's
Post-work: the leave is given by the initiator on Start and needs no later update, so its four fields are written on Start
only; the note is the manager's, written on Request Check only.

1. Drop **Dropdown** on the page. Records from: **This process → LeaveType**; Field label "Leave type"; Shown by `Name`.
   Tick **Write to a table**: `Leave` · `LeaveTypeId`, on **Start** (ticked already: a new field is typed on Start).
2. Drop **Date**: label "Start date", **Write to a table**: `Leave` · `StartDate`, on Start.
3. **Date** "End date" → `Leave` · `EndDate`, on Start.
4. **Decimal** "Day count" → `Leave` · `Days`, on Start.
5. **Text box** "Check note" → `Leave` · `CheckNote`: untick Start, tick **Request Check**.

A field already on the form is bound the same way: right click it → **Write to a table…** (the steps where it is typed are
ticked at first). There, too, a step is added or taken off later.

Then the modes (right click a field): Leave type, Start date and End date **Required** on Start; Check note hidden on Start
and **Editable** on Request Check. The other fields are read-only on Request Check already (a new field is Editable on Start
and Read-only on Task steps).

The Dropdown wrote `Fields/LeaveType.cs`: the field's choices, and a read-only value for a step where it is read-only and
still empty. Leave type is required on Start, so that second method never finds it empty here. `LeaveType` has no
`IsDeleted` column, so every row is a choice (a table with one, like the product's `User`, gets `.Where(r => !r.IsDeleted)`
too). Its choices read `LeaveType`, so the Dropdown is written only into a column that points to it - `LeaveTypeId`.

To keep who asked for the leave, who decided it and when it was sent: add `[References(typeof(App.Sdk.Tables.User))] public
Guid EmployeeId`, `[References(typeof(App.Sdk.Tables.User))] public Guid? ApproverId` and `public DateTime SentAt` to `Leave`
(right click the table → **Edit table…**, **+ Add column**). Then:

- Drop **👤 Started by** on the page and tick **Write to a table**: `Leave` · `EmployeeId`, on Start (ticked already). The page
  shows who asked on every step; Start's block gets `leave.EmployeeId = request.Form.StartedBy?.Id ?? leave.EmployeeId;`.
- Drop **👤 Acting person**, label "Approved by", **Write to a table**: `Leave` · `ApproverId`, tick **Request Check**. Request
  Check's block gets `leave.ApproverId = request.Form.ApprovedBy?.Id;` - the manager who took Accept or Reject. Hide it on
  Start (right click → Hidden, on Start): there it would show the person sending.
- Right click `Leave` → **Write a ready value…**: `SentAt` gets **now** on Start (`leave.SentAt = request.Context.UtcNow;`).

`Save` gets the required columns' checks ([the person pieces](choices-and-values.md#who-started-and-who-acts-the-person-pieces),
[ready values](writing-to-a-table.md#ready-values-a-value-without-a-field)). Who asked can be a ready value instead -
`leave.EmployeeId = request.Context.Initiator.Id;`, no field - when the page need not show them. The listings below are
without these three.

```csharp
using App.Sdk;
using App.Sdk.Tables;

namespace App.Processes.LeaveRequest
{
    public sealed partial class LeaveRequestProcess
    {
        /// <summary>
        /// The choices of "Leave type": LeaveType rows, searched as the person types.
        /// Written by the page designer; yours to change.
        /// </summary>
        [Lookup("00000000-0000-0000-0000-000000000011")] // the field's Id: "Leave type"
        public IEnumerable<LookupItem<LeaveRequestFormData>> LeaveTypeChoices(LookupRequest<LeaveRequestFormData> request)
        {
            var typed = request.Query;
            return request.Context.Data.Query<LeaveType>()
                .Where(r => r.Name.Contains(typed))
                .OrderBy(r => r.Name)
                .Take(50) // the first 50 that match what is typed
                .Select(r => new { r.Id, r.Name })
                .ToList()
                .Select(r => new LookupItem<LeaveRequestFormData>(new Reference(r.Id, r.Name), r.Name));
        }

        /// <summary>
        /// "Leave type" where it is read-only and still empty: the first LeaveType row.
        /// Written by the page designer; yours to change.
        /// </summary>
        [FieldDefault("00000000-0000-0000-0000-000000000011")] // the field's Id: "Leave type"
        public Reference? LeaveTypeValue(PageRequest<LeaveRequestFormData> request)
        {
            var row = request.Context.Data.Query<LeaveType>()
                .OrderBy(r => r.Name) // to take another row, add a .Where(r => ...)
                .Select(r => new { r.Id, r.Name })
                .FirstOrDefault();
            return row is null ? null : new Reference(row.Id, row.Name);
        }
    }
}
```

The first field written to `Leave` made `Saves/LeaveRecord.cs`, the shared part - open this process's row, save it - and
Start's Post-work, `Steps/OnStartExit.cs`, with Leave's block, and opened that Post-work in the editor at the field's line;
each of the next three added its line above the block's `// bpm:fields Leave`. Check note made Request Check's Post-work,
`Steps/OnRequestCheckExit.cs`. After the five fields:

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
            if (leave.LeaveTypeId == default) return NotSaved("Leave type must be filled.");
            if (leave.StartDate == default) return NotSaved("Start date must be filled.");
            if (leave.EndDate == default) return NotSaved("End date must be filled.");
            if (leave.Days == default) return NotSaved("Days must be filled.");
            rows.Add(leave);
            return null;
        }

        // Why the row is not saved: the person sees this sentence on the page, and nothing is saved.
        private static StepResult NotSaved(string sentence) => StepResult.Reject(sentence);
    }
}
```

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
            leave.LeaveTypeId = request.Form.LeaveType?.Id ?? leave.LeaveTypeId;
            leave.StartDate = request.Form.StartDate ?? leave.StartDate;
            leave.EndDate = request.Form.EndDate ?? leave.EndDate;
            leave.Days = request.Form.DayCount ?? leave.Days;
            // bpm:fields Leave
            if (LeaveRecord.Save(request.Context, leave) is StepResult notSaved) return notSaved;
            return StepResult.Continue();
        }
    }
}
```

```csharp
using App.Sdk;

namespace App.Processes.LeaveRequest
{
    public sealed partial class LeaveRequestProcess
    {
        /// <summary>Post-work of "Request Check": runs when the step is left, whatever the action - after the action's own code, before the paths.</summary>
        [StepExit("00000000-0000-0000-0000-000000000003")] // the step's Id: "Request Check"
        public StepResult OnRequestCheckExit(StepRequest<LeaveRequestFormData> request)
        {
            // request.Form holds the fields; what you set on it is saved.
            // To stop the action, return StepResult.Reject("your sentence"): the person sees the sentence and nothing is saved.

            // Saves this step's fields to the Leave table (Saves/LeaveRecord.cs).
            var leave = LeaveRecord.Open(request.Context);
            leave.CheckNote = request.Form.CheckNote;
            // bpm:fields Leave
            if (LeaveRecord.Save(request.Context, leave) is StepResult notSaved) return notSaved;
            return StepResult.Continue();
        }
    }
}
```

The row's Id is this run's Id. **Send** leaves Start, so Start's Post-work makes the row: its four required columns must be
filled, or `Save` answers why ("Start date must be filled.") and the block returns that answer - the initiator sees the
sentence above Send and nothing of Send is kept. **Accept** or **Reject** leaves Request
Check: its Post-work opens the row Start saved, writes only the note and saves it - the dates stay as the initiator gave them,
whatever the form holds now. So does a timer's action on Request Check, if you give it one. Check note allows NULL and
takes the field as it is.

The form class now holds the five fields in the designer's block:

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

        /// <summary>"Day count" (Decimal).</summary>
        [Field("00000000-0000-0000-0000-000000000014")]
        public decimal? DayCount { get; set; }

        /// <summary>"Check note" (Text).</summary>
        [Field("00000000-0000-0000-0000-000000000015")]
        public string? CheckNote { get; set; }
        // bpm:form-fields end
    }
}
```

## 5. The rules

The day count is worked out from the two dates, and two checks refuse wrong values. Neither is generated: you write them.
First the Ids the rules compare with, as constants in the process class. The designer wrote the class with an empty body;
take each Id from a file the designer wrote, or read it from the design ([below](#where-each-id-comes-from)):

```csharp
using App.Sdk;

namespace App.Processes.LeaveRequest
{
    /// <summary>The code of the "Leave Request" process; the other files in this folder add to this class.</summary>
    [Process("00000000-0000-0000-0000-000000000001")]
    public sealed partial class LeaveRequestProcess : ProcessDefinition<LeaveRequestFormData>
    {
        // Your own constants: the Ids the rules compare with (TemplateWorkflowSteps.Id, TemplateWorkflowStepActions.Id).
        public const string RequestCheckStep = "00000000-0000-0000-0000-000000000003";
        public const string RejectAction = "00000000-0000-0000-0000-000000000023";

        public static readonly Guid RequestCheckStepId = Guid.Parse(RequestCheckStep);
        public static readonly Guid RejectActionId = Guid.Parse(RejectAction);
    }
}
```

Then the rules, in a file of your own (`Rules.cs` in the process folder; where it goes is your choice):

```csharp
using App.Sdk;

namespace App.Processes.LeaveRequest
{
    public sealed partial class LeaveRequestProcess
    {
        /// <summary>Day count is worked out from the two dates, both days counted; nobody types it.</summary>
        [FieldStates]
        public void States(PageRequest<LeaveRequestFormData> request)
        {
            request.Computed(f => f.DayCount);
            var form = request.Form;
            form.DayCount = form.StartDate is { } start && form.EndDate is { } end && end >= start
                ? (decimal)(end - start).TotalDays + 1
                : null;
        }

        /// <summary>The end is not before the start; a rejection says why.</summary>
        [Validate]
        public void Check(ValidationRequest<LeaveRequestFormData> request)
        {
            var form = request.Form;
            if (form.StartDate is { } start && form.EndDate is { } end && end < start)
                request.Error(f => f.EndDate, "It is before the start date.");
            if (request.Context.ActionId == RejectActionId && string.IsNullOrWhiteSpace(form.CheckNote))
                request.Error(f => f.CheckNote, "Write why the leave is rejected.");
        }
    }
}
```

`Computed` makes Day count read-only and the code's: the page shows the value while the dates are typed, and on Send the
server works it out again, so what is saved is the server's value. That is the value Start's Post-work writes into
`Leave.Days`. The count is of calendar days; for working days see [current limits](limits.md).

## 6. The outcome

The process ends Completed whether the leave was accepted or rejected. The outcome a report needs is a column the process
writes: `Leave.Outcome`. It depends on the action, not on a field, so no "Write to a table" sets it: write it in the code of
the actions that decide it - what a button does goes in the button's code ([where code goes](actions.md#where-code-goes)).
Not in the **If** next to Accept's tab: that is the path's condition, which only decides whether the path is followed (and
Accept has no path here).

In the Flow designer click the **⚡** at the right end of **Accept**'s tab: the designer writes
`Saves/OnRequestCheckAccept.cs` with the action's Id, ready to open this process's Leave row (`Saves/LeaveRecord.cs` is there
since step 4) - Request Check's Post-work saves it - and opens it. Write the one line under the hint:

```csharp
using App.Sdk;

namespace App.Processes.LeaveRequest
{
    public sealed partial class LeaveRequestProcess
    {
        /// <summary>Runs when "Accept" is taken on "Request Check", before the step's Post-work.</summary>
        [Action("00000000-0000-0000-0000-000000000022")] // the action's Id: "Request Check" -> "Accept"
        public ActionResult OnRequestCheckAccept(ActionRequest<LeaveRequestFormData> request)
        {
            // request.Form holds the fields; what you set on it is saved.
            var leave = LeaveRecord.Open(request.Context);
            leave.Outcome = "Accepted";

            // The step's Post-work (Steps/OnRequestCheckExit.cs) saves the Leave row after this code, with the step's fields.
            // To stop the action, return ActionResult.Reject("your sentence"): the person sees the sentence and nothing is saved.
            return ActionResult.Continue();
        }
    }
}
```

The hint the designer leaves there names a yes/no column when the table has one: with `public bool? IsAccepted { get; set; }`
in `Leave` it says `// e.g. leave.IsAccepted = true;`, and that is the whole line to write on Accept (`= false` on Reject).
Here `Leave` has none, so it says `// Set its columns here.`

**Reject** the same way (`Saves/OnRequestCheckReject.cs`, `leave.Outcome = "Rejected";`). The action's Id is in the
`[Action]` line the designer wrote.

The action's code runs **before** Request Check's Post-work, on the same row - one press of a button opens it once: the
Post-work then writes the note and saves the row - both are kept, in one save. An action of Start works the same way: its
code sets a column of the row Start's Post-work then makes, and that Post-work saves it with the dates (a required column
still empty after both is what `Save` refuses).

All of it runs in the action's transaction: if the action is refused (by `[Validate]`, for example), the row is not changed.

## 7. The page

The Page designer writes `Pages/Default/page.html` (and `page.css`) when you save the page. A list of the initiator's earlier
leaves helps the manager decide: a read-only command, so the manager - who can act on Request Check - and the initiator
can both run it.

```csharp
using App.Sdk;
using App.Sdk.Tables;
using System.Globalization;

namespace App.Processes.LeaveRequest
{
    public sealed partial class LeaveRequestProcess
    {
        /// <summary>page.command("myLeaves"): the initiator's leaves, newest first, with their outcome.</summary>
        [Command("myLeaves", ReadOnly = true)]
        public object MyLeaves(CommandRequest<LeaveRequestFormData> request)
        {
            var person = request.Context.Initiator.Id;
            var rows = (from l in request.Context.Data.Query<Leave>()
                        join i in request.Context.Query<WorkflowInstance>() on l.Id equals i.Id
                        where i.InitiatorUserId == person
                        orderby l.StartDate descending
                        select new { l.Id, i.RequestNumber, i.Status, Type = l.LeaveType.Name, l.StartDate, l.EndDate, l.Days, l.Outcome })
                .Take(20)
                .ToList();
            return rows.Select(r => new
            {
                r.Id,
                No = r.RequestNumber,
                r.Type,
                From = r.StartDate.ToString("d MMM yyyy", CultureInfo.InvariantCulture),
                To = r.EndDate.ToString("d MMM yyyy", CultureInfo.InvariantCulture),
                r.Days,
                Outcome = r.Status == "Cancelled" ? "Cancelled" : r.Outcome ?? "Waiting"
            });
        }
    }
}
```

```html
<section class="bpm-section" data-bpm-section data-columns="2">
  <h2 class="bpm-section-title">Leave</h2>
  <div class="bpm-grid">
    <bpm-field name="LeaveType"></bpm-field>
    <bpm-field name="DayCount"></bpm-field>
    <bpm-field name="StartDate"></bpm-field>
    <bpm-field name="EndDate"></bpm-field>
  </div>
</section>
<section class="bpm-section" data-bpm-section data-columns="1">
  <div class="bpm-grid">
    <bpm-field name="CheckNote"></bpm-field>
  </div>
</section>
<section class="bpm-section" data-bpm-section data-columns="1">
  <h2 class="bpm-section-title">Earlier leaves</h2>
  <div class="bpm-grid">
    <bpm-list command="myLeaves" columns="No,Type,From,To,Days,Outcome"
              labels="Process No.,Leave type,From,To,Days,Outcome" empty="No leaves yet."></bpm-list>
  </div>
</section>
```

No `page.js` is needed: every rule is in C#.

## 8. Try it and go live

While the files are saved, the strip at the top of the designers says whether the code compiled. Then:

1. **Save version** in the designer's toolbar. An administrator makes it the one new processes start on (the process's
   **Settings** → Go live, or "Save and go live").
2. Start a Leave Request, choose a type and dates (Day count fills itself), **Send**. A row is in
   `"process"."LeaveRequest_Leave"` whose `Id` is the run's, `Outcome` empty.
3. As the manager, open the task: **Reject** without a note is refused with the sentence from `[Validate]`. Write a note,
   **Accept**: the row has the note and `Accepted`, and the process is Completed.

The files at the end:

```text
BackEnd/App.Processes/LeaveRequest/
  LeaveRequestProcess.cs           [Process] and your constants
  LeaveRequestFormData.cs          the form (the designer's block)
  Rules.cs                         [FieldStates], [Validate] - yours
  Fields/LeaveType.cs              [Lookup], [FieldDefault] - written once, yours
  Saves/LeaveRecord.cs             this process's Leave row: LeaveRecord.Open, LeaveRecord.Save
  Steps/OnStartExit.cs             Start's Post-work: the leave into the row
  Steps/OnRequestCheckExit.cs      Request Check's Post-work: the note into the row
  Saves/OnRequestCheckAccept.cs    the outcome on Accept
  Saves/OnRequestCheckReject.cs    the outcome on Reject
  Commands/MyLeaves.cs             yours (any file name)
  Models/LeaveType.cs, Models/Leave.cs
  Migrations/0001_LeaveTypes.sql
  Pages/Default/page.html, page.css, page.config.json
```

## Where each Id comes from

| Placeholder | What | Where the real one comes from |
| --- | --- | --- |
| `...0001` | the process | the designer writes it in `[Process]` when it makes `LeaveRequestProcess.cs`; it is also `id=` in the Flow designer's address |
| `...0002`, `...0003` | the Start and Request Check steps | the designer writes each in `[StepExit]` when it writes the step's Post-work for a field written to a table there, or in `[StepEnter]` / `[StepExit]` when you add the step's Pre-work or Post-work code; or read it from the design (below) |
| `...0011` to `...0015` | the fields | the designer writes each in `[Field]` in the form class's block, and in the code it writes for the field (`Fields/`) |
| `...0021`, `...0022`, `...0023` | the actions Send, Accept, Reject | the Flow designer writes an action's Id in `[Action]` when you click the ⚡ in the action's tab (or the action → **Code** → **Add**; `Saves/On<Step><Action>.cs`); or read it from the design: on the development machine, `GET /api/Design/Processes/{process id}` (Swagger, `/swagger`) lists the steps (`nodes`, each with its `templateStepId`) and each step's `actions` with their `actionId`; or the database tables `TemplateWorkflowSteps` and `TemplateWorkflowStepActions` (`Id`, `ActionName`, `TemplateWorkflowStepId`) |
| `...0031`, `...0032` | the tables | "+ New table" writes a new GUID in `[DataModel]`; never change it |
| `...0051`, `...0052` | the leave type rows | yours: any new GUIDs, written once in the migration |

Never invent an Id for a design element and never copy one from another process: an Id that is not the element's binds to
nothing (the code is ignored with a warning) or to the wrong thing.
