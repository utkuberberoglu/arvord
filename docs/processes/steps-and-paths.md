# Steps and paths

**I want to:** run code when a step opens or is left, or decide which way a process goes.

What a button does goes in the button's code; what every button of a step shares goes in the step's Post-work; an If only
says whether to go down that path ([where code goes](actions.md#where-code-goes)).

## Step code: `[StepEnter]` and `[StepExit]`

In the Flow designer every step card has a code row: **⚡ Pre-work** on the left (code that runs when a process arrives at
the step, before anyone acts) and **⚡ Post-work** on the right (code that runs when the step is done, whatever the action).
Click one, or use **Code** in the step's panel: the designer writes `Steps/On<Step>Enter.cs` or `Steps/On<Step>Exit.cs`
once and opens it. Solid = the code runs; dashed = written, not compiled yet; grey = none.

Both are `public StepResult Name(StepRequest<TForm> request)`, at most one of each per step.

- **`[StepEnter("<step-guid>")]`** runs each time a task of the step opens - on a Task step, and on Start when a path brings
  the process back to it - in the transaction of the action that led there. `request.IsRevisit` is true when the process
  has been on this step before.
- **`[StepExit("<step-guid>")]`** runs when the step is left, whatever action was taken: after the action's own `[Action]`
  methods and before the paths are decided, in the action's transaction. It runs every way a step is left - a person's
  action, a timer's, "Sub-processes" done, the start itself (a scheduled start and a sub-process's start too), the initiator's
  Start reached again - but not when an administrator cancels the process (that is `[Cancelled]`).
  `request.Context.ActionId` says which action (null when an automatic path leaves the step).

Both may set fields on the form (they are saved) and write data. `StepResult.Reject("...")` refuses: on enter it undoes the
action that led there, on exit it refuses the action; nothing is saved and the person sees the sentence.
`request.Context.ArrivedBy` is the action that brought the process to this step (its step, action, who and when, followed back
through automatic paths); null on the first step.

**Post-work is where a step saves this process's row of a table.** When a field is written to a table on a step (the Page
designer's "Write to a table", [writing to a table](writing-to-a-table.md#this-processs-row)), the designer adds a block to
that step's Post-work - a comment saying what it does, `var leave = LeaveRecord.Open(request.Context);`, a line per field,
`// bpm:fields Leave`, the save in one line - writing `Steps/On<Step>Exit.cs` first when the step has none, or adding the
block before the closing `return StepResult.Continue();` of the one it has. Keep one `[StepExit]` per step, its Id written
as `[StepExit("<step-guid>")]`, so the designer finds it.

```csharp
using App.Sdk;

namespace App.Processes.LeaveRequest
{
    public sealed partial class LeaveRequestProcess
    {
        /// <summary>
        /// Runs on "Request Check" each time it opens. In a design where Request Check can send the leave back to Start, the
        /// note written last time goes when the changed leave comes back.
        /// </summary>
        [StepEnter(RequestCheckStep)] // the step's Id: "Request Check"
        public StepResult OnRequestCheckEnter(StepRequest<LeaveRequestFormData> request)
        {
            if (request.IsRevisit)
                request.Form.CheckNote = null;
            return StepResult.Continue();
        }

        /// <summary>
        /// Runs on "Request Check" when it is left, whatever the decision: the note goes into this process's Leave row
        /// once, instead of in each action's code (the block the page designer writes for "Check note" on this step).
        /// </summary>
        [StepExit("00000000-0000-0000-0000-000000000003")] // the step's Id: "Request Check"
        public StepResult OnRequestCheckExit(StepRequest<LeaveRequestFormData> request)
        {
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

## Path conditions: `[Transition]`

A path without code always holds. To make one conditional, click its **If** in the Flow designer (the pill just after the
action's tab; grey while there is none), or click the path → **Add condition (C#)**: the designer writes
`Paths/GoTo<To>After<From><Action>.cs` (the path's Id in the attribute) and opens it. Solid = the condition runs; dashed =
written, not compiled yet.

`public bool Name(TransitionRequest<TForm> request)` - return true to follow the path. The skeleton says where else things
go:

```csharp
/// <summary>Return true to follow the path "Request Check" --Accept--> "HR Check"; every path that returns true is followed.</summary>
[Transition("00000000-0000-0000-0000-000000000201")] // the path's Id
public bool GoToHrCheckAfterRequestCheckAccept(TransitionRequest<LeaveRequestFormData> request)
{
    // Only decide here: true = follow this path. What "Accept" does goes in the action's code (click the action).
    // Decide from request.Form (the fields) and request.Context (who started, who acts).
    return true;
}
```

An automatic path's skeleton has only the first sentence of that line.

**Remove condition:** while the file is still the skeleton the designer wrote - in today's words or an older one - and holds
nothing else, the path's panel offers **Remove condition**; it asks in place, deletes that one file, and once the code
compiles the path is followed every time (the If turns grey). A condition you changed is yours: the panel says "The
condition was changed by hand - remove it in the editor" (delete its file there).

- **Every path that holds is followed**, not the first: two that hold split the process into parallel branches, and two
  that reach the same step open two tasks there (branches never merge).
- An action with **no** path ends its branch, and so does an action whose paths **all** fail: nothing opens, the branch
  ends there (since 2026-12-01; it used to refuse the action). When no task is open anywhere, the process is Completed.
- The form is read-only here by contract: what a condition sets on it is not kept. A condition decides; it does not change
  the process - what the action does is the action's own code ([actions](actions.md)), what every action of the step
  shares is its Post-work.

Steps are only **Start** and **Task**, steps people work on; what decides the way is a path's own condition (there was a
Condition step, a box nobody worked on - it went on 2026-12-01).

For example, a design where long leaves go on to HR: Request Check's **Accept** has one path, to a Task step "HR Check", with
a condition. A short leave fails it, so nothing opens and the process is Completed:

```csharp
using App.Sdk;

namespace App.Processes.LeaveRequest
{
    public sealed partial class LeaveRequestProcess
    {
        /// <summary>Return true to follow the path "Request Check" --Accept--> "HR Check"; every path that returns true is followed.</summary>
        [Transition("00000000-0000-0000-0000-000000000201")] // the path's Id
        public bool GoToHrCheckAfterRequestCheckAccept(TransitionRequest<LeaveRequestFormData> request) =>
            request.Form.DayCount > 10;
    }
}
```

## Going back

A path may lead back to an earlier step, Start included. Going back to Start opens a task for the initiator, who changes the
form and sends it again. A path an action takes may also lead back to **its own step** (drop the action's tab on its own
card, or a path's end on the step it leaves): taking the action opens the step again, a new task, for another round - "Save
quote" on the start, "Receive part" on a receiving step. With a condition on that path, the step goes round while the
condition holds and the branch ends when it fails (e.g. "more to come"). Only an automatic path (no action) cannot lead back
to its own step: nobody would ever act. An action can be hidden the first time a step is reached ("Resubmit") or when it
comes back ("Submit"): the action's panel → **Offered**. Code tells the two visits apart with `request.IsRevisit` (step
code) or `Context.ArrivedBy`.

## Order

The full order of what runs when an action is taken - values, validation, action code, Post-work, paths, Pre-work - is on
the [actions](actions.md#what-happens-when-someone-takes-an-action) page.
