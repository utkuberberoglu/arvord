Write a test plan for $ARGUMENTS in the BPM project, following the product's test standard (`README.md` decision 12).

## How

1. Read the target files or pin down the described feature, then the rules it must keep where they are documented:
   `BackEnd/CLAUDE.md`, `FrontEnd/CLAUDE.md`, `db/README.md`, the `README.md` decisions. Tests are written **from the
   documented rules, not from the code**: every test names the rule it checks. If a document doesn't state a rule, list
   it as an open question instead of reading the rule off the code.
2. Pick the layer (`release/test.ps1` runs them all):
   - A rule class that needs no database → `BackEnd/App.Tests/Rules/`.
   - Anything through the API (the engine, assignments, permissions, the screens' services, the schema's behaviour) →
     `BackEnd/App.Tests/Features/<Area>/`: the real API in the test's own process (`App.Testing/ApiHost`,
     `Hosts.For(engine)`), real HTTP, called as real people, on a scratch database `arvord_test_*` of **each** engine
     (`[Theory, ClassData(typeof(Engines))]`). A test makes its own people and process (`host.NewPersonAsync`,
     `App.Testing/ProcessDesign`, `Who`); it doesn't depend on the sample data.
   - Memory (the heap after a full collection, the large object heap) → `Features/Memory/`; it runs alone, after the
     others.
   - A page's own small rules (pure modules under `FrontEnd/ts/`) → `FrontEnd/tests/*.test.mjs`, Node's built-in runner
     on the compiled `js/` (`tests/setup.mjs` gives the modules a `window` and a `location`). Screen tests in a real
     browser (Playwright) aren't set up yet: list them under "Not yet"; don't plan a browser download without asking.
   - A schema change → a fresh install on a scratch database of each engine (`CLAUDE.md` "Commands") and the model and
     the migrations agreeing (`dotnet ef migrations has-pending-model-changes`).
3. Libraries: xUnit v3 and `Microsoft.AspNetCore.Mvc.Testing`, plain `Assert` - no Moq, no FluentAssertions. Nothing of
   the product is faked; only what lies outside it, when a test needs it (`FakeMediaServer`, push, the assistant's model).
4. The live `BPM` database is never used: the tests make their scratch databases and drop them.
5. Write the plan in the language the user writes in; keep identifiers as in the code. Proposed test names are
   English sentences, like the existing ones
   (`Every_path_of_an_action_opens_a_task_and_the_process_ends_when_none_is_left`).
6. End with how to run it: `release\test.ps1 -Area <Area>` or `-Filter "*.<Class>.*"`. A failing test is a product bug
   until shown otherwise: report it, don't loosen the test.

## Areas to cover (the ones the target touches)

### Engine (advancing a process, `Engine/WorkflowEngine`; `BackEnd/CLAUDE.md` "A step's life cycle")
- An action writes one `WorkflowStepActions` row and links `WorkflowSteps.WorkflowStepActionId`; one action per step -
  two at once, one wins.
- Every matching transition `(FromStepId, TemplateWorkflowStepActionId)` opens a task (parallel branches, no join); an
  action without a path ends its branch, and so does an action whose paths all fail to match (2026-12-01; it was refused).
- There is no end step: the process is Completed when no open task is left (`WorkflowStepTypes.IsOpenTask`), also when
  the last tasks of two branches are taken at the same moment; `Cancelled` is an admin's action.
- Automatic transitions (`TemplateWorkflowStepActionId = NULL`: the exit from a Start without actions; never back to the
  step it leaves - `CK_TplWfTransitions_NoAutoLoop`); a path an action takes may lead back to its own step, which opens again
  as a revisit (2026-12-01); a path condition
  is a C# method `[Transition("<transition-guid>")]` in `App.Processes`, a transition without one is unconditional; an
  error in customer code affects only that process.
- A path back to Start opens a task for the initiator; `HideOnFirstVisit` / `HideOnRevisit` - the engine rejects a hidden
  action, a return to Start in the very call that started the process included.
- A run finishes with the design version it started on; timers (the Timer actor takes the action), sub-processes and
  their wait.

### Assignments (resolved on every query, `Assignments/AssigneeResolver`)
- Every `AssigneeType`: `User`, `Position`, `Department`, `DepartmentTree`, `DepartmentManager`, `InitiatorManager`,
  `Initiator`, `Everyone`; an excluded row (`IsExcluded`) - denial always wins on the step's own list.
- A person without a position; a management chain with no manager above.
- Step delegation (`WorkflowSteps.DelegationAssignmentId`): its people are added, act in place of the person who delegated
  (a row denied on the step doesn't stop them) and change only while the step waits; dated delegation (`Delegations`):
  inside its range yes, outside no. Watchers.

### Permissions and who sees (`Access/PermissionResolver`, `Access/RequestAccess`)
- A `Permissions` rule (`admin`, `workflow.design`, `project.*`) through its assignment; denial always wins (department
  allowed + person denied = denied); no rule = no permission.
- Admin = the person in the Administrator position; there is always at least one admin (`Access/AdminGuard`).
- Who starts = the Start step's list; who sees = participants + the management chain + admin.

### Schema (on both engines)
- The enum-like checks (`StepType` = Start / Task, `CK_Assignees_Target`, `Status`), the filtered unique
  indexes that free a deleted row's name (`UQ_<Table>_ActiveName`), `IsDeleted`, `UpdatedAt` / `CreatedAt` filled by
  `TimestampInterceptor` and never by hand.
- Text compares without regard to case on both engines (I = i, accents count).
- The sample data (`db/sample-*.sql`) loads once: a second run trips a unique key and is rolled back.
  `db/package-inventory.sql` runs any number of times: a second run changes nothing.

### API (`WebApp.API`)
- Every endpoint: request → response, status code; a signed-in person is required unless `[AllowAnonymous]`; the caller
  is `ICurrentUser`.
- `ServiceResult` failures and FluentValidation messages come back as 4xx texts in the company's language
  (`Text.Of("<area>.<name>")`, English and Turkish; `Rules/TextTests` checks the keys); `NotFoundFilter` and
  `GlobalExceptionHandler`.

### Edge cases
- Two people acting on the same waiting step at once; two branches finishing at the same moment.
- Publishing a new design version while runs are on an older one.
- A timer whose time is up; an action on a `Cancelled` or `Completed` process.
- Turkish letters in the data (form values, names, search).
- Empty and large data sets (thousands of processes, a long action history); memory that doesn't grow with them.

## Output format

```
## Test plan: [Target]

### Rule tests (App.Tests/Rules/)
#### [Class / method]
1. **[Test_name_as_a_sentence]** - rule: [the documented rule and where it is written]
   - Arrange: [setup]
   - Act: [action]
   - Assert: [expectation]

### System tests (App.Tests/Features/<Area>/, both engines)
1. **[Test_name_as_a_sentence]** - rule: [the documented rule and where it is written]
   - Given: [people, design, state]
   - Steps: [calls, and as which person]
   - Expected: [results]

### Page tests (FrontEnd/tests/)
1. **[test title]** - rule: [...]

### Edge cases
1. **[Description]** - why it matters

### Not yet / open questions
- [screen tests that need a browser; rules the documents don't state]

### Run
release\test.ps1 -Area <Area>    (or -Filter "*.<Class>.*")
```
