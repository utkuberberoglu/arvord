# Sub-processes and cancel

**I want to:** have a step start other processes and wait for them, or undo what a process holds when an administrator
cancels it.

## Sub-processes: `[SubProcess]`

In the Flow designer, a Task step's panel → **Sub-processes** → choose a process → **Add**. When a process arrives at that
step, the step starts the chosen process and takes no action until every sub-process it started has finished (completed or
cancelled). Under the list, **When they have all finished** says whether a person then acts or the step takes an action by
itself. A step can start several different processes; a process can start itself.

Without code, one sub-process starts, with an empty start form. To decide how many start and with what, add code on the
sub-process's row: the designer writes `SubProcesses/Start<Process>On<Step>.cs`.

`public IEnumerable<TChildForm> Name(SubProcessRequest<TForm> request)` marked `[SubProcess("<relation-guid>")]` - the
GUID is the step's "starts that process" row. `TChildForm` is the started process's form class. One sub-process starts for
each form returned; none for none.

- `request.Form` is the starting process's form: read it; what you set on it is not kept.
- `request.IsRevisit` is true when the step has been reached before (it starts its sub-processes again).
- Each sub-process starts on behalf of the person whose action led to the step, taking the start action the parent's design
  chose, and runs its own start like any start: its required fields and its `[Validate]` apply. One that cannot start
  refuses the parent's action, and nothing is saved.

```csharp
using App.Processes.EquipmentOrder;
using App.Sdk;

namespace App.Processes.Onboarding
{
    [Process("00000000-0000-0000-0000-000000000501")]
    public sealed partial class OnboardingProcess : ProcessDefinition<OnboardingFormData>
    {
        /// <summary>"Prepare" starts "Equipment Order": one order for each row of Equipment (none for none).</summary>
        [SubProcess("00000000-0000-0000-0000-000000000301")] // the Id of "Prepare" starting "Equipment Order"
        public IEnumerable<EquipmentOrderFormData> StartEquipmentOrderOnPrepare(SubProcessRequest<OnboardingFormData> request)
        {
            foreach (var line in request.Form.Equipment ?? [])
                if (!string.IsNullOrWhiteSpace(line.Item))
                    yield return new EquipmentOrderFormData { Item = line.Item, Quantity = line.Quantity };
        }
    }

    public sealed class OnboardingFormData
    {
        // bpm:form-fields begin - rewritten by the page designer when the fields change; your own members go outside this block
        /// <summary>"Equipment" (Table): one EquipmentRow per row.</summary>
        [Field("00000000-0000-0000-0000-000000000502")]
        public List<EquipmentRow>? Equipment { get; set; }

        /// <summary>A row of "Equipment".</summary>
        public sealed class EquipmentRow
        {
            /// <summary>"Item" (Text).</summary>
            [Field("00000000-0000-0000-0000-000000000503")]
            public string? Item { get; set; }

            /// <summary>"Quantity" (Number).</summary>
            [Field("00000000-0000-0000-0000-000000000504")]
            public long? Quantity { get; set; }
        }
        // bpm:form-fields end
    }
}

namespace App.Processes.EquipmentOrder
{
    [Process("00000000-0000-0000-0000-000000000601")]
    public sealed partial class EquipmentOrderProcess : ProcessDefinition<EquipmentOrderFormData>
    {
    }

    public sealed class EquipmentOrderFormData
    {
        // bpm:form-fields begin - rewritten by the page designer when the fields change; your own members go outside this block
        /// <summary>"Item" (Text).</summary>
        [Field("00000000-0000-0000-0000-000000000602")]
        public string? Item { get; set; }

        /// <summary>"Quantity" (Number).</summary>
        [Field("00000000-0000-0000-0000-000000000603")]
        public long? Quantity { get; set; }
        // bpm:form-fields end
    }
}
```

(Each process lives in its own folder and files; they are in one block here only to show both forms.)

A process shows its family - the process above it and the ones it started - on its flow page ("View flow").

## Cancel: `[Cancelled]`

Only an administrator cancels a running process (Administration → Process monitor). At most one method per process:
`public ActionResult Name(CancelRequest<TForm> request)` marked `[Cancelled]`. Use it to undo what the running process holds
- parts it set aside, a slot it booked, a row whose outcome a report reads.

- It runs for the process cancelled and, with `request.WithParent` true, for each of its running sub-processes cancelled with
  it - the process first, all in the cancel's one transaction, before the cancel is saved.
- `request.Form` is the form as it was; what you set on it is not kept. `Context.Actor` is the administrator; `StepId`,
  `ActionId` and `RunStepId` are empty.
- `ActionResult.Continue()` lets the cancel go on. `ActionResult.Reject("...")` - or a failure - stops it: nothing is
  cancelled, nothing any of them wrote is kept, and the administrator sees the sentence.
- A process without the method is simply cancelled.

```csharp
using App.Sdk;

namespace App.Processes.LeaveRequest
{
    public sealed partial class LeaveRequestProcess
    {
        /// <summary>A cancelled leave's row says so, so a report counting leaves leaves it out.</summary>
        [Cancelled]
        public ActionResult OnCancelled(CancelRequest<LeaveRequestFormData> request)
        {
            if (request.Context.Data.Set<Leave>().Find(request.Context.InstanceId) is not { } leave)
                return ActionResult.Continue(); // cancelled before Start's Post-work saved the row
            leave.Outcome = "Cancelled";
            if (LeaveRecord.Save(request.Context, leave) is StepResult notSaved) return ActionResult.Reject(notSaved.Message!);
            return ActionResult.Continue();
        }
    }
}
```
