# Actions

**I want to:** run code when someone takes an action - check something, set a field, write to a table.

## Where code goes

**What a button does goes in the button's code; what every button of a step shares goes in the step's Post-work; an If
only says whether to go down that path.**

Each has its own file, and in the Flow designer what you click opens its code: the **⚡** at the right end of an action's
tab is that action's code (this page); a step card's **Post-work** is the code every action of the step runs
([steps and paths](steps-and-paths.md)); the **If** on a path is the path's condition, which only answers true or false -
nothing set there is kept. "When Accept is pressed, set IsAccepted" is Accept's code, not the If next to it.

## The method

`public ActionResult Name(ActionRequest<TForm> request)` marked `[Action("<action-guid>")]`. It runs when the action is
taken, before anything is saved.

- `request.Form` is the form with the values just taken. Fields you set here are saved.
- `request.Context` says who acts (`Actor`), who started the process (`Initiator`), where (`StepId`, `ActionId`,
  `InstanceId`, `RunStepId`) and gives the data (`Data`, `Query<T>()`, `Organization`).
- Return `ActionResult.Continue()` to let the action go on, or `ActionResult.Reject("one plain sentence")` to refuse it:
  nothing is saved and the person sees the sentence.
- An exception refuses the action too, but as a fault: the person sees "The process code failed (Class.Method). Nothing was
  saved; the process design needs a fix." and the log has the details. Refuse expected cases with `Reject`.

An action may have **several** methods: they run in the order of their method names (ordinal), all on the same form and in
the same transaction. The first `Reject` stops the rest, and nothing any of them wrote is kept.

**Starting one from the Flow designer:** click the **⚡** in the action's tab (or right click the action → **Code…**, or its
panel → **Code** → **Add** / **Open**): the designer writes `Saves/On<Step><Action>.cs` - the method with the action's Id in
`[Action]` - and opens it in your editor. When a file already binds the action (a "Write to a table" file, your own), that
file opens instead. The ⚡ looks like a step's Pre-work / Post-work button: solid - the code runs; dashed - written, not
running yet; grey - none. The step's panel marks each action whose code is written.

When the process has a record file (`Saves/<Table>Record.cs`, [writing to a table](writing-to-a-table.md#this-processs-row)),
the code comes ready to write this process's row - you add the one line under the hint:

```csharp
/// <summary>Runs when "Accept" is taken on "Request Check", before the step's Post-work.</summary>
[Action("00000000-0000-0000-0000-000000000022")] // the action's Id: "Request Check" -> "Accept"
public ActionResult OnRequestCheckAccept(ActionRequest<LeaveRequestFormData> request)
{
    // request.Form holds the fields; what you set on it is saved.
    var leave = LeaveRecord.Open(request.Context);
    // e.g. leave.IsAccepted = true;

    // The step's Post-work (Steps/OnRequestCheckExit.cs) saves the Leave row after this code, with the step's fields.
    // To stop the action, return ActionResult.Reject("your sentence"): the person sees the sentence and nothing is saved.
    return ActionResult.Continue();
}
```

**One press, one row:** the action's code and the step's Post-work get the same row, so the action only sets what its
button changes and the Post-work saves it once, after everything ran - with the step's fields, on the step that first makes
the row too. A required column still empty then is refused there ("Start date must be filled."), and nothing is saved.

That is the code when the step's Post-work saves the table's row (its block for the table). On a step whose Post-work does
not, the code saves the row itself instead of that line:
`if (LeaveRecord.Save(request.Context, leave) is StepResult notSaved) return ActionResult.Reject(notSaved.Message!);` - and
when a field written to the table later gives that step's Post-work the block, the designer turns that save line, while it
is as written, into the line above. A block such an action relies on stays when the step's last field is taken off it, so
what the action sets is still saved.

The hint names the table's first yes/no column (not `IsDeleted`), or says "Set its columns here." With several record files
the code opens the first by name; change the name in its lines for another (they are all in `Saves/`). For a record file of
the first shape (its `Save` answers the sentence) the save line is
`if (LeaveRecord.Save(request.Context, leave) is string notSaved) return ActionResult.Reject(notSaved);`, and bringing the
record file to the present shape changes it too. Without a record file the code is a plain method with a short how-to.

When the step's Post-work saves a grid's rows - or the process writes a grid's rows and has no record file - the code comes
ready to set something on every grid row's table row instead: a loop opening `<Table>Rows.Open(request.Context, row.RowId)`
for each row of the grid, the hint inside it, and the line saying the step's Post-work saves the rows. An action's code never
saves a grid's rows; a step whose Post-work has no loop for the table gets one first ([a grid's
rows](writing-to-a-table.md#setting-something-on-every-row)).

```csharp
using App.Sdk;
using App.Sdk.Tables;

namespace App.Processes.LeaveRequest
{
    public sealed partial class LeaveRequestProcess
    {
        /// <summary>
        /// "Start" --Send-->: refuses a leave that overlaps one the person already has (accepted or still waiting).
        /// It refuses before anything is written.
        /// </summary>
        [Action("00000000-0000-0000-0000-000000000021")] // the action's Id: "Send"
        public ActionResult CheckOverlapOnSend(ActionRequest<LeaveRequestFormData> request)
        {
            if (request.Form.StartDate is not { } start || request.Form.EndDate is not { } end)
                return ActionResult.Continue();
            var person = request.Context.Initiator.Id;
            var self = request.Context.InstanceId;
            var overlapping = (from l in request.Context.Data.Query<Leave>()
                               join i in request.Context.Query<WorkflowInstance>() on l.Id equals i.Id
                               where i.InitiatorUserId == person && i.Id != self && i.Status != "Cancelled"
                                     && l.Outcome != "Rejected" && l.StartDate <= end && l.EndDate >= start
                               select l.Id).Any();
            return overlapping
                ? ActionResult.Reject("You already have a leave on some of these days.")
                : ActionResult.Continue();
        }
    }
}
```

## What happens when someone takes an action

All of it is one call and one transaction. A refusal or a failure anywhere undoes all of it.

1. **The values are taken** under the [page rules](page-rules.md): only fields still editable are written, computed fields
   get the server's value, required fields are checked.
2. **`[Validate]`** runs ([defaults and validation](defaults-and-validation.md)), with `Context.ActionId` set.
3. **The action's `[Action]` methods** run, in method-name order.
4. **The step's `[StepExit]`** ("Post-work") runs, whatever the action ([steps and paths](steps-and-paths.md)). This is where
   the fields written to this process's row on this step are saved ([writing to a table](writing-to-a-table.md#this-processs-row):
   `<Table>Record.Open`, the step's lines, `<Table>Record.Save`) - after the action's own code, on the same row: one press opens
   it once, so what the action's code set is saved with the fields, once, at the end.
5. The action is recorded. **Each path of the action is checked** (`[Transition]`); every one that holds opens its target
   step - the step itself again, for a path back to its own step. If it has no path, or none holds, its branch ends.
6. A **Task** step reached opens (so does Start reached by a path, for the initiator): its `[StepEnter]` ("Pre-work") runs,
   then its sub-processes are prepared ([sub-processes](sub-processes-and-cancel.md)).
7. If no task is left open anywhere in the process, it is **Completed**.
8. Everything is saved, the sub-processes start, and the transaction commits.

Starting a process is the same call on the Start step: the run and its start row are saved first (inside the transaction),
so rows your code writes can already point to them (`Context.InstanceId`, `Context.RunStepId`).

Calls on one running process run one after another: two people acting on two branches of the same process at the same
moment never work from the same old state. If someone else has just done the task, the second person is told so.

## Who acts

`Context.Actor` is the person who took the action. Two others can take one: a step's **timer** (the Flow designer's ⏱: "if
nobody acts within ... take ...") - then `Actor.Name` is "Timer", with no e-mail and nobody in the organization - and a step
whose sub-processes have all finished, when the design says it moves on by itself ("Sub-processes"). No values are sent
then; validation still runs.

## Keeping a link to the step, not a copy

`Context.RunStepId` is the running step's row (`App.Sdk.Tables.WorkflowStep.Id`). A row your code writes can point to it -
`[References(typeof(App.Sdk.Tables.WorkflowStep))] public Guid? DecidedAtStepId { get; set; }` - and who acted and when are
read from that step later, instead of being copied into your table.

## Writing to tables

The [Writing to a table](writing-to-a-table.md) page explains the rule and the code the Page designer starts for you: this
process's row of a table is written in the Post-work of the steps chosen for each field, through `Saves/<Table>Record.cs`.
An action's own code opens the same row (the ready code above) - an outcome on Reject, where Request Check's Post-work saves
the row:

```csharp
var leave = LeaveRecord.Open(request.Context);
leave.Outcome = "Rejected";
// The step's Post-work (Steps/OnRequestCheckExit.cs) saves the Leave row after this code, with the step's fields.
return ActionResult.Continue();
```

Where no Post-work of the step saves the row, the action saves it itself:
`if (LeaveRecord.Save(request.Context, leave) is StepResult notSaved) return ActionResult.Reject(notSaved.Message!);` - `Save`
answers a step's result when the row cannot be saved, and in an action its sentence (`Message`) goes into
`ActionResult.Reject`. Saving the row in the action and again in the Post-work is harmless (the second save updates it), but
on the step that first makes the row the action's save comes before the fields are set and is refused: leave it to the
Post-work. Writes go through `Context.Data.Set<T>()` ([data tables](data-tables.md)) and join the action's transaction.
