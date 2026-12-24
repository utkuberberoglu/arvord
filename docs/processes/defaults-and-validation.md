# Defaults and validation

**I want to:** fill the start form before the person types, or refuse an action when the values are wrong.

## Defaults: `[Defaults]`

One per process: `public void Name(PageRequest<TForm> request)`. It runs when someone opens the **start form**, before they
type anything. Set properties on `request.Form`; only fields the Start step lets the person edit are taken. It does not run
on later steps (for a value on a later step see [choices and read-only values](choices-and-values.md) and
[step code](steps-and-paths.md)).

```csharp
using App.Sdk;

namespace App.Processes.LeaveRequest
{
    public sealed partial class LeaveRequestProcess
    {
        /// <summary>A new leave request starts as one day, tomorrow (in UTC; see dates.md for the company's own day).</summary>
        [Defaults]
        public void FirstValues(PageRequest<LeaveRequestFormData> request)
        {
            var tomorrow = request.Context.UtcNow.Date.AddDays(1);
            request.Form.StartDate ??= tomorrow;
            request.Form.EndDate ??= tomorrow;
        }
    }
}
```

## Required fields

A field the step marks **Required** (Page designer, right click) is checked by the product: an empty one refuses the action
with `"<Label>" is required.` A field that is required only in some cases is `request.Require(...)` in
[page rules](page-rules.md).

## Validation: `[Validate]`

One per process: `public void Name(ValidationRequest<TForm> request)`. It runs when an action is taken - on the start form
and on every task step - after the product has taken the values under the page rules and before any [action](actions.md)
code runs. `request.Context.ActionId` says which action was chosen, `request.Context.StepId` on which step.

Call `request.Error(f => f.Field, "...")` for a problem with one field, or `request.Error("...")` for the form as a whole.
Any error refuses the action: nothing is saved, and the person sees every message, a field's one after its label
(`"End date": It is before the start date.`). Write one plain English sentence each.

```csharp
using App.Sdk;

namespace App.Processes.LeaveRequest
{
    public sealed partial class LeaveRequestProcess
    {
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

Validation reads; it cannot write data (`Context.Data` is read-only here). It may read tables to decide. A check that must
write, or that needs what another action code wrote first, belongs in an [action](actions.md) and refuses with
`ActionResult.Reject`.
