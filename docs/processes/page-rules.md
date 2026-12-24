# Page rules: hide, read-only, required, computed

**I want to:** show a field differently depending on the data or the step, or show a value the code works out.

## Two layers

1. **The step's mode**, set in the Page designer (right click a field, for one step or for all steps): Editable, Read-only,
   Required, or hidden (no mode). A new field is Editable on Start and Read-only on Task steps; every step has a page.
2. **Your `[FieldStates]` method**, which can only narrow what the step allows: hide a field, make it read-only, require
   it, or compute it. It cannot show a field the step hides or make a read-only field editable.

`page.js` comes after both and only changes how the page looks ([pages](pages.md)).

## The method

One per process: `public void Name(PageRequest<TForm> request)` marked `[FieldStates]`.

```csharp
using App.Sdk;

namespace App.Processes.LeaveRequest
{
    public sealed partial class LeaveRequestProcess
    {
        [FieldStates]
        public void States(PageRequest<LeaveRequestFormData> request)
        {
            var form = request.Form;

            // Day count is the code's: read-only on every step, and the value set here is what the page shows and what is saved.
            request.Computed(f => f.DayCount);
            form.DayCount = form.StartDate is { } start && form.EndDate is { } end && end >= start
                ? (decimal)(end - start).TotalDays + 1
                : null;

            // On Request Check a leave longer than ten days needs a note, whatever the decision.
            if (request.Context.StepId == RequestCheckStepId && form.DayCount > 10)
                request.Require(f => f.CheckNote);
        }
    }
}
```

| Call | Effect on the current step |
| --- | --- |
| `request.Hide(f => f.X)` | not shown; its value is not sent to the page and not taken from it |
| `request.ReadOnly(f => f.X)` | shown, not editable |
| `request.Require(f => f.X)` | must have a value when an action is taken (only where the step lets the person edit it) |
| `request.Computed(f => f.X)` | read-only; its value is the one this method sets on `request.Form` |
| `request.ComputedColumn<Row>(r => r.Y)` | in an editable Grid, that column is read-only and its cells are the ones this method sets |

Hidden wins over everything; otherwise the last call for a field counts. A Grid's column cannot be hidden or made read-only
on its own; only `ComputedColumn` narrows a column.

## Why the method returns nothing

It answers through the request object. Each call records a state by the field's GUID, and the values you set on
`request.Form` stay on it. After the method returns, the product reads both back. It takes from `request.Form` **only** the
values of the fields you marked `Computed` (and the rows of a Grid with a computed column); anything else you set on the
form here is dropped. To change a field that a person fills, use an [action](actions.md) or [step code](steps-and-paths.md).

## When it runs

Every time the product decides how a step's page looks:

- when the page opens;
- on every change while someone edits: when a process has a `[FieldStates]` method, each change asks the server for the
  page again (about 150 ms after the last change), so fields may hide, become required, or show new computed values;
- when an action is taken: first on the values that were sent, to decide which fields may be written (only fields still
  editable then are taken), then again on the saved values, so computed fields get the server's value - whatever the
  browser sent for a computed field is ignored;
- when a field's choices are asked for.

So it must be quick, and it must give the same answer however often it runs. It cannot write data: `Context.Data` is
read-only here. If it fails, the step's own modes are used and the person is told.

What `request.Context` holds here: `StepId` (the step shown), `InstanceId` (`Guid.Empty` on the start form, before the run
exists), `Initiator`, `Actor` (the person looking at the page) and `ArrivedBy`. `ActionId` is null and `RunStepId` is
`Guid.Empty`. The step Ids you compare with are your own constants ([worked example](example-leave-request.md#5-the-rules)).

## Computed columns in a Grid

```csharp
using App.Sdk;

namespace App.Processes.Expenses
{
    [Process("00000000-0000-0000-0000-000000000101")]
    public sealed partial class ExpensesProcess : ProcessDefinition<ExpensesFormData>
    {
        /// <summary>Each line's total and the grand total are worked out here; the person types quantity and price.</summary>
        [FieldStates]
        public void States(PageRequest<ExpensesFormData> request)
        {
            request.ComputedColumn<ExpensesFormData.LinesRow>(r => r.Total);
            request.Computed(f => f.GrandTotal);
            foreach (var line in request.Form.Lines ?? [])
                line.Total = (line.Quantity ?? 0) * (line.UnitPrice ?? 0);
            request.Form.GrandTotal = (request.Form.Lines ?? []).Sum(l => l.Total ?? 0);
        }
    }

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

            /// <summary>"Unit price" (Decimal).</summary>
            [Field("00000000-0000-0000-0000-000000000105")]
            public decimal? UnitPrice { get; set; }

            /// <summary>"Total" (Decimal).</summary>
            [Field("00000000-0000-0000-0000-000000000106")]
            public decimal? Total { get; set; }
        }

        /// <summary>"Grand total" (Decimal).</summary>
        [Field("00000000-0000-0000-0000-000000000107")]
        public decimal? GrandTotal { get; set; }
        // bpm:form-fields end
    }
}
```

A computed column works only in a Grid the step shows and lets the person edit; the whole Grid is then taken back from the
form after the method ran.
