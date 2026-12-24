# Product tables and the organization

**I want to:** read the product's own data - processes, steps, people, positions, the business calendar - or ask who
someone's manager is.

## The product's tables: `Context.Query<T>()`

`request.Context.Query<T>()` is a read-only LINQ query over one of the product's tables, where `T` is a class of
`App.Sdk.Tables`: the table's name in the singular (`WorkflowInstance`, `WorkflowStep`, `User`, `Position`, `Department`,
`TemplateWorkflowStepAction`, `BusinessCalendarHoliday`...), a property per column. `Where`, `OrderBy`, `Skip` / `Take`,
`Count`, `Sum` and `join` run in SQL when the query is enumerated.

- The classes are the contract, not the tables: when the product changes a table, its class stays and only grows.
- Rows are copies; nothing you do to them is saved. Process code never writes the product's tables.
- Deleted rows are included: check `IsDeleted`.
- Status-like columns are text: a run's `Status` is `"Running"`, `"Completed"` or `"Cancelled"`.
- The chat's tables (conversations, messages, meetings) are not offered, and no row has a sign-in secret.
- A product table and your own models join in one query (`Context.Data.Query<T>()`).

```csharp
using App.Sdk;
using App.Sdk.Tables;

namespace App.Processes.LeaveRequest
{
    public sealed partial class LeaveRequestProcess
    {
        /// <summary>The initiator's leave processes still running, with where each one waits (args: none).</summary>
        [Command("running", ReadOnly = true)]
        public object Running(CommandRequest<LeaveRequestFormData> request)
        {
            var context = request.Context;
            var person = context.Initiator.Id;
            var process = context.TemplateId;
            var runs = context.Query<WorkflowInstance>()
                .Where(i => i.TemplateWorkflowId == process && i.InitiatorUserId == person && i.Status == "Running")
                .OrderByDescending(i => i.StartedAt)
                .Select(i => new { i.Id, i.RequestNumber })
                .ToList();
            // Who each one waits for, as Home shows it: one call for the whole list.
            var waiting = context.WaitingSteps(runs.Select(r => r.Id));
            return runs.Select(r => new
            {
                No = r.RequestNumber,
                Waits = string.Join(", ", waiting.Where(w => w.InstanceId == r.Id)
                    .Select(w => $"{w.StepName}: {string.Join(", ", w.People.Select(p => p.Name))}"))
            });
        }

        /// <summary>The dates of another leave process of this kind (args: id), read as this process's form class.</summary>
        [Command("datesOf", ReadOnly = true)]
        public object DatesOf(CommandRequest<LeaveRequestFormData> request)
        {
            var other = request.Context.FormOf<LeaveRequestFormData>(request.Arg<Guid>("id"));
            return other is null ? CommandResult.Fail("There is no such leave process.") : CommandResult.Ok(new { other.StartDate, other.EndDate });
        }
    }
}
```

`Context.FormOf<TForm>(instanceId)` gives another run's form as that process's form class; null when the run is not found
or belongs to another process. `Context.WaitingSteps(ids)` answers, for running processes, the steps they wait on and who
can act on each now (the product's own answer, delegations included), or why nobody can; ask it once for a whole list.

## People: `Initiator`, `Actor`, `Organization`

`Context.Initiator` is the person who started the process; on the start form, the person starting it. `Context.Actor` is the
person acting, or looking at the page. Both are a `PersonInfo`: `Id`, `Name`, `Email`, `PositionId`, `PositionName`,
`DepartmentId`, `DepartmentName`, as the organization is now. When the product acts by itself the actor is not a person: the
step timer ("Timer") or finished sub-processes ("Sub-processes"), with no e-mail and nobody in the organization.

`Context.Organization` answers questions about the organization as it is at the moment of asking (deleted people are not
returned):

| Method | Answers |
| --- | --- |
| `FindPerson(personId)` | the person, or null |
| `ManagersOf(personId)` | the people in the position that person's position reports to |
| `PeopleInPosition(positionId)` | the people in a position |
| `PeopleInDepartment(departmentId)` | the people whose position is in that department (not its sub-departments) |

```csharp
using App.Sdk;

namespace App.Processes.LeaveRequest
{
    public sealed partial class LeaveRequestProcess
    {
        /// <summary>Nobody accepts their own leave, even if the step's list would let them.</summary>
        [Action("00000000-0000-0000-0000-000000000022")] // the action's Id: "Accept"
        public ActionResult NotOwnLeaveOnAccept(ActionRequest<LeaveRequestFormData> request) =>
            request.Context.Actor.Id == request.Context.Initiator.Id
                ? ActionResult.Reject("You cannot accept your own leave.")
                : ActionResult.Continue();

        /// <summary>The initiator's managers' names, for the page (args: none).</summary>
        [Command("managers", ReadOnly = true)]
        public object Managers(CommandRequest<LeaveRequestFormData> request) =>
            request.Context.Organization.ManagersOf(request.Context.Initiator.Id).Select(p => p.Name).ToList();
    }
}
```

Who does a step, who may start a process and who watches are set in the Flow designer (a step's **Assigned to**), not in
code. Link to people and records by their Id, never by their name: names change and two people can share one.
