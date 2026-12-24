# BackEnd/CLAUDE.md

Continuation of the root `CLAUDE.md`; Claude Code loads this only when a file under `BackEnd/` is read. The core rules,
commands, the code map, the schema rules and the rejected list are in the root. The feature records here cover the screen
side too.

## Backend structure

- Statuses are C# `enum`s: `App.Domain/Enums/TemplateStatus` (OnDesign, Active, Passive — the life of a process
  **definition**: does it take new requests) and `InstanceStatus` (Running, Completed, Cancelled — the life of a **run**;
  only the engine writes it). Two separate concepts, two separate enums on purpose (a single enum would allow invalid
  combinations). Stored by name in the DB (`HasConversion<string>()` + CHECK); a string in API DTOs (`ToString()`), the
  frontend types don't change. A new value = enum + CHECK (migration) together.
- **Process code (README decisions 2 and 8):** `App.Sdk` is the dependency-free contract (changes only by adding,
  versioned); `App.Processes` is the customer's code and references only `App.Sdk`;
  `WebApp.API/Program.cs` → `AddProcesses(typeof(ProcessesAssembly).Assembly)`. Rules/handlers are bound by GUID
  (`[Transition("<transition-id>")]`, `[Action("<action-id>")]`, `[Field("<field-id>")]`); a broken process alone becomes
  "unavailable". The process folder (`App.Processes/<Process>/`): `<Process>Process.cs` (`[Process]`, partial),
  `<Process>FormData.cs` (the typed form of the process's `FormData`, **one file** - user decision 2026-12-01: "two of the
  same thing cannot be"; the page designer writes the fields only into its block inside the class, from
  `// bpm:form-fields begin` to `// bpm:form-fields end` - a `[Field]` property per field, a table's `List<Row>?` and its row
  class nested there as before - and rewrites only that block when the fields change; everything else in the file, the
  developer's own members included, is kept byte for byte; a file whose class or block lines it cannot read safely is not
  written, the designer says why. One place `WebApp.API/Extensions/FormCode` (Roslyn finds the class and the two lines, as
  `ModelCode`; adds `using App.Sdk;` once when the file has none; keeps the file's line ends and byte order mark), called by
  `ProcessCodeFileWriter.WriteFormData` / `CreateProcess` / `EnsureProcessFile` (the page designer toolbar's "Form data"). The fields
  were a second part, `<Process>FormData.g.cs`, until then: the designer merges such a pair into the one file at its next
  write of the fields - or when "Form data" is opened - and deletes the `.g.cs` (the repo's processes were converted
  2026-12-01). The marker is not the `// bpm:fields` line of `Saves/` files (`DataCode.SaveMarker`, "add one more line
  above me"); tests `Rules/FormCodeTests`), `Paths/` (one file per condition).
  **Process code standard (2026-10-03):** every code kind = one GUID-bound attribute + one folder + a method name that
  says what it does; single place `Designer/DesignerContracts.cs` → `ProcessCodeKinds` / `ProcessCodeFolders` /
  `ProcessCodeNames`. **Generated code is plain** (owner, 2026-12-01: "a lazy developer must understand it too", "without
  noise in all processes"): what a designer writes (`DataCode`, `TableCode`, `FormCode`, `FlowCode`, `ProcessCodeFileWriter`) says in
  one short comment what it does, names what its GUID binds in a few words (`// the step's Id: "Start"` - no table names, no
  "the method's name does not bind it"), puts a hint on the line it concerns, keeps one vocabulary (step, action, path,
  field, table, row, process - never "request" or "handler") and says what a refusal does for the person ("the person sees
  the sentence and nothing is saved"); a text the designer reads back keeps being recognized in its older shape too. **Each
  thing keeps its own file and what is clicked opens its code** (owner's decision 2026-12-02, after he opened Accept's path
  condition to set IsAccepted): what a button does goes in the button's code (`[Action]`, the action tab's ⚡); what every
  button of a step shares goes in the step's Post-work; an If only says whether to go down that path - its skeleton
  (`FlowCode.Condition`) has the line `// Only decide here: true = follow this path. What "Accept" does goes in the action's
  code (click the action).` (an automatic path: the first sentence). The alternative - every button's effect in the step's
  Post-work by `ActionId` - was not chosen. **Remove condition** (`DELETE Design/Paths/{id}/Condition`,
  `DesignerService.RemoveConditionAsync`, `IProcessCodeWriter.IsUntouchedCondition` / `RemoveCondition`,
  `FlowEdgeDto.CanRemoveCondition`): deletes only that file, only while it is a skeleton the designer wrote and nothing else -
  `FlowCode.IsUntouchedCondition` compares its non-blank trimmed lines with every shape ever written (today's two, the
  2026-12-01 one without the "Only decide" line, the first "TODO: decide from request.Form..." one; the names - namespace,
  class, form, method, steps, action - may be any, the path's Id must be its own); otherwise refused "The condition was
  changed by hand - remove it in the editor." A deleted code file counts as pending (`LiveProcessCode.PendingFor`: "X.cs
  (deleted)", from the files the running code was built from) until the code without it runs; the Flow designer reads the
  design again on `<bpm-code-state>`'s "code-ran". Tests `Rules/FlowCodeTests`, `Features/PageDesign/FieldToTableTests`
  (the action's ready code compiled). Path condition `[Transition]` `Paths/GoTo<To>After<From><Action>`; step enter `[StepEnter]`
  `Steps/On<Step>Enter` (every time the task opens, `request.IsRevisit`); step exit `[StepExit]` `Steps/On<Step>Exit`
  (whatever the action, after the action's `[Action]`s, before the paths); both `StepRequest<F>` → `StepResult`
  (Reject = the whole call is rolled back), in the engine `Run.Leave` / `Run.Enter`. Field value/options `Fields/`,
  writing to a table `Saves/` (what the page designer's "Write to a table" starts: **this process's row, written in the
  steps' Post-work** - owner's decisions 2026-12-01: the row whose `Id` is the process's Id, no column holds the process;
  what a step saves is decided in that step's Post-work, each step writing only the fields chosen for it, no SDK addition.
  **Plain enough for a lazy developer** (owner, 2026-12-01: he read `StepResult.Reject(leaveProblem)` as the leave being
  rejected). The shared part is `Saves/<Table>Record.cs`, a static class `<Table>Record` written once (`DataCode.Record`,
  `IProcessCodeWriter.WriteRecord`): `Open(IFlowContext)` - the row as last saved or a new one, a `WorkflowInstance`
  reference filled too; **one row per press** (owner's decision 2026-12-02, after his untouched Send skeleton saved before
  Start's Post-work and was refused "Leave start must be filled."): `Opened.GetValue(context.Data, _ => <read or new>)` with
  `private static readonly ConditionalWeakTable<IProcessData, T> Opened` (`DataCode.OpenedCall` / `OpenedMember` /
  `OpenSummary`, `using System.Runtime.CompilerServices;` `DataCode.RecordUsing`) - the engine gives every process code call of
  one engine call the same `IProcessData` (`WorkflowEngine.NewRunAsync`: one per `Run`; page rules, commands, lists and
  `[Cancelled]` get their own per call), so an action's `[Action]` and the step's `[StepExit]` set one row and the Post-work's
  Save checks it once, at the end; nothing outlives the call or reaches another process (another call, another `Data`; no
  SDK change, `DataCode.SharesTheRow`) - and `StepResult? Save(IFlowContext, row)` - update, or for a new row one check per NOT NULL column
  (`== default`, `string.IsNullOrEmpty`; not a bool or enum) answering `NotSaved("X must be filled.")` (the column's name in
  words; `NotSaved` is the record's one private line that calls `StepResult.Reject`) and then add; null when saved; a
  reminder line above the check of a required column no field is written to yet (`DataCode.RecordReminder`, removed when one
  is). The fields' lines live in each chosen step's `[StepExit]` (`Steps/On<Step>Exit.cs`): a block per table, after an
  empty line, `DataCode.PostWorkBlock` - `// Saves this step's fields to the <Table> table (Saves/<Table>Record.cs).`
  (`PostWorkComment`), the open line, one `DataCode.PostWorkLine` per field (`leave.Col = request.Form.F ?? leave.Col;`, a
  NULL-able column as is), the marker `// bpm:fields <Table>` (`PostWorkMarker`; not `Saves/`' `// bpm:fields`,
  `SaveMarker`), one save line `if (<Table>Record.Save(request.Context, row) is StepResult notSaved) return notSaved;`
  (`SaveLines`; `notSaved2`... where the method has the name). An action's own code takes `notSaved.Message` into
  `ActionResult.Reject`. **The first shape** (written that same day before it was made plain: the open line with a trailing
  comment, `string? Save` answering the sentence, the block's two lines `is string leaveProblem` / `StepResult.Reject`) keeps
  working: its blocks are read, extended and taken out as written; a new block saves the way the table's record file does
  (`DataCode.SavesASentence` on `Saves/<Table>Record.cs` → `SaveLines(savesASentence)`); **a field (or ready value) written as
  it is** - no step added or taken off - on a table whose record file is of the first shape brings it to the present shape in
  one write, no file deleted and nothing that does not compile on the way (owner's request 2026-12-02: deleting the record
  file broke the Visual Studio build, so the API could not start again in between): `IProcessCodeWriter.UpgradeRecord` →
  `RecordCode.Upgrade` changes the record in place (`StepResult? Save`, each returned sentence through `NotSaved`,
  `DataCode.NotSavedMember` added, the first shape's summary - `DataCode.FirstSaveSummaryWords` - replaced by
  `DataCode.SaveSummary`, the developer's lines kept) and `StepCode.Upgrade` the table's blocks still as written; a use of
  Save it did not write that would not compile then (`RecordCode.SentenceUses`: anything but `is StepResult x` or a statement
  of its own) changes nothing at all, its "file:line" named with the line to write. A record file deleted and written new
  (the old way) still brings the first-shape blocks along (`WriteRecord` → `StepCode.Upgrade`) - never a block and a record that
  do not compile together. **A record file of before 2026-12-02** (Open reads anew on every call, `!DataCode.SharesTheRow`;
  `DataCode.IsPresentRecord` = not first shape and shares) is brought by the same save as it is (`WriteRow`: `changes.Count == 0
  && !IsPresentRecord`): `RecordCode.Share` wraps Open's expression (only an expression-bodied `Open(context)`, no `Opened` of
  its own; else nothing changes, the reason named), adds the member and the using and replaces a designer's Open summary
  (`DataCode.FirstOpenSummaryWords`); in the same write each step whose Post-work saves the row (`StepCode.SavesRow`: its block and
  a `<Table>Record.Save` after the marker) gets `FlowCode.SavedByPostWork` on its actions' files. Tests `Rules/RecordCodeTests`, `Rules/StepCodeTests`, `Features/PageDesign/FieldToTableTests` (the
  tests' `TimeOff` table, its written code compiled with Roslyn). When code was written and `WriteToRequest.Editor` is given, the first
  chosen step's Post-work opens in the editor at the field's line (`PageDesignerService.AfterBindingAsync`,
  `ICodeEditors.Open`, `PageDesignDto.OpenedCode`; nothing opens when nothing changed, the per-action kinds open nothing).
  One writer, `IProcessCodeWriter.WritePostWork` (`ProcessCodeFileWriter` + the Roslyn editor `WebApp.API/Extensions/StepCode`,
  as `FormCode` / `ModelCode`): a step without Post-work gets the skeleton `WriteStepCode` writes (one text, `StepSkeleton`)
  with the block; an existing one (found by `FindStepCode`, the literal `[StepExit("<id>")]`) gets the block before its
  closing `return StepResult.Continue();` - refused, nothing written to any step of the change, its message giving the lines
  to add by hand, when the file does not parse, the method is one expression, does not end with that return on a line of its
  own, or returns earlier with anything but `StepResult.Reject(...)` or a block's save line returning Save's answer
  (`StepCode.ReturnsSavesAnswer`); the next field goes above the marker wherever the
  block is; the row's name and Save's answer avoid every identifier of the method (`leave`, `leave2`; `notSaved`,
  `notSaved2`); never a second `[StepExit]` (a
  `[StepExit]` the catalog runs but `FindStepCode` cannot find - an Id written as a constant - is refused in
  `PageDesignerService.CheckRow`); a field taken off a step (or deleted) loses the lines as written, a block left as
  written with none goes whole, lines changed by hand stay and come back as `PageDesignDto.CodeToFix`. **A field deleted**
  (`PageDesignerService.DeleteFieldAsync`; owner, 2026-12-02: "when a field is deleted, isn't the code behind it deleted
  too?" - the next developer finds nothing of it left): what the designer wrote for it goes wherever it is, while as written -
  its form property (the block), its own `Fields/` files (`IProcessCodeWriter.DeleteFieldCode`; a Table field's columns'
  too), another Dropdown's line filling it (`.Fill(f => f.X, r.Column)`, `DataCode.WithoutFill`: the last one's `);` moves up),
  its Post-work and `Saves/` lines, and on every page of the process (the writer's own folder, `PageFileStore.Under`) its
  `<bpm-field>` and its element's rule in page.css's designer block (`IProcessCodeWriter.DeleteFieldFromPages`:
  `PageHtml.WithoutField` - a line holding only it goes, an emptied section stays -, `PageCss.WithoutRules` - the block too
  when no rule is left). A grid's column takes only its own generated code: a top-level field may have the same code
  (`UQ_TplWfFields_ActiveCode` is per parent), and until 2026-12-02 deleting the column took that field's Post-work lines.
  What someone else wrote is never changed, it is named: `FieldLocations` after the delete, `CodeLocation.NamesTheField`
  (Write, Code, Script) → `CodeToFix` - C# naming `Form.X`, a `[RowAction]` / `[StartButton]` `Fill` of any process naming it
  (`FillButton`, read as written; the process holding it is unavailable until changed), a page.js line holding the code as a
  string and a page.css line outside the block naming it, on every page (Go to code lists every page too). Kept on purpose:
  the soft-deleted field row, its step modes rows, saved versions, the columns and tables it was written to, the record
  file, a per-action `Saves/` file left with no field, a custom component. Tests `Rules/DeletedFieldTests`,
  `Features/PageDesign/FieldToTableTests` (the delete test: pages, the fill, a column of the same code, a button's Fill, a
  new field of the same code). The binding is read
  from the code, `IProcessCodeWriter.PostWorkWrites` (the [StepExit] methods in the process's folder that hold a marker;
  `PageDesignFieldDto.WritesTo` = `FieldWriteDto` table, column, steps; `ProcessTableDto.WrittenBy`; Go to code's "Write");
  `WriteToRequest.Steps` (null: the per-action kinds) - the field's steps for that column become these, on a step a column
  is written from one field or one ready value; a step added to the flow later gets nothing by itself. **Ready values**
  (owner's decision 2026-12-01): a column gets the person who started (`request.Context.Initiator.Id`, an Id column that
  points to `User` or to no table) or now (`request.Context.UtcNow`, a date-time column) in the Post-work of the steps given,
  without a field - not the person acting (a timer or a schedule acts too, its Id is no person's: the Acting person piece,
  below, is the way to write who acts); the one place
  `PageDesigner/ReadyValues` (expression, words, `Fits`), the line `DataCode.ValueLine`, read back by `DataCode.ValueOf`
  (`PostWorkWrite.Value`, `Field` null; `StepCode.Writes` / `Remove`); the Tables list's row → "Write a ready value…",
  `POST PageDesign/{id}/Tables/{table}/Values` (`WriteValueRequest`, `WriteValueAsync`), through the same
  `CheckRow` / `WriteRow` as a field (`RowSource`: a field's code or a ready value, its line, which lines are its own);
  `ProcessTableDto.ReadyValues` (`ReadyValueWriteDto`: column, value, steps, the lines for "Go to code…"),
  `DataColumnDto.ReadyValues` (what an own table's column takes). **A required column written later gets its check**
  (owner's rule 2026-12-01: a column added after the record file was written has none): `WriteRow` asks
  `IProcessCodeWriter.AddRecordCheck` - the Roslyn editor `WebApp.API/Extensions/RecordCode` puts
  `DataCode.RequiredCheck(model, column, row, savesASentence)` on a line of its own above `Save`'s `rows.Add(row);`, in the
  file's shape (`NotSaved(...)`, or the first shape's `return "...";`), nothing when `Save` names the column already, refused
  with the line to add by hand otherwise - and drops its reminder. **A Dropdown's column** (owner's rule 2026-12-01): only a
  column whose `[References]` is the table the Dropdown picks from (`PrepareWrite`'s `picksFrom`: the Dropdown dialog's table,
  or for a field on the form `IProcessCodeWriter.LookupTables` - `LookupCode`, the one `Query<T>()` table of its `[Lookup]`,
  also `PageDesignFieldDto.PicksFrom`; unknown: any Id column), refused in a sentence, never left to the foreign key; a field
  of another type into an Id column: "to write an Id, use a Dropdown (a person: Started by or Acting person)". The designer's choices (`DataCode.Picker`) leave a
  table's deleted rows out (`DataTableInfo.HasDeletedFlag`: a yes/no `IsDeleted`) and take the first `DataCode.ChoicesShown`
  (50; the lookup pipeline passes the list on whole, `PageRules.LookupAsync`); a Dropdown of `User`'s read-only value is the
  person who started (`ValueMethod`, also "Write its read-only value code"), another table's the first row not deleted.
  **The person pieces** (owner's request 2026-12-02: "Initiator and Actor must be seen on the frontend, in the design, too"; the
  Add list's **Started by** / **Acting person**, FrontEnd/CLAUDE.md "Data panel"): the one Reference field `AddInputAsync` makes -
  `DataType` Reference with `ReadFromRequest.Person` Initiator or Actor and `Column` "Person" (`DataCatalog.People.Itself`, the
  first `PersonColumns` entry; `People.Pieces` - not InitiatorManager: `ManagersOf` is a list, which one is not plain); read-only
  on every step; `Fields/<Code>.cs` is `DataCode.PersonPiece` (through `PersonValue`): `var person = request.Context.Initiator;
  return new Reference(person.Id, person.Name);` (no Refresh: set once, at the start) or, `Refresh = true`, `var person =
  request.Context.Organization.FindPerson(request.Context.Actor.Id);` - so a timer, a schedule or "Sub-processes" (no User)
  answer null and `PageRules` keeps the value the field had (a Refresh null never empties it; the SDK unchanged). What Acting
  person holds: on an open step's page (`TaskService.Who` - the viewer) whoever opens it; at the action (`WorkflowEngine.TakeAsync`
  → `PageRules.TakeAsync`, the actor) who took it - what the form, the step's kept values (`StepRecord`) and its Post-work get.
  Written to a table like a Dropdown of `User` (`PrepareWrite` `picksFrom` User, `person`: the refusal says "this field holds a
  person"); the designer knows a piece from its code - `IProcessCodeWriter.PersonFields` (`LookupCode.People`: a [FieldDefault]
  answering `new Reference(p.Id, p.Name)` with `p` from Initiator / Actor; a field with a [Lookup] is a Dropdown, left out) →
  `PageDesignFieldDto.Person` and `PicksFrom` "User". Tests `Rules/PersonPieceTests`, `Features/PageDesign/FieldToTableTests`
  (the person piece test), `Features/Engine/PersonPieceRunTests` (the tests' process `Code/Signoffs.cs`: who acted written on
  Check, a timer's action writes no Id of its own).
  Tests: `Rules/RecordCodeTests`, `Rules/StepCodeTests`, `Features/PageDesign/FieldToTableTests` (the `Verdict` table of
  `Code/Decisions.cs`), `Features/Engine/PostWorkRowTests` (Trips' `TravellerId` / `SentAt`). An outcome: the action's own `[Action]`
  (runs before the `[StepExit]`, on the same row, which the Post-work then saves) or the Post-work by `request.Context.ActionId`. Tests
  `Rules/RecordCodeTests`, `Rules/StepCodeTests`, `Features/PageDesign/FieldToTableTests` (what opens: the code-writing hosts'
  stand-in editor `App.Testing/FakeCodeEditors`), `Features/Engine/PostWorkRowTests`
  (the tests' process `Code/Trips.cs`). Or an `[Action]` on one action - a new row `DataCode.SaveNew`, the read row
  `SaveUpdate`, and the 2026-11-28 per-action process row `SaveProcessRow`, no longer offered on screen but still running in
  processes that have it; FrontEnd/CLAUDE.md "Data panel"; what is written to a business table, and when, is visible code
  the developer owns: the product never copies form data to a table by itself, user decisions 2026-11-28 and 2026-12-01; an
  action's own code skeleton `Saves/On<Step><Action>.cs` from the Flow designer's action tab ⚡, its menu's "Code…" or its
  panel, `POST Design/Actions/{id}/Code[/Open]`, `IProcessCodeWriter.WriteActionCode` / `FindActionCode`,
  `FlowActionDto.HasCode` / `CodeFile`; the text is `WebApp.API/Extensions/FlowCode.Action`: with a record file in `Saves/`
  (`DataCode.RecordTableOf`, either shape; several: the first by name, the developer changes the name) it comes ready - the
  row opened, a hint line (`// e.g. leave.IsAccepted = true;` from the table class's first yes/no property not
  `IsDeleted`/`IsActive`, `FlowCode.FlagColumn`; else "// Set its columns here."), an empty line, and **where the step's
  Post-work saves the row** (`StepCode.SavesRow`; `FlowCode.ActionRow.PostWork`) the line `DataCode.PostWorkSaves` (`// The
  step's Post-work (Steps/OnStartExit.cs) saves the Leave row after this code, with the step's fields.`) - no save: one row per
  press, the record file brought to share it first (`RecordCode.Share`; refused, nothing written, when it cannot be) -, else
  the save `DataCode.ActionSaveLine` (`is StepResult notSaved) return ActionResult.Reject(notSaved.Message!);`, the first
  shape `is string notSaved) return ActionResult.Reject(notSaved);` - which `UpgradeRecord` turns into the present one with
  the rest). Nothing an action sets is ever lost: when a step's Post-work starts saving the row (`WritePostWork` adds lines),
  its actions' save lines still as written become `PostWorkSaves` (`FlowCode.SavedByPostWork`; the old line
  `FlowCode.RowNotThereYet` goes; a save changed by hand stays - saving twice in a press is harmless, an update), and a block
  whose last field's line goes stays while an action file of the step names `<Table>Record.Open(` (`StepCode.Remove`
  `keepBlock`). Without a record file the plain skeleton with its how-to comment. Tests `Rules/FlowCodeTests`,
  `Rules/StepCodeTests`, `Rules/RecordCodeTests`, `Features/Engine/PostWorkRowTests` (Trips: Send sets the outcome on the row
  Start's Post-work makes, Close is the untouched code, Done of both shapes),
  command `Commands/`, table `Models/`. **Arriving action** `IFlowContext.ArrivedBy`
  (SDK 1.10; null on the first step): single place `Engine/Arrival.cs`, derived from the path that opened the row and the
  source row's action (no column), walks back over automatic paths; the engine and the page rules
  (`PageSubject.Arrival`) see the same value, when a step is shown and when its action is taken (`WorkflowEngine.TakeAsync`
  gives the page rules the row's arrival from the rows it read; until 2026-11-25 it was null there, so a field the rules
  showed only after an arrival was dropped - test `Features/PageDesign/ArrivedByTests`).
  In the designer a code row is always visible under the card: "⚡ Pre-work" on the left (the step's enter code), "⚡
  Post-work" on the right (its exit code) — the words since 2026-10-29 (user: what each one is, at a glance; they were "On
  enter" / "On exit")
  (Sally, 2026-10-04; solid cobalt = running, dashed border = written/not compiled, grey = none; click = first a
  confirmation dialog `#code-dialog` (what, where, which editor), then write/open; in the request flow only a small ⚡
  next to the title - an action's code counts too since 2026-12-02 (`InstanceFlowService` fills `FlowActionDto.HasCode`);
  `FlowNodeDto.HasEnterCode/EnterCodeFile`, endpoint `POST Design/Steps/{id}/Code/{enter|exit}`), and a
  "Code" row in the step panel; the action panel has one too (2026-12-01: the action's own `[Action]`, `Saves/On<Step><Action>.cs`,
  the same `#code-dialog`; a file already binding the action opens instead), and since 2026-12-02 each action tab has its own
  ⚡ button and its menu "Code…" (FrontEnd/CLAUDE.md `<bpm-flow>`); the page designer's step picker gets the running code's
  states (`catalog.HasStepCode` / `HasActionCode`, no file read). Two tabs stuck to the bottom edge of the Task card (Sally, 2026-10-07; the inline
  "· 👁 N" was removed): **👁** watchers and **⏱** timer — always visible, solid cobalt + count/duration when set
  (`👁 2`, `⏱ 24h`), grey otherwise; on hover they say what they're for; click/Enter = the `step-setting` event, the step
  is selected and the setting in the panel gets focus (`openStepSetting`). In the panel under Watchers a **Timer**
  (Sally): when absent only "+ Add timer"; when open a single sentence "If nobody acts within [h] h [min] min [of clock
  time | of working time], take [action]" (what it counts: `TimerCounts`, 2026-11-15 - working time is the business
  calendar's, below) + presets (1 h … 1 week), not saved until an action is chosen, "Remove timer"; the duration is hours +
  minutes (user decision 2026-10-07: not days; no seconds — the smallest unit is a minute, column `TimerMinutes`, the
  runner checks every minute), its text in one place `dom.ts` → `durationText` ("24h", "1h 30m").
  Runner (2026-10-07): `WebApp.API/Extensions/TimerRunner` (BackgroundService, in every environment, interval
  `Timers:IntervalSeconds` default 60; also runs scheduled starts) → `Engine/StepTimers` (`IStepTimers.DueAsync` waiting
  steps whose time is up, `RecordProblemAsync`) → the engine's `IWorkflowEngine.TimerActAsync` (the same path as a
  person's action, `TakeAsync`; the Timer actor; in process code `Context.Actor` = "Timer", `StepTimer.Person`; no
  values are sent, validation still runs). Result Conflict = retry later (done meanwhile, code not running, someone did it
  at the same time), any other error = write it to `TimerProblem` and never retry. An EF concurrency token keeps the same
  task from being taken twice (`WorkflowStep.Workflowstepactionid` `IsConcurrencyToken`; `UnitOfWork` turns
  `DbUpdateConcurrencyException` into `ConcurrentChangeException`; the engine says "Someone else has just done this
  task."). It isn't named `Dto`: in this project `Dto` means API contract. The name `request.Form` in the SDK is contract
  and doesn't change.
  **Calls on one running process run one after another** (2026-11-11): act, timer act and cancel take the process's lock
  (`IAppLocks`, `instance:<id>`) at the start of the engine's transaction and read its rows, form and status after it - two
  actions on the last tasks of parallel branches, or an action and a cancel, no longer both work from the old state (the
  process stayed Running with no task, one form overwrote the other); a task taken meanwhile answers 409. A cancel takes a
  parent's lock before its sub-processes', an action only its own (the sub-processes it starts are new), so no two calls
  wait for each other in a circle.
  **Processes' business logic belongs to the customer:** the product is the core + SDK on which other companies write
  hundreds of processes themselves; a core update must not break those processes. Don't add or change
  conditions/handlers/validation/defaults in `App.Processes` unless the user asks (if a new SDK feature needs an example,
  ask for the rule); only do format migrations on processes built in the designer.
  **Process code runs as saved (2026-10-03):** on the development machine `WebApp.API/Extensions/LiveProcessCode`
  watches the `App.Processes` folder; when a `.cs` or a `Migrations/*.sql` changes (written by the designer or saved in
  an editor) it compiles all process code in memory with Roslyn inside the API itself, takes it over via
  `IProcessCatalog.Use` and updates the process tables — no restart, no Visual Studio/VS Code build needed. On a compile
  error the last working code keeps running, and the error shows with its line via `IProcessCodeState.ErrorsFor` → DTO
  `CodeErrors` in the strip at the top of the designer, page designer, start and task pages (`<bpm-code-state>`; while
  compiling it polls `GET api/Processes/{id}/Code` itself and says so in bold after a turning ring with an amber edge -
  `is-compiling`, still under `prefers-reduced-motion`, owner's request 2026-12-01 -, and when done says "compiled and
  running" and goes away). On a
  customer server (outside Development) the compiled `App.Processes.dll` runs and the strip never appears. **The sample
  process** (2026-12-24, owner's decision) is `App.Processes/LeaveRequest` + its design `db/sample-leave-request.sql` (fixed
  GUIDs): the leave request of `docs/processes/example-leave-request.md` with a Result step and a page of its own look
  (`page.css`, a calendar in `page.js`, a component). A first install brings it, an update never does; test
  `Features/Engine/SampleLeaveRequestTests` (skipped where it is not installed, so it names the code by Ids, never by types).
  Other test processes are built in the designer.
- Service and repository registrations are **manual**: `App.Application/Extensions/ServiceExtensions.AddServices` and
  `App.Persistence/Extensions/RepositoryExtensions.AddRepositories`. A new service not added there gives a DI error.
  Validators, on the other hand, are found automatically by assembly scanning. There is no AutoMapper (removed 2026-10-30): a
  scaffold service maps with its feature's `<Entity>Mapping` (`ToXDto()`, `ToEntity()`, `ApplyTo(row)`), written by hand.
- **Read caches (performance review, 2026-10-29):** what every request read again is one shared copy —
  `Features/Caching/SharedCopies.cs`: the organization (`IOrganizationRows`: people, positions, departments — read by
  `AssigneeResolver`, `PermissionResolver`, `ChannelAccess`), the open tasks (`OpenTasksCopy`, behind
  `IWorkflowStepRepository.GetOpenStepsAsync`: Home and the badges) and each saved version's parsed content
  (`ParsedVersions`, a version never changes; only the most recently used `Cache:Versions` — 200 — are kept, the others
  are parsed again from their row: before the memory tests, 2026-11-05, every version ever opened stayed until the API
  stopped). A copy is read again when a save changed its area — the persistence layer's
  `DataChangeInterceptor` tells `IDataChanges` after the save and again at its transaction's commit or rollback — or after
  its age (1 min / 30 s; with several servers the age is the only signal). **A request inside a transaction reads its own
  rows** and never waits for or fills a copy (found by the tests, 2026-11-03: it filled the copy with changes that were then
  rolled back, and on SQL Server it waited for the copy while the request filling it waited for its locks — a 30 s
  timeout); `IUnitOfWork.InTransaction` tells it, and a transaction disposed without commit is rolled back out loud
  (`ProcessDataStore.Transaction`) so the interceptor hears it. **Its rows are shared between requests: only
  read them**, never change, attach or save them; a screen that edits reads its own rows. A write that bypasses
  `SaveChanges` (`ExecuteUpdate`) is not told — fine for columns the copies do not show. A person's picture link is made
  once per file (`FileLinks`), so the browser keeps the picture. EF's SQL log is `Warning` (`appsettings.Development.json`,
  `release/setup/appsettings.json`): logging every command slowed every request.
- **Pitfall:** `GenericRepository.Where/GetAll` return **`AsNoTracking`**; a change made on a row read that way isn't
  written on `SaveChanges` — call `repo.Update(entity)` after changing it (`Delete` is enough for deletion). This is why
  step mode changes and deactivating table columns were silently lost (2026-10-01).
- **Several databases (user decision 2026-11-02, replacing "PostgreSQL later" of 2026-10-13):** the customer installs SQL
  Server or PostgreSQL and picks it with `Database:Engine`; another database can be added later. Everything that differs
  between them is one class per database, `App.Persistence/Engines/<Name>/` (`DatabaseEngine`: EF's provider, the lock,
  the two full-text searches, the process tables' column types, a few literals); the rest of the code doesn't know which
  one runs. Reads and writes go through EF Core; the little SQL still written by hand (`ProcessDataStore`,
  `ProductTables`, `AuditLogStore`, `ProjectTicketRepository`) is written **once for every database**: names in double
  quotes (`"Users"."Email"`, never `[ ]` or `dbo.`), `CONCAT` / `COALESCE` / `OFFSET 0 ROWS FETCH NEXT 1 ROWS ONLY`
  (never `+` / `ISNULL` / `TOP`), yes/no compared with `'0'` / `'1'`, the catalog from `INFORMATION_SCHEMA`; what
  can't be written so is a member of the engine; an update that joins is a `MERGE` (both have it, their `UPDATE ... FROM`
  differ — `ProjectTicketRepository.RenumberAsync`). Ids are generated in the application. Constraint and index names stay
  within 63 characters (PostgreSQL). **A unique index counts empty values as equal on both** (2026-11-06,
  `PostgreSqlEngine.ConfigureModel`: every unique index with a nullable column is `NULLS NOT DISTINCT`, as SQL Server always
  was - before it, PostgreSQL let a second general rule of a code, two company workflows of one name and two top-level fields
  of one code through; an index that holds the key is left as it is); an index meant for several empty values says so with
  its filter (`[X] IS NOT NULL`). At start (`DatabaseSetup`) the engine's `BeforeMigrations` makes a missing database
  itself, on the server's own database, so EF never logs a failed connection (SQL Server's probe is not pooled: the pool
  would keep the failure), and on SQL Server turns on `READ_COMMITTED_SNAPSHOT` once (readers don't wait for writers, as
  on PostgreSQL; without it people working at the same time deadlocked — found by the tests, 2026-11-03; it rolls back
  other connections' open work that one time, and only warns without the right); PostgreSQL checks 18+ and UTF8 and
  refuses a database with tables but no migration record.
  Run and compared on both (README "To do" 23, 2026-11-03).
- Services return `ServiceResult<T>` (`Success` / `Fail` / `SuccessAsCreated`); the HTTP status code comes from
  `ServiceResult.Status` (not written to JSON). Controllers derive from `CustomBaseController`, use the `api/[controller]`
  route and only call `CreateActionResult(await service...)`. An invalid request (a validator's rule, a value that does
  not bind) is refused in the same envelope by `FluentValidationFilter` (400, `errorMessage`); `[ApiController]`'s own
  ProblemDetails answer is switched off (`SuppressModelStateInvalidFilter`, 2026-11-15: the pages read only the envelope).
- Namespaces don't match the folders one to one (left over from the scaffold): `App.Services.Extensions`,
  `CleanApp.API.*`, `App.Repositories`. In a new file copy the neighbouring file's namespace.
- **Audit log (user decision 2026-10-07, migration 0031):** every administrative change goes to `AuditLogs` (ActorId →
  Actors, CreatedAt `datetime2(3)` — one save = the same instant, TableName, RowId, Operation Added/Modified/Deleted,
  Changes `{"Column": [old, new]}`). The single writer is
  `App.Persistence/Interceptors/AuditDbContextInterceptor` (it used to be dead code; it writes in the same `SaveChanges`,
  and if the change is rolled back the record goes too): audited tables are process design (`Template*`), lists
  (`Assignments`/`Assignees`), `Permissions`, `Departments`/`Positions`/`Users`, `Delegations`; running processes and
  background jobs aren't written; `PasswordHash`, a version's `Content`, `CreatedAt`/`UpdatedAt` aren't written; values
  as they are (no masking). The person is only the request's `ICurrentUser` (the interceptor gets it via
  `AddDbContext((provider, options) …)`). Immutable: the trigger `TR_AuditLogs_NoUpdate` rejects UPDATE; deletion only
  by the retention period (`Audit:RetentionDays`, no deletion without the setting; `TimerRunner` every round). Reading
  `IAuditLogStore` = `App.Persistence/Audit/AuditLogStore` (records grouped; row and reference names read live — a name
  expression per table `NameOf`), screen service `Features/Audit/AuditService` (area/kind in one place `AuditAreas`;
  column names `Known`, columns that show Ids `Points`), `GET api/Audit?take&area&person`
  (`[RequirePage(AppPages.Audit)]`, admin). Screen Administration → **Audit log** (`audit.html`, Sally): a card per record
  (time, person — click = only theirs), rows: kind badge + today's name + added/changed/removed, fields "old → new"; area
  chips, how many. `IAuditEntity` was deleted; `UpdatedAt` lives in the row's own table (the root `CLAUDE.md` → "A row's
  own timestamps").

## Process data and product tables (SDK)

- **Process data (SDK 1.2):** a `[DataModel("<guid>")]` class (in the process's namespace, `Guid Id`) → a
  `process.<Process>_<Model>` table; at API startup (`StartupChecks` → `IProcessDataStore.EnsureTablesAsync`, in every
  environment) it is created/extended by adding only, registered in `process.DataModels`. The rule is in one place:
  `Features/Processes/DataModels.cs` (type mapping, discovery), the implementation
  `App.Persistence/ProcessData/ProcessDataStore.cs` (ADO over the AppDbContext connection). Writing: path condition,
  action handler and `[Command]` (the engine's/call's `BeginAsync` transaction; `SaveChanges` in the same transaction;
  error/Fail = none of it stays); page rules only read.
  **SDK 1.7 (2026-10-02):** a relation `Guid ...Id` + `[References(typeof(X))]` = a real FK (the target is a model of
  the same process, of another process or of a module - 2026-12-06 -, or `App.Sdk.Tables`), many-to-many is an explicit link model + `[Unique(a, b)]`; `[MaxLength]`,
  `[Precision]`, `[Index]`, `[Unique]`, `[Required]`, `[DefaultValue]`; NULL from the C# type.
  **Written as in EF (SDK 1.17, user decision 2026-11-27: "it must work as EF Core normally does"):** a navigation to
  another model (own, another process's or a shared module's) or a list of one (own only: a list of another owner's model is a
  problem saying to read its rows with a query) is never a column; its key column is found in one place,
  `DataModels.Find` → `Relate` / `RelateList` (`[ForeignKey]`, `<Navigation>Id`, `<Model>Id`, the one `[References]`
  column; a list's other side: the one relation back, `[InverseProperty]`, or the listed model's `<Model>Id` column;
  `[NotMapped]` skipped) and lands in `DataReference.Navigation` / `.Inverse` and `DataModelInfo.Navigations`; a
  navigation to a product table is a problem pointing to `[References]`. **Reading goes through EF:**
  `ProcessQueries` (scoped) holds one `ProcessDataContext` per request on the AppDbContext's connection (`DatabaseEngine.UseConnection`)
  and its current transaction (a command interceptor), mapped by `ProcessModelMap.Map` (tables from `process.DataModels`,
  the engine's column types, enums by name, `OnDelete(Restrict)`, everything else ignored; EF caches one model per
  set of types and tables, `ProcessModelCacheKey`; never in EF's migrations). `Context.Data.Query<T>()` is its
  `Set<T>().AsNoTracking()` and `ProductTables` reads the product tables on the same context (so one query joins both;
  when the mapping fails it logs and the product tables read on AppDbContext). `Include` is the SDK's
  (`App.Sdk.DataQueries`, an internal hook `ProcessDataContext.ConnectIncludes` sets at start; `InternalsVisibleTo
  App.Persistence`), so process code never references EF. **Writing stays ADO** (`DataSet<T>.Write`): a set navigation
  fills its key column; a related row its table lacks (by Id) is added - a navigation's before the row, a list's after it,
  pointing to it - one it has is only pointed to; `Remove` is refused, naming the model and column, while any available
  model's row points to it (no cascade, user decision 2026-11-27). Tests: `Rules/DataRelationRuleTests`,
  `Features/Engine/DataRelationTests` (the tests' process `Code/Leaves.cs`).
  **What the making of the tables could not do is kept, not only logged (user request 2026-11-27):** `EnsureTablesAsync`'s
  `Report` tells a line that did something (`Did`) from one the code's author must act on (`Warn`, by model GUID or by owner
  for a migration) and replaces the singleton `IProcessDataWarnings` after each run (start, each compile); the page
  designer shows them per table (`ProcessTableDto.Warnings`, `PageDesignDto.DataWarnings`). A column's NULL is compared too
  (`INFORMATION_SCHEMA.COLUMNS.IS_NULLABLE`: a change of `[Required]` or of "?" is a warning, never changed by itself), and an
  extra NOT NULL column says new rows are refused. **"Edit table…"** (owner's request 2026-12-02, replacing "Add column…"
  and "Add migration…": "we would do every operation from there; then a migration is not needed either"; docs
  `data-tables.md` "Edit table") - `PageDesignerService.CheckTableEditAsync` / `EditTableAsync` (`Features/PageDesigner/TableEdit.cs`,
  `POST PageDesign/{id}/Tables/{table}/Edit[/Check]`, `EditTableRequest` - every compiled column by `Was`, the new ones
  without, `Confirmed` - and `TableEditDto`: a sentence per change, `Confirm` (values lost), `CodeToChange`, `Files`): only
  this process's own compiled tables, only while its code compiles and runs as written (`IProcessCodeState`), the class in the
  folder. Added columns as "+ New table" (`CheckColumns`, `TableCode.Property`); a rename (not to another column's name now,
  not only capitals; a navigation's or list's key found by its name keeps it), a change - type only Number → Decimal
  (`TableCode.TypeOf`), required only with no empty row, a text shorter only with no longer value, no limit only without an
  index, another target only while the column holds no Id, never a navigation's or list's key - and a removal (not a
  navigation's or list's key, not in a multi-column `[Unique]`; the values lost confirmed) are checked on this database
  (`IProcessDataStore.FactsAsync`). Saving writes, at once, through `IProcessCodeWriter.EditTableCode` (`TableCodeEdit`;
  `ProcessCodeFileWriter` → `ModelCode.Edit` / `AddProperties`: Roslyn, one small change at a time - rename with the
  `nameof()`/names in the class's attributes, type and "?", `[MaxLength]`, `[References]`, `[Required]`, a text's `= ""`,
  removal with the comment above - the file's line ends and byte order mark kept): the class first, the designer's lines that
  use a changed column while as written (`LineEdit`: a Post-work line follows a rename and a new shape -
  `DataCode.PostWorkLine` by name/type/NULL, `PostWorkWrite.Text` -, the record file's check `DataCode.RequiredCheck(column,
  type, ...)` / `IsChecked` and reminder, a per-action Saves/ line `DataCode.SaveLineOf` on a rename), then the migration
  pair `Migrations/NNNN_<Table><Column>Renamed|Removed|Changed` / `<Table>Edited`.`sqlserver|postgresql.sql` (no file when
  only columns or a reference are added); afterwards `WritePostWork` takes a removed column's Post-work lines out (empty
  block whole) and `AddRecordCheck` gives a column made required its check. Every other use of a renamed or removed
  property - bound by the compiler over the whole process code (`ModelUses`, `LiveProcessCode.References` /
  `ImplicitUsings`), and a `Set<Model>().Where("...")` condition naming it - is listed before ("file:line") and comes back as
  `PageDesignDto.CodeToFix`. The SQL: `App.Persistence/ProcessData/TableEditSql` (`IProcessDataStore.TableEditScripts`):
  removals, then renames, then changes by the new name; each only where the column is still as it was (SQL Server
  `COL_LENGTH`, PostgreSQL `information_schema` in a `DO` block / `IF EXISTS`), so a database just made from the class has
  nothing to change; a rename drops the empty column the first pass added under the new name (its default, key, indexes on
  SQL Server) and renames the column and its key, default and indexes (`DataModels.ConstraintName`, followed through the
  changes); SQL Server drops a column's key, indexes and default before it drops or alters it, and the third pass makes the
  key and indexes again; the column types the engine's (`DatabaseEngine.ColumnType(ColumnShape)`, `Collate`, `TextLength`).
  Tests: `Rules/ModelCodeTests`, `Rules/TableEditSqlTests`, `Features/PageDesign/TableEditTests` (the rename, the refusals,
  and the migration run on a table of the old shape with rows and on one made new - `Code/TableEdits.cs`, Before/After),
  `Features/PageDesign/TableWarningTests`. Startup has three passes
  (`EnsureTablesAsync`): tables/columns → the process's migration files (`<Process>/Migrations/*.sql`,
  `EmbeddedResource`, once, `process.DataMigrations`) → FKs/indexes; an owner whose migrations ran has its tables looked at
  again before the third pass (2026-12-02: what a file renamed or dropped is no longer a warning; a column it dropped that
  the class has is added again); the rule in one place `DataModels`
  (`Column`, `Find`, `Migrations`, `ConstraintName`). A migration file may be written for one database
  (`0013_x.sqlserver.sql`, `0013_x.postgresql.sql`; 2026-11-02): that database runs its own in place of a plain one, a
  name with only another database's file isn't its migration, a plain `.sql` runs everywhere (the customer's, written
  for the database they installed); the record keeps the plain name (`ProcessDataStore.ForThisDatabase`). The SQL the
  store writes is the same for every database (quoted names, `INFORMATION_SCHEMA`); the column types are the engine's
  (`DatabaseEngine.ColumnType`). A condition process code writes (`set.Where("ItemId = @item")`) gets the model's column
  names quoted, so it reads the same on PostgreSQL. Test: open a temporary API from its own output on another port
  (`--urls https://localhost:7399`), read the startup log, try it with a command, then delete the tables/records.
  **The developer is left as free as possible** (user rule): writing/reading is their decision, the core only protects
  consistency and permissions. `proc` is a reserved word in T-SQL — the schema is `process`.
  **SDK 1.14 (2026-10-08):** shared data module — an empty class marked `[DataModule("<guid>")]` in a folder + the
  `[DataModel]`s in that namespace become `process.<Model>` (without prefix: `process.Item`, `process.Stock`; user
  decision 2026-10-11 — the processes' own tables stay `<Process>_<Model>`; if two modules want the same table both are
  broken, the names `DataModels`/`DataMigrations` are forbidden; rule `DataModels.Find`, and since a table is tracked by
  GUID a rename is done with the module's migration); every process gives them `[References]` and reads/writes them with
  `Query/Set` (`CompiledProcess.SharedModels`); the module is set up first, its migrations go into
  `process.DataMigrations` with the module GUID (column name `TemplateWorkflowId`, no FK); a broken module makes the
  processes bound to it unavailable. An enum column is selected in `Query<T>` with `CASE name → number` (EF takes the enum
  of a temporary type for a number). `IProcessData.Lock(key)` (`sp_getapplock`, for the transaction, one namespace for all
  processes), `IFlowContext.RunStepId` (the running step row; bind data to it instead of copying who/when). On start the
  request + the Start row are saved **before** the process code (same transaction; so FKs can be given), later rows are
  added explicitly, like `TakeAsync`.
  **Another process's tables (owner's decision 2026-12-06, replacing 2026-12-05's "Shared table" / "Share this table…" - moving a
  class into a module failed whenever it named a type of its process, as the owner's `LeaveTypes.leaves`; docs `data-tables.md`
  "Using another process's table"; no SDK or schema change):** a table stays in the process that made it (`process.<Owner>_<Model>`,
  its rows, its class with its navigations and lists to its own models) and any other process reads and writes it. The runtime:
  `ProcessCatalog.Load` finds each process's models knowing every other process's `[DataModel]` types (those in a `[Process]`
  class's namespace; `DataModels.Find(..., others)`: a reference or a navigation to one is a relation, a list of one is a problem
  - "read its rows with a query"); after all are compiled, a process whose models point to a model no process without problems
  has gets the problem "It uses X of the process Y, whose code has problems: ..." (again until nothing changes), so a table is
  never left unmapped under a process that runs; then `CompiledProcess.ProcessModels` - one list for every process of the
  assembly - holds every process's models without problems. `ProcessDataStore.Data.ModelOf`: own, then `SharedModels`, then
  `ProcessModels`; a table of a process with problems is refused naming it and its problem (`ProcessQueries.OwnerOf`). EF already
  maps every healthy process's models in one context (`ProcessQueries.Models`), so a navigation of the owner's class (the
  owner's `List<Leave>`) is mapped when another process loads it; writes, locks, the transaction, `Remove`'s refusal (every
  model's references) and the keys (`EnsureKeysAsync`, the target's table by its GUID, after all tables are made) are the same
  store's. The page designer: `DataCatalog.For(process, modules, others)` adds the other processes' tables (the processes with
  a design not deleted and code without problems, `PageDesignerService.OtherProcesses`; `DataTableInfo.Process` - the owner's
  name -, `IsModel`, `Query` / `TypeName` by the full name `global::App.Processes.<Folder>.<Class>`) after the own ones, only
  while the class name is no other table's there (own, module, product, or two other processes': the designer and its code -
  `Saves/<Table>Record.cs`, `// bpm:fields <Table>`, `LookupCode`'s last name - tell a table by its class name);
  `DataTableDto.Process`; the sources show them in an "Other processes" group as "<Process> › <Table>" (FrontEnd/CLAUDE.md
  "Data panel"). `PrepareWrite` takes one only with `OpenedBy` (the record chosen in a Dropdown), as a module's
  (`PageDesignerService.ModelOf`); "+ New table" / Edit table point a column to own, module and product tables only
  (`OtherTables`). **Who uses a table** - one rule, `DataCatalog.UsersOf(owner, processes, code)`: the processes whose models
  point to it and, where code is written, those with a file naming its class (`IProcessCodeWriter.TableUsers` →
  `ModelUses.Named`: the full name, from `global::` too, a part of it ending in the class, or the bare name with `using <its
  namespace>;`, by the C# parser; a file is the process's whose `[Process("<Id>")]` folder holds it, the owner's folder never
  read) - gives `ProcessTableDto.UsedBy` (names), refuses deleting the owner (`TemplateWorkflowService.DeleteAsync`, the
  product's one process delete, `DELETE api/TemplateWorkflows/{id}`: '"X" is not deleted: other processes use its tables - T by P.
  Change their code first.'), and gives Edit table the other processes whose designer lines follow (`UserDesignsAsync`: not
  one with an own table of that name; `DesignerLines` on each, their Post-work removals and record checks after the class -
  `TableEditPlan.Others`; their other lines are listed by `ModelUses` over the whole code, as the owner's). Removed with it:
  `AddTableRequest.Shared`, `POST PageDesign/{id}/Tables/{table}/Share`, `PageDesignDto.UsingsAdded`, `ShareCode`,
  `IProcessCodeWriter.SharedModule` / `WriteSharedTable` / `ShareTable`, `TableCode.WriteShared` / `Module`. Tests
  `Rules/OtherProcessTableRuleTests` (the catalog compiled in memory: a broken owner, its users), `Rules/OpenedRecordCodeTests`
  (the code for another process's table compiles), `Features/Engine/OtherProcessTableTests` (the tests' `Code/OtherTables.cs` on
  `Code/Leaves.cs`' `LeaveKind`, both databases), `Features/PageDesign/OtherProcessTableDesignTests`.
  A `[DataList("<guid>", "Title", Columns, Labels, Filters)]` method with a command signature = a list page in the menu,
  in its process's group (`data.html?list=`, `DataListService`, `GET api/DataLists/{id}?filter&q&parent`,
  `MeDto.Lists`); the visibility rule in one place `DataListService.OpensAsync`: whoever can start the process + admin; a
  row opens in place with `hasChildren` (`<bpm-tree>`, also on the process page as `<bpm-tree command>`).
  **Row buttons (2026-10-09):** on the list's method
  `[RowAction(typeof(TargetProcess), "Count", Fill = "Counts.ItemCode=Code", When = "HasChildren")]` = going from a report to work: the button on the row opens the target process's start form pre-filled
  (`task.html?template=&fill=`; `Fill` uses the target form's property names, a table column as `Table.Column`; the
  catalog resolves them to GUIDs: `ListAction`/`ListFill`). The same attribute also works on a report's `[Command]`
  (`CompiledProcess.CommandActions`, by command name): the start form gives it as `StartFormDto.RowActions[command]`,
  `<bpm-tree command>` draws it (`PageModel.rowActions`). Only those who can start the target see the button — the rule
  in one place `IProcessStartService.RowButtonsAsync` (list page and report); the address from a row in one place
  `tree.ts` → `rowLinks`. The button's colour is design, not code (user, 2026-10-09): every button is
  `.tree-link[data-action="<label>"]`, colour `--row-action` / `--row-action-ink` (cobalt otherwise) — the page's CSS
  provides it; there is no picker in the designer yet (the user will build it). The page designer draws `<bpm-tree>` like
  `<bpm-list>` ("Tree · command").
  **`<bpm-diagram command empty>` (Sally, 2026-10-09):** draws the single node the command returns
  (`{ id, title, text, badge, children }`, null = the empty text) as a top-down tree inside `<bpm-zoom-view>`
  (− / % / + / Fit, Fit on open); the root navy, nodes with children banded, leaves plain; childless siblings in one
  column. A drawing **separate** from the organization chart (user: its design will change separately): its own classes
  (`diagram-*`) and tokens (`--diagram-*`). A node opens the command's first `[RowAction]`; it is redrawn when a value on
  the page changes. A node can have an image (`image`, FileRef) and number rows (`facts`: label, value, muted, strong —
  which one is muted/bold is the backend's call). Since 2026-11-25 no package page uses it (it stays a product piece): an
  item's structure is the Stock report's row ▸ (its default recipe's parts, each with its own numbers and ▸), an order's
  is its own page ("Parts taken for this order"); the Item page's and the Production report's "Structure" and the module's
  `ItemTree` were removed. When a production is submitted the order's list is written (`StockBook.StartProduction`:
  recipe × quantity with each line's scrap and the recipe's loss, down to the lowest level, each part's total rounded up
  to its unit once - `PartsFor`, 2026-11-24 - → `ProductionItemPart`; a part may go as a chosen alternate,
  `StartProduction(items, instead)` → `ReplacesItemId`; the parts are taken from `Ready`, rejected if there aren't enough;
  the list doesn't change afterwards); production happens in one go: Done → `StockBook.Produce` / `FinishProduction` puts
  the product on the shelf (the logged good pieces when the runs counted any, else the quantity ordered -
  `ProductionLogBook.MadeAtDone`, the lead's working answer to question 10, not yet the owner's; sub-assemblies are made
  inside the production), Cancel - its step, or an administrator's cancel through the process's `[Cancelled]` code →
  `StockBook.Cancel` / `CancelProduction` returns the list to the shelf; both close the runs still open; reserved
  (`Reserved`) isn't stored, it is the list of the open (Running) orders (`StockBook.ReservedOf`, module migration 0016;
  until 2026-11-24 an administrator's cancel stayed reserved for ever). If a `<bpm-tree>` row has `processNo`, the first cell is an `instance.html?no=` link. In the designer
  "Diagram · command".
  **Lookup fills tables too (2026-10-09):** `LookupItem.Fill(f => f.Table, List<Row>)` →
  `FormValues.TrySet(field, value, fields)` stores the rows with column GUIDs (`NormalizeRows`, same as `[Defaults]`);
  before, filling a table was silently skipped. Item: choosing a code fills the whole card as saved, every table included
  (`ItemCard/Fields/ItemCodeChoices` → `CardRows`; saved = what is shown, a row isn't deleted without being seen).
  Filling happens in the backend: `GetStartFormAsync(fill)` only into editable fields, a value that doesn't fit is
  skipped; if the filled field has a `[Lookup]`, the matching option counts as chosen (`IPageRules.ChooseAsync`: its
  value and what it brings along, e.g. the Item card's name and images). The frontend only copies the row's value into the
  address (`tree.ts` → `rowLinks`).
  **Inventory and trade package** (README "To do" 15): module `App.Processes/Inventory` (tables without prefix
  since 2026-10-11: Item, **ItemRecipe + ItemRecipeLine** (recipes; user decision 2026-10-23, module migration 0016: an
  item has several recipes, exactly one default; the lines are the old `ItemComponent`, `ParentItemId` removed; a
  sub-assembly opens from its default recipe; the list sent to production is `ProductionItemPart` — a recipe part or its
  alternate, `ReplacesItemId`, quantity — fixed once sent, no link to the recipe; `ProductionItem.ItemRecipeId` (any of
  the item's recipes in use, `StockBook.RecipesOf`); choosing alternates is `StockBook.AlternatesOf` +
  `StartProduction(items, instead)` (Produce's "Alternates chosen"); an item's recipes are written as a whole by
  `StockBook.SetRecipes(item, RecipeSpec[])` (the Item card's Recipes: matched by name, one taken off removed from use, the
  default changed first; `SetComponents` writes the default one's lines only) with the one loop rule `StockBook.IsInside`
  (nothing inside itself through any recipe in use, at any depth); module migration 0018: `ItemRecipeLine.ScrapPercent`,
  `ItemRecipe.LossPercent` — `DECIMAL(5,2)` — and `ItemRecipe.StandardSeconds` — `DECIMAL(19,6)`, the cycle time of one
  unit —, NULL = not given; scrap and loss are read when a production is sent (`StockBook.PartsFor`, the share lost of
  what goes in: pieces × per piece ÷ (1 − scrap%) ÷ (1 − loss%), rounded up to the part's unit once for the order); `SetRecipes` / `SetComponents` update a line as it was read, otherwise
  these columns would be wiped), ItemAlternate (alternates, Item ↔ Item many-to-many; user decision 2026-10-16, module
  migration 0014: Alternate can be used instead of Item, `IsTwoWay` on by default = each can replace the other; a pair is
  a single row — (B, A) isn't added, the code that writes it guards this —; alternates don't propagate: A–B + B–C ≠ A–C;
  bound to the card, not to the recipe; written by the Item card (`ItemCard/ItemCardRules` → `AlternateRows.Plan`), read
  by `StockBook.AlternatesOf`; an alternate goes only in the same unit as its part - no unit is converted), Warehouse + Stock (numbers per item per warehouse;
  below), Purchase + PurchaseLine, Sale + SaleLine, Production + ProductionItem (production ↔ item many-to-many; 0010's
  `Ready` + `InProcess` removed in 0021) + **ProductionLog** (production log; user decision 2026-10-26, module migration
  0021: who, from when to when, how many good + how many scrap, that day's target `StandardSeconds` written to the row from
  the recipe; `EndedAt` NULL = ongoing; performance = (good + scrap) × target ÷ time, a ratio of totals, not stored;
  single gate `ProductionLogBook` Start/Finish, `CloseOpen` when the production ends (an open run keeps no count; one
  started that very second is removed), `RunsOf`; one run of an item at a time - `Start` refuses while one is open and
  `FinishOpen(item, good, scrap)` ends it, both under the item's lock, `OpenRunOf`; stock still at Done; Produce's
  Production step records the runs with its Start run / Finish run commands) +
  ProductionRelation (production ↔ production many-to-many: Parent/ChildProductionId, module migration 0008; no code uses
  it yet), **UnitOfMeasure** (unit of measure; user decision 2026-10-23, module migration 0017: `Code`/`Name`/`Decimals`
  0–6, every item bound to one `Item.UnitOfMeasureId` — the old text `Item.Unit` removed —; every quantity of an item is
  in its own unit, no unit on lines, no conversion; quantities `DECIMAL(19,6)` — 0009's `INT` is gone —, prices
  `DECIMAL(18,4)`; the decimals rule in one place `UnitOfMeasure.Takes`, in tables `ItemLines.Read`, in one field
  `ItemLines.Quantity`; every form's quantity field is a Decimal field (2026-11-25: Produce's and the orders' too) shown
  with `ItemLines.InUnit` (a number with the unit's decimals) or `ItemLines.Text` / `Signed` (words: "31.250 kg", "+1"),
  the number sent to lists without trailing zeros `ItemLines.Shown`, a table's items by code `ItemLines.ByCode`; money in
  one place `Money`),
  **Brand + ItemLot + ItemLotDelivery** (brand, lot and serial; user decision 2026-10-23,
  module migration 0019: on the card `BrandId`, `Model` — brand + model is one card —, `Tracking` None/Lot/Serial,
  `LotPrefix`, `ShelfLifeDays`; both lot and serial are an `ItemLot` row, a serial = a lot of 1, `Number` unique across
  all items, the system gives prefix + 7 digits, no counter is stored; the step that created it `WorkflowStepId` —
  supplier, order, customer are derived from there, no copy; **stock isn't kept lot by lot**, choosing a lot isn't
  required — `ProductionItemPart.ItemLotId` NULL = not chosen, a composite FK guarantees the lot belongs to that item;
  only `StockBook` writes lots: on receipt `StockBook.Receive(item, quantity, supplierLot, expiresOn)` - with the supplier's
  lot number and the expiry typed on Buy's receiving row, returning the numbers born - and at Done; a Sale's delivery row
  names the serial numbers that leave, `ItemLotDelivery`; lots are not chosen for productions yet), **Repair + RepairFault + RepairPart +
  RepairReason** (repair; user decision 2026-10-23, module migration 0020: `Repair.Id` = the repair process's Id,
  status/who/when are in the process; the product `ItemId` + `ItemLotId`, brought by `CompanyId`, a non-part reason;
  faults one-to-many `RepairFault`, parts taken from the warehouse `RepairPart` — written only by
  `StockBook.UseInRepair`, taken off the shelf —; `WarrantyMonths` on the card, warranty and failure rates are derived; no
  process or form), Company, SupplierItem, ItemFile (ItemImage until 2026-10-26; image / document `Kind`),
  SupplierPrice(+Note) (PurchaseQuote(+Note) until 2026-10-26; the supplier's price per item); moved by module migration
  `0004_tables.sql`; `Stock.Total` and the then single-row `Warehouse` removed in 0005 (the total is computed on screen as
  Ready + Embedded + Reserved; a movement with an empty `ProductionId` is on the shelf); in process code
  `Inventory.Purchase` / `.Sale` / `.Production` with full names — process namespaces of the same name shadow them;
  `StockMovement` removed in 0006 (user decision 2026-10-11: who/when are in the process record;
  `Received`/`Delivered`/`Made` removed in 0007, production in one go; what a production reserves = its sent list,
  `StockBook.PartsFor` when sent); single gate `StockBook`: it writes `Stock` (only `Ready`) in the same transaction, no
  other code writes it; **warehouses (user decision 2026-10-12, module migration 0013):** `Warehouse` (name unique among
  the non-deleted, no code column, exactly one `IsDefault`; the migration opens `Main`; **type** `WarehouseTypeId` →
  `WarehouseType` NOT NULL — user decision 2026-10-23, module migration 0015: main / production / finished goods… a
  separate table, name unique, a type can have several warehouses, the default warehouse's type is `Main`; no behaviour
  by type, don't add any without asking), `Stock` one row per item per warehouse (its own `Id`, `ItemId` + `WarehouseId`
  unique; `Item`/`ItemComponent` unchanged); a `StockBook` works in one warehouse — the default if none is given
  (`new StockBook(context)`), so with one warehouse the package works as before; `Embedded` is computed per warehouse; an
  item's total is the sum of its warehouses, not stored (`StockBook.Totals`: Stock report; the number in a
  warehouse `NumbersOf`, all a warehouse holds `Contents`, an item's Ready per warehouse `WarehouseStock.ReadyByWarehouse`
  / `WhereText`; a book writes only in a warehouse that is there and in use); the Warehouses page (2026-11-25) adds,
  changes and removes warehouses and starts their counts (the default does not move while productions hold parts set
  aside - `RemoveFromUse.DefaultChangeProblem`, they left the default's Ready and a cancel gives them back to the default;
  a warehouse with stock or an open count is not removed - `WarehouseProblem`); no warehouse choice in the order forms and no transfer process —
  don't add them without asking; `ItemLines` the line reader), the processes `ItemCard` (Item), `Quote`, `QuoteNote`
  (Add note to a quote), `Purchase` (Buy), `Sale`, `Production` (Produce), `StockCount` (Count), `CompanyCard` (Company)
  and the reports `StockReport`, `ItemHistory`, `Warehouses`, `ProductionReport`, `PurchaseReport`, `Prices`, `Reorder`
  (Reorder suggestions), `SalesReport`, `Companies`, `Taxes`, `PriceLists` (Price lists) (below, "The pages"; the package has no `[DataList]` left) (a folder name
  can't equal a model name: the namespace shadows the type), its design in `db/package-inventory.sql` (fixed GUIDs; the code is
  bound to them).
  **2026-10-26 (module migrations 0022–0025, user decisions):** the card's master data — `ItemUnitConversion` (another
  unit + factor; quantities still only in the item's unit), `ItemBarcode` (barcode unique, its unit another unit of the
  item), `TaxRate` + `Item.TaxRateId` (the item's default tax; since module migration 0030 the company's own taxes, below
  "Taxes"), `PriceList` + `ItemPrice` (today's sales price; the purchase price is the quote),
  `SupplierItem.LeadTimeDays/MinOrderQuantity`, `ItemReorderLevel` (item + warehouse), weight and dimensions on the card;
  no item group —; `Address` + `Warehouse.AddressId` (addresses in one table), **documents have no warehouse column**,
  moving between warehouses is `StockTransfer` + `StockTransferLine` (`StockBook.Transfer`); `PurchaseReceipt` /
  `SaleDelivery` (a row per receipt / delivery step; the Purchase / Sale code writes them); **`Stock.Embedded` removed** —
  `Stock` stores only `Ready`, Embedded is computed on read from the default recipes (`StockBook.Embedded`), no drift check
  needed.
  **CRM and document groundwork (module migrations 0026–0029, user decisions 2026-10-26):** `Country` (ISO, 249) +
  `Currency` (ISO, USD default, EUR/TRY/CNY; documents `CurrencyId`, the codes in one place `Inventory/Currencies`),
  `Address` + `Region` + `CountryId` (an address row doesn't change), our own company `Company.IsOwnCompany`, on the
  company `TaxOffice`/`Website`/`OwnerUserId`/`PaymentDays` (a single term, its direction from the
  document)/`PriceListId`/`ParentCompanyId`, `Contact` + `CompanyContact` (many-to-many, title, main contact, left),
  `CompanyAddress` (billing / shipping / other); purchase and sale have the same shape — in the header contact, term,
  validity, the other party's number (on sales the addresses, the opportunity), on the lines discount % and the line's tax
  (a percentage until module migration 0030, `TaxRateId` since; on sales the cost), totals aren't stored, a quote = a phase of the process; `PurchaseQuote` → `SupplierPrice`; `Lead`,
  `LeadSource`, `Opportunity`, `OpportunityStage` (Open/Won/Lost), `OpportunityStageChange`, `OpportunityLostReason`;
  `CompanyActivity` + `ActivityType`; composite FKs guarantee that rows belong to the same company. No support tickets,
  contracts, campaigns or exchange rates (on purpose).
  **The pages' shared groundwork (2026-11-24, before the four areas rewrite their pages; no schema change, the rules in
  `App.Processes/Inventory`, tests `App.Tests/Rules/TradePackageTests`):** `Styles/trade.css` (only DESIGN.md's package
  additions: `.trade-fold-summary`, `.trade-lines` extras - `.is-number`, `.trade-calc`, `.trade-unit`, `tr.is-attention`
  / `is-finished` -, `.trade-totals`, the group colours on the start row buttons; a page's `page.css` imports it);
  **where a process is** `WhereItIs.Read(context, ids)[id]` → `ProcessPlace` (status, the steps it waits on with the people
  - `IFlowContext.WaitingSteps` -, its last action) and `place.Cell(TradeState.X)` → the `CellState` (a step named as the
  state's word - `TradeState.Word`, "Quote" of "Quote, valid until …" - is not named again under it); the state words and
  tones only in `TradeState` (DESIGN.md's table; 2026-11-25 `QuoteClosed` "Quote closed", Stopped: a quote ended by Close
  quote - neither Closed, which is green and counts as approved, nor Rejected, the approver's); **where an order is**
  `OrderFlow.StateOf(design, place, fill, quote)`, `NeedsReason`, `ClosingNeedsReason` - Buy and Sale give their
  `OrderDesign` (steps, actions, their "in part" word) from `PurchaseFlow` / `SaleFlow`; **order progress**
  `OrderProgress.OfPurchase/OfSale(s)` → `LineProgress` (ordered, done, remaining), `Fill` / `IsComplete`, `ItemsOf` (the
  lines' own items by code, removed ones too: receiving and delivering still find an item removed after it was ordered),
  `OnOrder(context, receiveStepId)` / `ToDeliver(context, deliverStepId)` (by item: only the orders approved and still
  open - running and waiting at Buy's Receive goods / Sale's Deliver step, whose Id the caller gives -
  `PurchaseFlow.ReceiveStep` / `SaleFlow.DeliverStep`; a quote or an order waiting for approval is neither on order nor to
  deliver, though its lines are written from the quote on); **Approve checks again** `StillInUse.PartyProblem` /
  `ItemProblems` (Buy's supplier and Sale's customer still that kind of company in use, the lines' items still in use -
  one sentence each); **supplier prices**
  `SupplierPrices.Best` (the lowest valid price that holds for the quantity - "for quantity" = at least that many),
  `ChosenFrom` / `LinkFor` (the line's own price, else the best it was bargained from; valid on the company's today,
  `CompanyClock.TodayOf`, read once by the caller), `BelowMinimum`; their one writer
  `QuotedPrices.Write` (the Quote page and Buy's Quote step: one store, two ways in - Q16; Buy's quote saved again changes
  its own prices) and `QuotedPrices.TakeOutOfUse` (Add note to a quote); **money**
  `Money` (the currency's decimals, `Line` / `Totals` - each line rounded, the totals the rounded lines; a unit price
  `PriceText` - the currency's decimals, or the 4 a price keeps when it has more: "86.50", "0.0450", the design's "Numbers"
  in `mockups.html`); **an item per
  table row** `ItemChoices.For(request, new ItemColumns<Row> { Name, Unit, Tax + TaxId, UnitPrice + Prices })` (the item's
default tax only when it is in use, its name and Id together, below "Taxes");
  **counts** `StockBook.CountFrom(item, book, counted)` applies counted - the sheet's book (`Count` stays, it sets the
  shelf); **removal guards** `RemoveFromUse.ItemProblem` / `WarehouseProblem` (default, stock, or a count of it still open -
  the caller gives the Count process's Id) / `DefaultChangeProblem` (productions holding parts set aside,
  `StockBook.ReservingProductions`) (a sentence, null = may go); **stock's lock** `StockBook.Hold()` (taken before a check
  another process must not change before this one writes - a delivery's serial numbers; in an action handler, after the
  engine's process lock); **an address's lengths** the `Address` model's constants; **warehouses**
  `WarehouseStock`; **reorder** `Reordering.Suggestions` (Ready at or below the level in a warehouse, on order counted,
  suggested = reorder quantity raised to the supplier's least order, open sales only make it Short), `StockState`, and an
  item's suppliers with their best price for a quantity `SupplierOffers.Read(context, items).Best(item, least => qty)`
  (Reorder suggestions and the Stock report's Order); **item history** `ItemMoves.Of(context, item, madeActionIds, counts)`
  with "Ready after" worked back from now (what cannot be reconstructed exactly is in its summary); **the reports' Period**
  `ReportPeriod` (Last 30 days, Last 3 months, This year, All time, Custom - From and To shown only for Custom,
  `ShowDays`; `Days(period, today, from, to)`, and every report reads its records with `Bounds(period, clock, utcNow, from,
  to)` - the company's days as stored UTC moments; each report keeps its default: Purchase report Last 3 months, Sales and
  Production report All time, Item history Last 30 days); **the company's clock** `CompanyClock` (the business calendar's
  time zone; one "today" everywhere since 2026-11-25: Produce's runs, every report's Period and the days it shows -
  Purchase, Sales and Production report, Item history, Prices' notes, the Warehouses list's counts, the day Count was sent
  back -, and a price's "valid until" - Prices' Only valid and
  "Ends in N days", Buy's prices, Reorder suggestions - `TodayOf(context)`; a moment a list shows with its time - Buy's
  Received before, Sale's Delivered before, a price's notes - goes out as UTC, marked so - `DateTime.SpecifyKind` -, and the
  page writes it in the viewer's time, as the product's own lists do); **a company's people and addresses**
  `CompanyRecords` (`PeopleOf` / `MainOf` / `ContactChoices` - Buy's and Sale's Contact -, `PlacesOf` / `DefaultOf`,
  `AddressText` - a warehouse's too); **record forms** `RecordForms.Opened` / `IsOpened` (below, "The pages").
  A module class's name must not be a process folder's (the folder's namespace would shadow it): `ItemMoves`,
  `WarehouseStock`, `Reordering` are named so that `ItemHistory`, `Warehouses`, `Reorder` stay free for the pages'
  folders. The one exception is `Inventory.Taxes` beside the Taxes page's folder (a name the lead fixed): outside the module
  it is always written `Inventory.Taxes` - a bare `Taxes` inside `App.Processes.*` is the folder's namespace.
  **Taxes (owner's decision 2026-11-25, module migration 0030; tests `Rules/TradePackageTests`):** the company defines its own
  taxes - `TaxRate`, a name it types and a rate 0-100 with up to four decimals (`DECIMAL(7,4)`); the package builds in no
  country's tax and the screens never say VAT, only "Tax" and the tax's own name. Any number, one list for buying and selling,
  none required: a company with none sees no Tax row in the totals (`Taxes.Shown`: a tax in use or a line that has one).
  **One door, `Inventory.Taxes`** (static, `IFlowContext` first): `InUse`, `AnyInUse`, `ItemsUsing` / `LinesUsing` (per tax in
  use), `Save(context, id, name, rate)` (new; a tax no line uses changes in place; **a tax a line uses never changes** - a different
  name or rate is a new tax, the items whose default it was move to it, the old one is taken out of use and its lines keep it),
  `TakeOutOfUse` (items keep pointing to it: the Item card says "no longer in use" and refuses to save it, `DefaultProblem`),
  `RateText`, `Choices` (a Reference field) / `LineChoices` (a lines table's Tax column), `InUseById` + `Default` (an item's
  default, only in use), `Of` / `Find` (stored lines' taxes, out of use too), `Hold` (the lock `inventory:taxes`, taken by its
  writes and by Buy's / Sale's line writer before it reads the taxes). **By Id, never by name:** the Item card's Tax is a
  Reference field; a lines table carries a row's tax in two Text columns - **Tax** (the name shown, its [Lookup] the taxes in
  use) and **Tax Id** (the tax's Id, filled together with Tax by the tax choice and by an item's default, hidden by the page's CSS
  by its place - Buy's 9th column, Sale's 11th - since the product cannot hide a table column, also on a submitted step's page),
  because a table column could not hold a Reference on the web until 2026-12-04 (above, "A Dropdown column"; the package keeps
  the pair - its code is the customer's once installed). `LineTaxes` (`Taxes.ForPurchase` / `ForSale`)
  reads them: an empty Tax is no tax whatever Tax Id holds (`IdFor`, which the lines' `Work` runs, empties the Id too); a Tax that
  is not the name of the Id's tax (typed or pasted, not chosen) is refused when written ("choose the tax from the list, or leave Tax
  empty."); a tax taken out of use counts only where the document's own stored lines have it. A line's tax is filled once - by the
  item choice or a row button's fill (Prices, Reorder suggestions, Stock report Order / Sell, Produce's short parts carry `Tax` +
  `TaxId`) - and never by `Work`, so an emptied Tax stays empty. `DocumentLine(..., TaxRate? Tax)`: `Money` takes the rate from
  the tax (net x rate, rounded per line). Price lists: what uses one is `Inventory.PriceListUse` (beside `RemoveFromUse`: the
  lists in use, a list kept while a company in use has it, its currency fixed once it has prices) - the Price lists page, the
  Company page and the Item card read it. The module sits under the process folders and never names a type of one (2026-11-25): what it needs of a
  design - a step's or a process's Id - the caller gives (`OnOrder`, `ToDeliver`, `Reordering.Suggestions`,
  `WarehouseProblem`, `ItemMoves.Of`'s Done action).
  **The pages (2026-11-25, the design `_bmad-output/planning-artifacts/ux-designs/ux-BPM-2026-11-24-trade-package/`; no
  schema change; tests `App.Tests/Features/Trade` and `Rules/TradePackageTests`):** the menu has 14 items - Products: Item
  · Stock report · Taxes · Warehouses; Production: Produce · Production report; Buying: Buy · Prices · Purchase report · Reorder
  suggestions; Sales: Companies · Price lists · Sale · Sales report (the product lists a group's processes by name - `MeService`; the
  design's order, Buy · Purchase report · Prices · Reorder suggestions and Sale · Sales report · Companies, is not the
  package's to set). Quote and Add note to a quote are background processes opened from
  Prices (New price, Add note, filled); Company opens from Companies (New company, Edit); Item history from a Stock report
  row (History); Count from Warehouses (Count: the whole warehouse) or a Stock report row (Count: one item). **Buy and
  Sale** are one shape: Quote (the start; Save quote comes back to it - a path from the step to itself, no condition;
  until 2026-12-01 through a Condition step "Quote saved", a step kind the product no longer has -, Make it an order goes on,
  Close quote ends it - offered once the quote was saved (HideOnFirstVisit; the page rules hide the Reason box the first
  time), refused without a reason, nothing on or off the shelf, a Buy quote's prices stay the supplier's; the reports say
  Quote closed, Show "Quote closed"; an administrator's cancel Show "Cancelled") → Order (the initiator;
  Send for approval) → Approve (never the initiator: the step's list leaves the Initiator out; Approve - refused while the
  supplier / customer or an item was removed from use meanwhile, `StillInUse` -, Send back to
  Order, Reject - the last two refused without a reason; after a Send back the Order step's sentence quotes it) →
  Receive goods / Deliver (Receive part / Deliver part come back to the step by a path to itself whose condition holds
  while something is still to come or go - `Paths/GoToReceiveGoodsAfterReceiveGoodsReceivePart`,
  `GoToDeliverAfterDeliverDeliverPart` -; once everything came or went no path holds and the order ends, Closed; Receive
  and close / Deliver and close end it, refused without a reason while something is still to come or go - Q13). The purchase or sale and its
  lines are written from the quote on (so the reports list quotes too); Buy's quote prices go to Prices
  (`QuotedPrices`); a receipt or a delivery is a row per step per line, stock through `StockBook`, a receiving row takes
  the supplier's lot and expiry, a delivery row the serial numbers (checked under the stock's lock, `StockBook.Hold`).
  The receiving and delivering rows are the order's lines, written each time the step opens, Received now / Delivered now
  filled with what remains (Sale's never more than is Ready; `PurchaseLines.ComingNow`, `SaleLines.LeavingNow`): a whole delivery
  is one press, a row emptied is nothing for that line; their item cell is read-only on the
  page (page.js): the product has no read-only table column the code does not compute - a computed one is not sent back,
  so a typed row would lose its item - and no table without "+ Add row", so an item not on the order is refused when
  acting, as are a supplier's lot or an expiry on an item that has none (no per-row closing).
  Each step's page shows its own work first and folds
  the rest; one read-only `summary` command per page draw gives the step's sentence, the totals, the closed sections'
  summaries, the tinted lines and the warnings (they stop nothing: Buy's line below the supplier's least order or whose
  unit price is not the supplier's valid price for its quantity - the price fills only while empty, what was typed is never
  changed -, Sale's line whose price is not the customer's price list's, more received or delivered than remains). An empty
  Lines is the design's to refuse (required on Quote and Order: the product's one message). A quote nobody takes ends by Close quote; an order nobody wants any more
  ends only by Reject at Approve or an administrator's cancel (no other way out of the Order step; a cancelled order has
  nothing to undo). The package's processes started before an update of the package are not carried over (owner,
  2026-11-25): they are finished or cancelled before it (the release note). **Count**
  is a sheet of one warehouse (Book worked out, Counted typed, a line left empty not counted; Approve applies
  `CountFrom`, Send back for recount needs the approver's reason; "Only lines that differ" is the approver's alone; a
  design action has no "removed from use", so where the first design's Reject is still there - a database whose counts
  took it - it stays offered on a version saved there, and ends the count changing nothing on the shelf,
  `ChangeNothingOnReject`). **Produce**: the Order step checks the parts as typed
  (`OrderCheck`: recipe, alternates chosen, short parts - a short part stops Send, its "Order" row button opens Buy
  filled); the Production step records runs (Start run / Finish run, one at a time) and ends by Done or Cancel. **Stock
  report**: Edit and History on the row, Count, Make, Order and Sell behind "⋯" (`buttons-shown="2"`); ▸ an item's
  parts. **Item history**, **Warehouses** (list, a dialog to edit, ▸ a warehouse's counts), **Reorder suggestions** and
  **Company** are new; **Taxes** (2026-11-25, Products) is the company's own taxes - the list (name, rate, items with it as
  their default, lines that use it) and a dialog, the Warehouses page's shape; every rule is `Inventory.Taxes`, called by its full
  name (the folder's namespace hides the bare one); **Price lists** (2026-11-25, Sales) is the lists' name and currency in the same
  shape, a row opening onto its item prices read only (prices are given on the Item card, a company's list on Company). What left which page: the Item page's Structure diagram, the Production report's Structure
  section, Order No. field and Structure button, the Companies page's form and its orders (now Company and the reports'
  Sales / Purchases buttons), Quote and Add note to a quote from the menu. **Record forms** (Item, Company): choosing a code
  fills the whole form and its hidden Opened item / Opened company with the record's Id; Save of a code that is a
  record already is refused unless the form was opened for it ("Choose it from the Code list...") - a code typed over an
  empty form would otherwise write it over the record and wipe its recipes, suppliers, pictures, people and addresses.
  **Remove from use**, one way on Item, Company and Warehouse: a box of the page alone opens the product's confirm bar
  ("Keep it in use" / "Remove from use"); only the confirmation sets what Save reads (the hidden `RemoveFromUse` field, or
  the Warehouses dialog's `remove` argument); where it cannot go the line says why and there is no box. The reports with
  a Period redraw on every change (their page rules) and so fill their lists again; the others' `page.js` refills them
  300 ms after a Find field changes.
- **Product tables (SDK 1.3):** process code queries all product tables read-only with LINQ via `Context.Query<T>()`;
  `T` = an `App.Sdk.Tables` class (the table's singular, properties = column names), not an entity — when a table changes
  only the mapping in `App.Persistence/ProcessData/ProductTables.cs` changes, the SDK class only grows. A new table = an
  SDK class + one row in the `Tables` dictionary + its lines in `PublicAPI.Unshipped.txt`. **Every table but the chat's**
  (user decision 2026-11-09, SDK 1.17: its conversations, messages and meetings - `Channel*`, `Meeting*` - which even an
  admin does not read) and the process schema's own records (`process.DataModels` - which table a data model owns - and
  `process.DataMigrations`, user decision 2026-11-15; EF's own migration record is not in the model), and **no sign-in
  secret** in any row (`Users.PasswordHash` / `SecurityStamp` / `AuthenticatorKey` /
  `RecoveryCodes`, `AssistantMachines.KeyHash`, `UserDevices.Token` / `StampHash`: the class has no property for them, so the
  SELECT never names them; a class over a custom query - `User`, `Delegation`, `WorkflowStepAction` - lists its new columns
  in that query too). Until 1.17 only the 16 tables of 2026-10-01 were there; `ProductTables.Offered` + the test
  `Features/PageDesign/TableTests` (the model's tables minus the offered ones = exactly the chat's; every class reads its
  first row on both databases) now refuse a table that was forgotten. The page designer offers the same classes
  (`DataCatalog.Tables`) and, between the process's own and the product's, the other processes' tables (2026-12-06, "Another
  process's tables" above) and the **shared modules' tables** (`DataTableInfo.IsShared`, read in generated code by their full
  name - `DataTableInfo.TypeName`; `DataCatalog.For(process, catalog.Modules, others)`, so a process without compiled code sees
  them too). `Context.FormOf<TForm>(id)` returns another request's form typed.
  **Every request from a page goes through one gate:** command/lookup are checked in the screen service (task:
  `TaskService.CanActAsync` — only whoever can do the work right now, a read-only command also whoever may read the
  process, below; start: `ProcessStartService.CanStartAsync` — the Start step's list, `IStartAccess`); no controller is
  written per command.
- **What the inventory and trade package needed from the product (SDK 1.17, 2026-11-24;
  `_bmad-output/planning-artifacts/ux-designs/ux-BPM-2026-11-24-trade-package/EXPERIENCE.md` "Needs from the product").**
  All additions; a process that uses none behaves as before.
  - **Cancel code** `[Cancelled] public ActionResult Name(CancelRequest<TForm> request)` (one per process;
    `CompiledProcess.Cancelled`): when an administrator cancels (`IWorkflowEngine.CancelAsync(instanceId, actorId)`, Process
    monitor), the engine first gathers the process and its running sub-processes (locks as before), then runs each one's
    code, the process first (`request.WithParent` on the sub-processes), all in the cancel's transaction and before any
    status changes (`WorkflowEngine.CancelCodeAsync`); `Context.Actor` is the administrator, StepId / ActionId / RunStepId
    empty, the form read only. **Failure rule (decided 2026-11-24):** a `Reject(message)` or a failure of any of them cancels
    none of them and keeps nothing they wrote; the administrator gets the message (a sub-process's prefixed "Its
    sub-process No. N cannot be cancelled: "); a process whose code has the method but is unavailable is not cancelled
    (409, as an action). Without the method nothing changes.
  - **Read-only commands** `[Command("name", ReadOnly = true)]` (`CompiledProcess.ReadOnlyCommands`,
    `IPageRules.IsReadOnlyCommand`): run without writing for everyone (`PageRules.CallAsync` gives it a read-only data
    store - a write fails the command), and on a task page `TaskService.CallAsync` lets anyone the read rule lets see the
    process run it (`IRequestAccess`), with the process's saved values (a reader's typed values do not count). Every other
    command is still the acting person's. A submitted step's page still runs no script (`StepView`).
  - **Whom processes wait for** `IFlowContext.WaitingSteps(instanceIds)` → `WaitingStep(InstanceId, RunStepId, StepId,
    StepName, Since, People, Problem)`: one read for a whole list, the one rule (`ITaskPeople.WaitingStepsAsync` →
    `AssigneeResolver`, delegation included, the open-task definition, running processes only), as saved. Process code is
    synchronous, so `FlowContext` waits for it (the API has no synchronization context).
  - **Start buttons** `[StartButton(typeof(Target), "New item", Fill = "Field=ThisFormField")]` on the `[Process]` class
    (`CompiledProcess.StartButtons`, read like `[RowAction]` by the catalog's one `Button` reader; a fill's From is the
    source field's GUID): `StartFormDto.StartButtons` and `TaskDto.StartButtons` hold the ones the viewer may use - the
    row buttons' rule, `IProcessStartService.StartButtonsAsync` → `RowButtonsAsync`.
  - **A state in a list cell** `new CellState(text, StateTone.X, detail)` in a command's or a list's rows; the eight tones
    (Draft, Waiting, Open, Part, Done, Stopped, Problem, Warning - DESIGN.md's states) are an enum, never a colour; the API
    writes it `{ text, tone, detail }` with the tone's name in lower case (`WebApp.API/Extensions/CellStateJson.cs`, on the
    MVC JSON options), a download writes its text (`ReportTable.Cell`).
  - **Table lines:** a `[Lookup("<column-guid>")]` on a table's column lists each row's choices (`PageState.Lookups` holds a
    column while its table is shown; `PageColumnDto.HasLookup`), its fills `LookupItem.FillColumn<TRow>(r => r.X, value)` go
    into that row (`PageRules.CanFill`: a column of an editable table, not computed); `PageRequest.ComputedColumn<TRow>(r =>
    r.Total)` in `[FieldStates]` makes a column of an editable table read-only and the code's (`PageState.ComputedColumns`,
    `PageColumnDto.IsComputed`): typed cells of it are dropped when values are taken (`FormValues.Accept(...,
    computedColumns)`) and the table is taken back whole from the form after the code ran. **A Dropdown column** (2026-12-04,
    plan "Many rows from one form" phase 1; no schema change - `CK_TplWfFields_DataType` allowed `Reference` for any field):
    `FieldDataTypes.ColumnTypes` has `Reference`, so a grid's column may be one (`AddFieldAsync` / `UpdateFieldAsync` follow the
    top-level rule: a type changes only while no process stored a value, `UsedFields`). The page designer makes it with
    `POST PageDesign/Fields/{grid}/Pickers` (`AddColumnPickerAsync`: the Dropdown's `AddPickerRequest`, its `PickerAsync` made a
    column - no `Fills`, no `Write`, refused in a sentence) → `Fields/<Grid><Column>.cs` (`ProcessCodeNames.Column`) written once
    by `DataCode.Picker(..., grid)`: the same text as a Dropdown's choices, the summary "in each row of "<Grid>"", the binding
    comment `// the column's Id: "<Column>" in "<Grid>"`, and **no `[FieldDefault]`** (a column has no step modes:
    `PageRules.EvaluateAsync` calls one only for a field the step shows read-only, so it would never run). `FormCode` writes the
    row class's property `Reference?` and `<Column>Id => <Column>?.Id` (`IdOf`, the top-level rule: left out when a sibling has
    that name). `PageDesignFieldDto.PicksFrom` is read for a column too (`LookupTables`). A cell is `{ id, text }` in the stored
    rows (`TableRows` → `TryConvert` / `Normalize`; text that is not a record: `"Lines" row 2: "Supplier" must be chosen from the
    list.`), read into the row class (`TryReadRows`), set by the code / a fill (`NormalizeRows`; `FillColumn(r => r.Supplier,
    new Reference(...))` through `PageRules.LookupAsync`'s `TrySet`), searched by its text (`DesignVersions`), shown by
    `WorkflowInstanceTableValues` as its JSON text, as a top-level Reference. Deleting the column deletes its choices file
    (`DeleteFieldCode`: a file binding only that field). The page: `FrontEnd/CLAUDE.md` "Lines in a table field". A hand-written
    `[Lookup]` on a Text column is as before (the trade package's Tax + hidden Tax Id stay; new work uses a Dropdown column).
    Tests `Rules/DropdownColumnTests`, `Features/PageDesign/GridDropdownTests`, `Features/PageDesign/TableLinesTests` (the tests'
    `Code/Lines.cs` Supplier), `Features/Engine/FormValueViewTests`.
    **A grid's rows to a table** (SDK 1.18, 2026-12-05, plan "Many rows from one form" phase 2; no schema change, no view
    change; docs `writing-to-a-table.md` "A grid's rows", `form-and-fields.md` "A grid row's Id"). **The row Id:** a grid whose
    row class has one `[RowId] public Guid RowId` (`App.Sdk.RowIdAttribute`; `FormValues.RowIdOf`, a wrong one a catalog problem;
    `CompiledProcess.RowIdTables`) stores each row as `{ "id": "<guid>", "<column>": ... }` (`FormValues.RowIdKey`, never a column's
    key); every other grid stores, reads and writes exactly as before. The rules in one place, `FormValues`' summary: taken from a
    page (`Accept(..., rowIdTables)` - `PageRules.TakeAsync` both passes, `ProcessStartService`'s `?fill=`) a row keeps its Id only
    when the form taken into already has it in that grid, once; else a new one; set by code (`FromForm`) the code's, an empty or
    repeated one new and written back on the row object; from elsewhere (`FromForm(..., newRowIds: true)`: the sub-process's start
    form in `WorkflowEngine.StartAsync`, `[Defaults]`; `TrySet` of a table: a lookup's fill) all new. `WorkflowEngine.Run.Leave`
    takes the form back (`FromForm`) after the actions' code and before the `[StepExit]`, so a row an action added - or one stored
    before its grid had `[RowId]` - has its Id when the Post-work opens its table row. The page: `form-field.ts` (FrontEnd/CLAUDE.md
    "Lines in a table field"). **The designer:** right click a grid → Write to a table… (`POST PageDesign/Fields/{gridId}/Rows`,
    `WriteGridRequest` + `GridColumnWrite`, `PageDesignerService.WriteGridAsync`): one of this process's tables holding a reference
    to `WorkflowInstance` (else `DataCode.ProcessRowProblem`'s sentence; not offered in the dialog, Edit table… adds it), each grid
    column into a table column by `FitProblem` (the one fit rule, also `PrepareWrite`'s; `PicksFrom` for a Dropdown column), never
    the process column; refused in a sentence: the table holds this process's one row or a row on one action (`<Table>Record.cs`,
    `Save<Table>On*`, `Update<Table>OfProcessOn*`), another grid's rows, a column named `RowId`, `<Table>Rows` a model's name; the
    reverse - a field or a ready value into a table taking a grid's rows - is `GridRowsProblem` (in `PrepareWrite` and `CheckRow`).
    It writes the steps' Post-work first (`WritePostWork` with `PostWorkChange.Grid` = `PostWorkGrid(code, label, lines)`: the
    missing columns' lines on each step ticked - the loop the first time -, a column's stale line out, a step unticked loses its
    loop), then `WriteFormData(design, rowIdFor)` (`FormCode.RowIdMember` first in the row class; `FormCode.RowIdGrids` keeps it
    at every later write), then `Saves/<Table>Rows.cs` once (`WriteRows`, `DataCode.Rows`) or a required column's check in it
    (`AddRowsCheck` → `RecordCode.AddRowsCheck`) and its reminder (`DataCode.RowsReminder`) out. **The code** (`DataCode.Rows.cs`):
    `<Table>Rows.Open(context, rowId)` (this process's rows read once per press - `Query<T>()` by the process column, kept by
    `context.Data` in a `ConditionalWeakTable` as `<Table>Record.Open` keeps its row), `Save(context, row, number)` (as Record's,
    `NotSaved(number, ...)`: "Leaves, row 2: Day must be filled."), `RemoveGone(context, rowIds)` (this process's rows not in the
    grid: deleted - DataSet refuses a row others point to - or, a table with a yes/no `IsDeleted`, marked); the summary names the
    grid `(request.Form.<Grid>)` (`DataCode.RowsGridOf`), it holds no form type (a deleted grid leaves it compiling). The loop
    (`DataCode.RowsBlock`): comment, `var number = 0;`, `foreach (var row in request.Form.<Grid> ?? [])`, `number++;`, `RowsOpenLine`,
    one `RowsLine` per column (`SaveLine` read from the grid row), the `// bpm:fields <Table>` marker, `RowsSaveLine`, `}`,
    `RemoveGoneLine`. `StepCode` knows it (`Block.Loop`: the `<Table>Rows.Open` declaration inside a `foreach` over
    `request.Form.<Grid>`): `AddRows` (new loop or lines above its marker, the same refusals and free names as `Add`), `Writes`
    (the grid on the table's `Id` - its open line - and each column's line as `"<Grid>.<Column>"`, `DataCode.GridColumn`, so a
    top-level field's code never matches), `Remove` (a column's line as written; the loop whole as written - `LoopLines` - with its
    last line or with the grid, kept for an action that opens the rows unless the grid is deleted), `SavesRow`, `Naming`.
    Read back: `PageDesignFieldDto.WritesTo` - the grid `{ table, "Id", steps }`, a column its table column -, `ProcessTableDto.WrittenBy`
    the grid's label, Go to code a column's lines (`FieldCodeAsync`). Field delete: a column's lines (`WritePostWork` with its
    `"<Grid>.<Column>"`, lines changed by hand → `CodeToFix`), a grid's loops (its code on the table's Id). Edit table:
    `TableEdit.Followed` follows a column's loop line (`DataCode.RowsLine`, `GridRowOf`), the rows file's check/reminder
    (`RequiredCheck(..., number)`, `RowsReminder`), new checks through `AddRowsCheck`. **An action's code** (`WriteActionCode` →
    `RecordRow`/`GridRows`): when the step's Post-work saves a table's rows, or the process has no record file, the skeleton is a
    loop opening every grid row's table row with the hint and `DataCode.PostWorkSavesRows` - it never saves: a step whose
    Post-work has no loop for the table gets one (no column) first, or nothing is written (the refusal). Ready values are not
    offered for a grid's rows. Tests `Rules/GridRowIdTests`, `Rules/GridRowsCodeTests`, `Features/PageDesign/GridToTableTests`
    (`Code/Decisions.cs` DecisionLine, DecisionPart), `Features/Engine/GridRowsTests` (`Code/Crews.cs`).
    **The record chosen in a Dropdown** (2026-12-05, owner's decision "a change to a row is a process"; no SDK or schema change;
    docs `writing-to-a-table.md` "The record chosen in a Dropdown"): `WriteToRequest.OpenedBy` (a Dropdown of the form, with
    `Steps`) - the row a field is written to is the record chosen there, a new one when none is chosen; the table one of this
    process's, another process's (2026-12-06) or a shared table (`PrepareWrite`: only this kind takes one not its own). Checked first (`PageDesignerService.Opener`):
    a top-level Dropdown, not the field itself, whose `PicksFrom` is the table; its choices fit to open any record - no
    `[FieldDefault]` and no `.Where(r => !r.IsDeleted)` - or still exactly the designer's `Picker` text (`DataCode.PickerParts` reads
    back its names, label, shown columns and fills; regenerated and compared), which is written again as `DataCode.Picker(...,
    opens: true)` once the Post-work is (`IProcessCodeWriter.ReplaceProcessFile`, while unchanged) - every record, those removed from
    use last and marked as the package's lists do (`r.IsDeleted ? "Removed from use" : null` as the detail), no read-only value; else
    refused naming the lines. One kind per table (`KindProblem`): the record file's shape (`DataCode.IsOpenedRecord`) against the
    kind written now, and one Dropdown per table (`PostWorkWrite.OpenedBy`); a grid's rows refuse any record file (as before).
    The code: `Saves/<Table>Record.cs` = `DataCode.OpenedRecord` (written once by `WriteRecord`): `Open(IFlowContext context,
    Reference? chosen)` - `Opened.GetValue` as `Record` (one record per press), a new record with a new Id when none is chosen (a
    `WorkflowInstance` reference filled as `Record` does), `Find(chosen.Id) ?? new T()` - an Id not in the table gives a record with
    no Id -, and `Save` refusing that first ("The leave type chosen is not there any more: choose another one."), then as `Record`
    (update, or the required checks and add; `AddRecordCheck` / `RecordReminder` / Edit table's checks work on it unchanged). Another
    process's or a shared table is named by its full name (`DataTableInfo.TypeName`). The block (`DataCode.PostWorkBlock(..., opened)`,
    `PostWorkChange.Opened`, `OpenedBy`): its open line `var x = <Table>Record.Open(request.Context, request.Form.<Dropdown>);`
    (`OpenedBy.OpenLine`) and after the save line `request.Form.<Dropdown> = new Reference(x.Id, x.<Shown>); // the Dropdown names the
    record saved (a new one too)` (`OpenedBy.ChosenLine`, the shown columns read from the Dropdown's choices, `DataCode.ShownBy`, else
    `DataCatalog.DefaultText`) - the engine takes the form back after the `[StepExit]`, so the finished page names a new record.
    `StepCode` reads the Dropdown from the open line's second argument (`Block.Opener` → `StepCode.Write.OpenedBy` →
    `PostWorkWrite.OpenedBy` → `FieldWriteDto.OpenedBy`, the Dropdown's field Id), takes the block out whole with its chosen line
    (`DataCode.IsChosenLine`), and an action's code opens the record the same way (`FlowCode.ActionRow.OpenedBy`, read from the
    blocks). Removing a record from use is a Checkbox written to `IsDeleted` like any field. Tests `Rules/OpenedRecordCodeTests`,
    `Features/PageDesign/OpenedRecordWriteTests`, `Features/Engine/OpenedRecordTests` (`Code/Kinds.cs`: the tests' shared
    `AbsenceKind`, the edit process and one reading it in a Dropdown).
    **Row and start buttons from the designer** (2026-12-05; no SDK or schema change; docs `commands-and-lists.md` "From the Page
    designer"): `PageButtons.cs` (the service's part) - `GET PageDesign/{id}/Buttons?command=` (`ButtonChoicesDto`: the processes the
    caller may design whose code runs - `IDesignAccess.DesignableAsync` ∩ the catalog - with their top-level fields, a Dropdown's
    `PicksFrom`; the list's table), `POST PageDesign/{id}/Lists/{command}/Buttons` and `POST PageDesign/{id}/StartButtons`
    (`AddButtonRequest`, `ButtonFillRequest`: a field of the started form ← a row property, the row's record (`Record`, a Dropdown only;
    its picks checked against the list's table when known) or this form's field), `DELETE` of both by `?label=`. Texts `DataCode.Buttons.cs`
    (`RowAction` / `StartButton` / `Fill` / `RowRecord`; the class by its name in its own namespace, else its full name), placed by
    `WebApp.API/Extensions/ButtonCode` (Roslyn): a line under the command's / process class's attributes; the command marked `ReadOnly =
    true` and its rows given `<Table> = new Reference(r.Id, r.<Shown>)` (the started Dropdown's shown columns, `DataCode.ShownBy`, else
    `DataCatalog.DefaultText`; a Reference member the rows have is used instead) only while its query is the designer's (`DesignersQuery`:
    setting lines and `return ....Select(r => new { ... }).ToList();` calling only reading steps), else refused with the line to add; written
    only when `ButtonCode.NewErrors` finds no error the change brings (the whole process code compiled, the file's errors compared by
    message); taken out only while the line is `DataCode`'s. `PageDesignDto.Buttons` (`IProcessCodeWriter.Buttons`, read from the code).
    Visibility stays `RowButtonsAsync`; row buttons reach start forms only (`TaskDto` has none, as before). Tests `Rules/ButtonCodeTests`,
    `Features/PageDesign/ButtonWriteTests`, `Features/PageDesign/RowButtonTests` (`Code/KindLists.cs`).
    **"Edit list…"** (2026-12-06, owner: a list added must change "as if adding it new"; no SDK or schema change): `GET
    PageDesign/{id}/Lists/{command}` (`ListSettingsAsync` → `ListSettingsDto`: table, columns without the Id, order, filter) and `PUT` the
    same path (`EditListAsync`, an `AddListRequest` whose table and name are ignored). One reading, `PageDesignerService.DesignersList`:
    `IProcessCodeWriter.ListOf` → `WebApp.API/Extensions/ListCode.Read` (Roslyn: `ButtonCode.DesignersQuery` with at most a filter's
    setting line; the `Query<T>` table, `Where` on the setting, an order, the rows' `r.X` members, then the other members as written - a
    row button's record -, each `[RowAction]`'s Fill sources) and its body compared with `DataCode.ListBody` (the body `DataCode.List`
    writes, now its own function) by `DataCode.SameCode` (white space aside, a comment counts); otherwise refused "changed by hand"
    with its line. The checks are `AddListAsync`'s (`ListChoices`); a column a row button fills from may not go. `ReplaceList` →
    `ListCode.Replace` writes the new body in the method's indentation and the file's line ends while the body is still as read, only
    when the code compiles then (`WriteCompiling`); the attributes, summary and signature stay. Tests `Rules/ListCodeTests`,
    `Features/PageDesign/ListEditTests`. **A list's related columns** (2026-12-06, owner: "LeaveType's Name instead of LeaveTypesId,
    and the Id still stays"; then the employee's): `AddListRequest.Related` (`RelatedColumnRequest`: an Id column of the list's table
    whose model `References` a table the page reads, a column of that table, the rows' name - the dialog's `relatedName`,
    "LeaveTypesLeaveType", "EmployeeFirstName"; checked in `ListChoices` → `ListRelated`) → `DataCode.RelatedMember`, one member per
    column read in the query by the Id (`Name = <its table's Query>.Where(x => x.Id == r.LeaveTypesId).Select(x => x.LeaveType)
    .FirstOrDefault()`, EF makes it a subquery - a process table, another process's, a module's or a product table read by SqlQuery, on
    both databases: `Features/Engine/DataRelationTests` "absences" of `Code/Leaves.cs`); `ListBody` puts the Id column it is read by
    among the rows' columns (the Id stays), then the related members, then the extras. `FirstOrDefault` is a reading step for
    `ButtonCode.DesignersQuery`, and a command's table is the one its steps start from (`ButtonCode.OuterTable`), so row buttons work
    as before. Read back (`ListCode.RelatedOf`, `ListQuery.Related`, `ListSettingsDto.Related`); the dialog ticks what the page's
    `columns` shows. **A list leaves out the rows removed from use** (2026-12-06; a table with a yes/no `IsDeleted`, as a Dropdown's
    choices): `ListBody(..., hidesRemoved)` writes `.Where(r => !r.IsDeleted)` (`DataCode.HideRemoved`, the step `NotDeleted` writes too)
    for a new list (`table.HasDeletedFlag`) and on every Edit list…; a list written before it is read as written (`ListQuery.HidesRemoved`).
    **"Add New / Edit / Delete…"** (2026-12-06, owner: the designer makes the process, a developer may still build one by hand;
    `POST PageDesign/{id}/Lists/{command}/RecordProcess`, `RecordProcessRequest` - the process's name, else "<Table> record"):
    `PageDesigner/RecordProcessService` composes what the designers already do, in their order - `IDesignerService.CreateProcessAsync`
    and `AddActionAsync` ("Save", no path: it ends the process), `IPageDesignerService.AddPickerAsync` (a Dropdown of the table shown by
    `DataTableDto.DefaultText`, filling a new field per column - `DataCode.Label`, IsDeleted "Removed from use"; not the Id, CreatedAt or
    UpdatedAt), `WriteFieldAsync` per field (the record chosen in the Dropdown, on Start: the record file and the Post-work), then
    `AddRecordButtonsAsync` (PageButtons: "Edit" on the list's rows - the Dropdown gets the row's record - and "New <table>" on the page,
    the just made process's class named from its files, `IProcessCodeWriter.NamesOf`, since its code does not run yet; each written only
    when the code compiles). Refused before anything is made: the caller may not make processes (`DesignTarget.General`), a product
    table, no Id, no yes/no `IsDeleted` ("add it with Edit table…"), no text column to show a record by, a required Id column pointing to
    another table (the form has no field for it yet), an "Edit" on the list or the "New …" label on the page already. A later step that
    fails says where it stopped ("... was made, but the designer stopped: ..."). The process is on design: its version is saved and put to
    use as any. Tests `Features/PageDesign/RecordProcessTests`. **Every table the designer makes has IsDeleted, CreatedAt and UpdatedAt**
    (2026-12-06, owner: "as our general structure"): "+ New table" and Edit table… offer them as rows (`EVERY_TABLE`, FrontEnd), made
    unless taken off; the store fills the times (SDK 1.16), a record's Save never checks them (`DataCode.Checked`), and a `CreatedAt` added
    to a table with rows gets the database's now as their value (`DataModels.Now` → `DatabaseEngine.UtcNow`, the column's default).
  - **A shared stylesheet:** `App.Processes/<Folder>/Styles/<name>.css` is served at `/processes/styles/<Folder>/<name>.css`
    (`ProcessComponentsExtensions`, anonymous like `page.css`; copied by `Processes.targets`); a `page.css` imports it with
    an address from the root, so a saved version's style (served from `/api/Versions/...`) finds it too. Not versioned
    (as `page.js`).
  - **A report opened only from a row** (N7, 2026-11-25): a report that is a background process too (Architecture →
    "Background processes").

## Architecture (detail)

**Design / runtime split.** `Template*` tables hold the skeleton of the flow and don't change while it runs; `Workflow*`
tables hold the started work. **Versions (user decision 2026-10-03, migration 0014; 2026-10-04, migration 0017):**
**Save version** in the designer (`<bpm-save-version>`, in both designers' toolbars; `POST Design/Processes/{id}/Versions`;
a faulty design isn't saved) makes the whole design (steps, actions, paths, assignments, fields, modes, page html/css) a
new version (v1, v2…; `TemplateWorkflowVersions.Content` JSON, immutable; if the design equals the last version, no new
number is opened) but **doesn't select it**: a design that isn't ready doesn't go live. The selected version is on its own
row: `TemplateWorkflowVersions.IsActive` (at most one per process; filtered unique index `UQ_TplWfVersions_Active`).
Whether the process takes new requests is a separate decision that can't be derived, on the process's row:
`TemplateWorkflows.Status` = `TemplateStatus` **OnDesign** (never went live, no selected version) / **Active** (new
requests start with the selected version) / **Passive** (stopped; the selected version is kept, running ones finish); no
going back to OnDesign. The rule in one place `DesignVersions.SetStateAsync` (+ `ChooseAsync`, one transaction);
`ActiveAsync` returns a version only for an Active process. The screens' status text is one DTO `ProcessStateDto`
(`IDesignVersions.StateOf`: Status, CurrentVersion, LatestVersion, HasUnversionedChanges) + one function `dom.ts` →
`designState` ("v2 active · v3 saved · new changes"). The version points to the process, the process doesn't point to the
version (migration 0015; 0014's `TemplateWorkflows.ActiveVersionId` was removed because it made a cycle and could point to
another process's version). Going live, choosing a version, stopping, resuming — admin only (`VersionAdminService`,
`PUT api/Versions/Process/{id}/State` `{ status: Active|Passive, versionId }`; the list `GET api/Versions/Process/{id}` is
read by whoever may design that process - its own rule when it has one, else the general one; on the Design screen
**Settings** at the end of the row → the "Process settings" dialog (Sally, 2026-10-04; made plain again with Sally 2026-11-28,
user: "simpler" - `ts/components/process-settings.ts`): the process's name; its state in one line - the designers' state
pill (`.design-state`: "Active · v4", "Stopped · v4", "On design") and that state's one admin action (Stop new processes /
Resume on vN / Go live with vN) -; a line only for what needs a look (vN saved and not used, design changes not saved as a
version); the menu group in one line; "Versions" as short rows (the day, its time on hover; running / finished counts -
`VersionDto.RunningCount/FinishedCount`, derived - only when not 0; "● In use" or the admin's "Use"; past 5, "Show N
older"); at the foot "Permissions →" and one Close. No eyebrow headings, no standing sentences: what a change does is said
in its confirmation in place (`confirm-bar`, under the line clicked); the Save version dialog also offers the admin the
shortcuts "Save and use for new requests" / "Save and go live"). A new request starts with the selected version (while the process is Active) and
**finishes with the version it started on** (`WorkflowInstances.TemplateWorkflowVersionId`; NULL = from before versions,
runs on the live design). The engine, the task/start/flow screens, the home page and the read rule always take the design
from `IDesignVersions` (`ActiveAsync`, `OfInstanceAsync`, `StepAsync`; the version JSON turns back into the same entity
graph via `VersionContent.ToTemplate`, so the engine runs unchanged). C# process code and `page.js` aren't versioned (one
code base, bound by GUID). A step/action/path used in a version can't be deleted in the designer (`HolderOf`, "Version v2
has …"). At startup a live (not OnDesign) process without versions gets v1 made and selected
(`EnsureFirstVersionsAsync`). A submitted step keeps its own values (`WorkflowSteps.FieldValues`, after the handlers) and
search text (`SearchText`) (`StepRecord.Write`); a submitted step's page is pure drawing (`StepView`: process code and
`page.js` don't run, everything is read-only); an old step without values opens marked "approximate"
(`TaskDto.IsApproximate`). **Form values by name in SQL (owner's decision 2026-12-02):** `FormData` and `FieldValues` stay
JSON by field GUID (`FormValues`: key = the field's Id "D", a table's rows keyed by column Id; storing by name was rejected -
a code is free again after a delete, and customers' code would break); the migration `FormValueViews` adds three plain
views, not in the EF model and used by no code: `WorkflowInstanceValues`, `WorkflowStepValues` (with `StepName`),
`WorkflowInstanceTableValues` (`TableCode`, `RowNumber`) - each value with its field's `Code`, `Label`, `DataType`,
`IsDeleted`, `Value` as text, the same on both databases (SQL Server `OPENJSON`, PostgreSQL `json_each_text` over `json`,
not `jsonb`, which would rewrite an object). A later migration that changes or drops a column they read drops and makes
them again (PostgreSQL refuses it otherwise); `db/README.md` "Reading form data by name", test
`Features/Engine/FormValueViewTests`. **No unnecessary column is ever added** (user rule, 2026-10-03): derivable information (a
summary, a second copy) isn't stored; information lives on the row it belongs to. The request number is
`WorkflowInstances.RequestNumber` (SEQUENCE, generated by the DB; `instance.html?no=`, `GET api/Requests/{no}`).
**Search** (`search.html`, `GET api/Search`): `ISearchService` (Application) + `IArchiveSearch`, one per database
(`Engines/<Engine>/`): SQL Server `CONTAINSTABLE` over its full-text index, PostgreSQL `tsvector` + GIN over the text
without accents ("SearchWords", the `unaccent` extension); newest first, no LIKE. The index is made at start
(`DatabaseEngine.EnsureSearch`); where it can't be (SQL Server without Full-Text Search) the screen says so, and the
API makes it at its next start once the component is installed. The query and the record go through the same
`SearchText.Normalize` (I/İ/ı/i are one letter). Measurement: `db/dev/search-benchmark.sql` (test DB only).

**Action takers (user decision 2026-10-07, migration 0029):** who took the action = `WorkflowStepActions.ActorId` →
`Actors` (Id, ActorType `User` | `Timer`; entity `Actor`, enum `ActorType`), always filled. A person's actor is the same
GUID as `Users.Id` (`User.Actor`; a new person via `Actor.Person(now)`, the number comes from the actor —
`OrganizationService`, the setup scripts); the timer is the single Timer actor (`UQ_Actors_OneTimer`). No kind column on
the action row, no fake "system user" (it would pollute people lists and the customer's `Users` queries). The name on
screen in one place `StepTimer.ActorName` (the person's name or "Timer"); `WorkflowStepAction.User` = `Actor?.User`
(NotMapped; `Include(Actor).ThenInclude(User)`). In the SDK `WorkflowStepAction.UserId` is the person, `Guid.Empty` if
it isn't a person (a `ProductTables` subquery). A new actor kind (external system, scheduled start) = enum + CHECK + its
own table (same Id).

**Scheduled starts (user decision + Sally, 2026-10-07, migration 0030):** `TemplateWorkflowSchedules` (Id = `Actors.Id`,
ActorType `Schedule`; `TemplateWorkflowStepActionId` the Start's action — process/step are derived from it;
`OnBehalfOfUserId` the initiator; `Repeat` Once/Daily/Weekly/Monthly (enum `ScheduleRepeat`); `StartsAt` the first run,
UTC; `OnNonWorkingDay` Run/NextWorkday/Skip (2026-11-15, enum `OnNonWorkingDay`); `Problem`). The last run isn't stored
(this actor's latest action, `IStartSchedules.LastRunsAsync`), the next one is computed; the rule in one place
`Engine/StartSchedule` (`LatestDue`, `IsDue`, `Next`, each given the business calendar: the runs are on its clock - its
time zone, the server's before 2026-11-15 -, and a run on a day that is not a working day happens as `OnNonWorkingDay`
says: at its time anyway (the default), at the same time on the next working day, or not at all; missed repeats don't
pile up, it starts once - runs moved onto one working day too). An action on Start is required (the start record is
written there, `ActorId` always filled); on whose behalf = someone on the Start list (`Assignees.CanStart`). It is run by
`TimerRunner` → `IWorkflowEngine.ScheduledStartAsync` (the same path as a person's start, `BeginAsync`; in process code
`Context.Actor` = "Schedule", the initiating person); only on an Active process; if it can't start, `Problem` + it stops,
"Try again" in the designer (`POST Design/Schedules/{id}/Retry`). Endpoints `POST Design/Steps/{startId}/Schedules`,
`DELETE Design/Schedules/{id}` (the actor stays if it started processes). With several servers, scheduling must run on one
server (`Timers:Schedules = false` on the others). Screen: a 📅 tab under the Start card (count; a red "!" if one is
stopped), "Scheduled starts" in the panel: a description per row (`dom.ts` → `schedulePhrase`), the next run, × (asks
first); "+ Add schedule" → "Start [every month] from [day] [time] as [person] taking [action]". Not part of the design
version (a live setting).

**Company settings (2026-12-06; owner: the screens' language is chosen in the administration and everybody uses it):** one
row, `CompanySettings` (entity `CompanySetting`, `CompanySetting.CompanyId`; `Language` `nvarchar(10)` checked against
`Languages.All` - en, tr - default 'en', `UpdatedAt`), made at start when missing (`App.Persistence/Settings/CompanySettingsSetup`,
after the business calendar). `Features/Settings/CompanySettingsService` (`api/CompanySettings`: GET and `PUT Language`, the page
`AppPages.CompanySettings` - admin; `GET Language` anonymous, for the pages before signing in); `MeDto.Language` carries it to every
page. In the audit log (area "Company settings"); an SDK row class `App.Sdk.Tables.CompanySetting` (every product table is
offered). A new language: a line in `Languages` (the check follows - a migration) and its dictionary (FrontEnd/CLAUDE.md
"Language"). Tests `Features/Settings/CompanySettingsTests` (in the "Company language" collection, run alone after the others:
while it has Turkish, every server sentence is Turkish).
**The server's sentences in the company's language (2026-12-06):** `Texts/Text.cs` - `Text.Of(key, values)` looks the key up in
`Text.Language`'s words (English for a key a language lacks; `{name}` places from the values object's properties), the words
joined from one file per area per language (`Texts/En/Core.cs` - the `common.*` sentences many areas say -, `En/Processes.cs`,
`En/Company.cs`; `Texts/Tr/` the same keys; a key in two files throws at start). `Text.Language` is an AsyncLocal the API sets
for every request (`WebApp.API/Extensions/CompanyLanguageExtensions.UseCompanyLanguage`, before authentication) from
`ICompanySettingsService.LanguageAsync()`, which reads the row at most every 30 s (`CompanyLanguageCache`, a singleton; a save
keeps the new one at once). **A background job sets it itself**, before each round or item: `Text.Language = await
scopes.CompanyLanguageAsync();` (`CompanyLanguageExtensions`; `TimerRunner` - a timer's or a schedule's problem, the notifications
a timer's step sends -, `AssistantQueue` - "<name> is not available right now"); it is set in the loop's own method, since an
AsyncLocal set inside an awaited method does not come back to its caller. English where nothing sets it (a rule's test).
Translated: `Fail(...)` messages and the sentences screens show (problems, reasons), validators' `.WithMessage(_ => Text.Of(...))`,
ASP.NET's own binding refusals (`WebApp.API/Extensions/BindingMessages`, `api.*`, the English ASP.NET's), a downloaded report's
Yes / No (`reports.yes`), **the names the server makes** - said in the language when they are made and then stored as they are:
a new process's start step (`designer.startName`), a record process's name, Save, the Dropdown's "Removed from use", Edit and New …
(`pageDesigner.*`; the refusal "has a button X already" compares the label it would write), the meeting card (`meetings.cardText`),
a computer's default name, "Copy of <title>" -, and the Audit log's kinds and column words (`audit.kinds.<Table>`,
`audit.columns.<Column>`, read with `Text.Find` - null when English has no such key: a column's words then come from its name).
Not: what goes into files or code (the designers' C# - a row button's label written into an attribute is the one exception: it
is the label people see), logs, exceptions process code reads (SDK), stored identifiers (the Audit log's areas are filter values:
the page says them through its own keys). Test `Rules/TextTests` (every language has English's keys with the same places; every
`Text.Of("...")` key of App.Application, App.Persistence and WebApp.API is English's; every audited table has its kind).
**The Arvord AI app** (`AssistantPC/Texts.cs`, its own En / Tr words; logs stay English): the server says the language in
`MachineWelcome.Language` and `MachinePairAnswer.Language` (optional, so an older app or server reads or sends none); the service
keeps it in `config.json` (`Config.Language`) and speaks it from its next start, the window reads it there and says its fixed
words again (`MainForm.Retell`). A change of the company's language reaches a computer with its next welcome (it connects, or an
administrator changes it).

**Business calendar (user decisions 2026-11-15, Sally; README To do #5; phase A1 - the schema and the rule):** the
company has **one** calendar - its time zone, its working week, its holidays - and every count of working time comes
from it, in one place: `Features/Calendar/WorkingTime` (`WorkingTime.Of` builds it from the three tables). The rules:
- **The working week** (`BusinessCalendarHours`): ranges per weekday, on the calendar's wall clock. A day can have
  several (a lunch break is the gap between two); a day without a range is not a working day (no "is working" column); a
  range ending at 00:00 ends at midnight (00:00-00:00 is the whole day).
- **A holiday** (`BusinessCalendarHolidays`) takes its days (`FirstDay` to `LastDay`) out of the working week. With
  `OffFrom` its first day is off only from that time (an eve: work until 13:00, then off). `EveryYear` brings it back on
  the same dates every year from its own year on (a range over New Year included; 29 February only in a leap year).
  Several on one day: the whole day off wins over an eve.
- **Counted on the calendar's wall clock** in its time zone (`BusinessCalendars.TimeZone`, an IANA id; one the computer
  does not know is read as UTC), never the server's; each range is turned into UTC on its own, so a change of the clocks
  is counted in real time.
- `Add(from, length)`: the moment `length` of working time after `from` (a start outside working time waits for the next
  working moment); null when the calendar has no working time at all. `Between(a, b)`: the working time between two
  moments. `IsWorking(at)`, `NextStart(at)` (the moment itself when it is working time), `RangesOn(day)`.
- **Made at start** when missing (`App.Persistence/Calendar/CompanyCalendar.Ensure`, after the first administrator): the
  calendar's one row (`BusinessCalendar.CompanyId`) in the server's time zone and Monday-Friday 09:00-18:00. It is never
  deleted. Every count of working time loads it through `IWorkingTimes.CompanyAsync()`.
- **Administration → Business calendar** (A2; `business-calendar.html`, administrators only - `AppPages.BusinessCalendar`;
  the one writer `Calendar/BusinessCalendarService`, `api/BusinessCalendar`). Every answer is the whole page for a year
  (`?year=`; this year on the calendar's clock by default): the time zone and the ones to choose (`TimeZones`, IANA ids
  read as "(UTC+03:00) Europe/Istanbul"), the week's ranges in order and its length (`WeekHours`), the year's holidays with
  the days each takes that year (`From`, `To`; one every year moved to it) and the year's days that are not plain working
  days (`Days`: `Holiday` the whole day, `Eve` off from a time, `Off` no range that weekday) - the page colours them and
  decides nothing. `PUT Week` saves the time zone and the whole week ("hh:mm"); refused: a time zone the server does not
  know, a range that does not end after it starts (00:00 as an end is midnight), two ranges of a day that overlap; the
  week's rows not in the new one go, new ones come, the same ones stay. `POST` / `PUT` / `DELETE Holidays/{id}`: a name
  (up to 100), the last day not before the first, an eve's time; deleted for good. `GET Try?minutes=&at=`: when that much
  working time from `at` - on the calendar's own clock, now by default - ends (null: never). Every change is in the audit
  log (area **Business calendar**).
- **Timers** (A3): a step's timer counts the clock (`TemplateWorkflowSteps.TimerCounts` `Clock`, the default - every
  timer before it) or `WorkingTime`: `StepTimer.FiresAt(row, step, calendar)` adds the minutes in working time
  (`WorkingTime.Add`; null - never - when the calendar has none). The callers read the calendar only when a step needs it
  (`StepTimer.NeedsCalendar`; `IWorkingTimes` reads it once a request): Home, the flow page, the task page, Process
  monitor, the timer runner (`StepTimers`) and the engine (`TimerActAsync`). It is part of the design version
  (`VersionStep.TimerCounts`, written only when not the clock, so earlier versions read the same). The designer: "of clock
  time / of working time" in the timer's sentence.
- **Scheduled starts** (A4): on the calendar's clock, and `TemplateWorkflowSchedules.OnNonWorkingDay` (Run, the default /
  NextWorkday / Skip) for a run on a day off ("Scheduled starts" above). The designer: "On a day off [run anyway | run on
  the next working day | skip that run]" in the schedule's form, said in its phrase (`dom.ts` → `schedulePhrase`).

**Sub-processes (user decision 2026-10-12, migration 0037 + 0038, SDK 1.15; schema, engine and designer panel):**
in the design a many-to-many table `TemplateWorkflowRelations` (`ParentTemplateWorkflowStepId` → step,
`ChildTemplateWorkflowId` → process; entity `TemplateWorkflowRelation`, `step.TemplateWorkflowRelations`): "this step
starts that process"; a step can start several different processes, and a process can start itself. At runtime a single
column `WorkflowInstances.ParentWorkflowStepId` (NULL = not a sub-process): a sub-process points to the step row that
started it; a parent always starts a new process and never attaches to a running one, every sub-process has a single
parent (0037's many-to-many table `WorkflowInstanceRelations` removed in 0038; the user chose the single column). The
parent process is read from the step, no separate column; no new step type (the rows attach to a Task step; another type
gives a `DesignCheck` error). Engine (`WorkflowEngine`): when a Task row opens, `Run.NoteSubProcesses` notes what to
start (the parent's code `[SubProcess("<relation-guid>")]` → `IEnumerable<SubProcessForm>`, each form one sub-process, empty = none; without code one with an empty form), and after the calling
rows are saved it starts them in the same transaction with `StartSubProcessesAsync` → `BeginAsync(sub:)` (nested: the
sub-process's subs too; a limit of 200 per call stops infinite loops). A sub-process opens on behalf of the person who
took the action leading to that step (for the timer, the parent's initiator), taking the start action the parent's design
chose (`TemplateWorkflowRelations.StartActionId`, 2026-11-15; null: its start's single action - a start with several needs
one chosen), with its own selected version; the "who can start" list isn't asked (the design authorizes it); if it can't start, the parent
action is rolled back too. No action can be taken on the parent step until its sub-processes finish (`TakeAsync`, 409);
cancelling the parent → its running subs are cancelled too (`CancelAsync`). **Moving on by itself (2026-11-15):**
`TemplateWorkflowSteps.SubProcessesDoneActionId` (one of the step's own actions, only on a step that starts sub-processes;
cleared when its last one goes or the action is deleted): once none of the row's sub-processes runs, `ISubProcessSteps`
lists it and the timer runner lets the engine take that action (`SubProcessesDoneActAsync`; within a minute), credited
to the one `SubProcesses` actor (`Actor.SubProcessesId`, "Sub-processes" in history; to process code
`SubProcessWait.Person`); a step that started none moves on at once; what stops it is written as a timer's problem
(`WorkflowSteps.TimerProblem`) and it waits for a person. Part of the version
(`VersionStep.SubProcesses`, not written when empty). Designer: **Sub-processes** in the Task step's panel (`designer.ts`
→ `renderSubProcesses`; the existing `schedule-*`/`timer-*` classes, and `.sub-process-start` for a start action's row): a process is picked and added
(`DesignDto.Processes` — every process except reports, itself included), × asks first, the row shows the code's state +
"Add code / Open code" (after `#code-dialog` the skeleton `SubProcesses/Start<Process>On<Step>.cs`), one that can't be
started is red (`FlowSubProcessDto.Problem`, also "It starts in several ways: choose the action it starts with"); a
second line on the card "Starts A, B"; a row of a process whose start has several actions offers "Starts it taking
[action]" (`FlowSubProcessDto.StartActions`, `PUT Design/SubProcesses/{id}/StartAction`; an action chosen there is not
deleted); under the list "When they have all finished [a person acts | take "X" by itself]"
(`PUT Design/Steps/{id}/SubProcessesDone`); a **⧉** tab under the card next to 👁 and ⏱ (the count, "!" with a
problem). The flow page writes a step's sub-processes on its card ("⧉ Sub-processes: 1 of 2 done" while it waits, "⧉ 2"
by a done step's date; `FlowNodeDto.SubProcessesStarted` / `SubProcessesFinished`, counted from the family). Endpoints
`POST Design/Steps/{id}/SubProcesses`, `DELETE Design/SubProcesses/{id}`, `POST Design/SubProcesses/{id}/Code[/Open]`
(`DesignTarget.SubProcess`); service `DesignerService.AddSubProcessAsync` etc.; code kind `ProcessCodeKinds.SubProcess` /
`ProcessCodeFolders.SubProcesses` / `ProcessCodeNames.SubProcess`; code that is written but doesn't run gives a
`DesignCheck` warning; "Sub-process" in the audit log.
**Process family (Sally, 2026-10-12):** a **Process family** card on the flow and task pages — `<bpm-process-family>`
(`ts/components/process-family.ts`), an indented list read top to bottom: the processes above (each started the one below
it, the topmost first), this process (a toned row, `aria-current`), below it the sub-processes; a row's position and its
leading word (Parent / This process / Sub-process) say who is what, a sub-process is shown with the name of the step that
started it, the number opens the process (only with the right to see it: `FamilyMemberDto.CanOpen`, the read rule). No
family, no card. The card is on the flow page only (2026-11-15: the task page is the page alone); if a step waits for its
sub-processes, its task page shows the reason instead of the action buttons (`TaskDto.WaitsFor`). Data in one place
`Features/InstanceFlow/ProcessFamily` (`IProcessFamily.OfAsync` / `WaitOf`; `InstanceFlowDto.Family`);
"what a step waits for" has a single definition `Engine/SubProcessWait` (the engine rejects with the same one). The user
decides this topic step by step: don't add tables, columns or step types without asking.
**Opening a process shows its page; its flow is "View flow" (user decision 2026-11-15, replacing 2026-10-29's Flow card on
the task page):** every list that opens a process (Home, Process monitor, a process's page, the family, a list's process
number, search, a ticket's processes, after starting or acting) opens `task.html?no=` / `?process=` - the page alone, no flow,
steps or family; the flow page (`instance.html`) is "View flow →" at its top right. Which step's page shows is one rule,
`TaskService.GetForProcessAsync` (`GET api/Tasks/Process?id=|no=`, the read rule): a task of it the caller can act on now,
else the task it waits on (read only), the latest opened first, else - ended - the last step done by its action's time
(to the second; then the one opened later, then the later in the design); every start and task row has a page.
`TaskDto.FlowNodes` / `FlowEdges` / `Family` were removed with the card. The process's version is not shown in
`<bpm-process-id>` (user decision 2026-10-29: only its number). Open decisions are in `README.md` "To do" 4.

**A step's life cycle:** `TemplateWorkflowStepActions` defines the options offered on a step (Approve/Reject). When the
user chooses, a single row is written to `WorkflowStepActions` (which action, who, when; no step comment — user decision
2026-10-03, migration 0016; the SDK's `Comment` members stay by contract, `[Obsolete]`, always null; an `[Obsolete]` SDK
table property reads as `NULL` in `ProductTables`) and `WorkflowSteps.WorkflowStepActionId` is linked to that row — one
action per step. The engine then queries `TemplateWorkflowTransitions` by `(FromStepId, TemplateWorkflowStepActionId)`
and opens a separate task at the target of **every matching transition** (parallel branch; no join; if none matches, the
branch ends there - owner's decision 2026-12-01, "if no waiting step remains we count it as done"; until then the action
was rejected, and a Condition step "All received" stood for a conditional end). **There is no end step and no "Rejected"
outcome (2026-09-30, migration 0005):** an action without a
path ends its branch; the engine writes the action, opens the next steps and checks **last**: if a single open (waiting)
task remains the process is Running, if none, Completed (one `SaveChanges`). What the process amounted to (rejection
etc.) is read from its own data/report. `Cancelled`: admin only, Administration → Process monitor (2026-10-04).
**Returning to the start (user decision 2026-09-30):** a path can go back to Start; then a task opens for the requester
(Start always resolves to `Initiator`, `AssigneeResolver`) and Start's actions are offered — the process isn't redrawn,
whoever designs the actions chooses. The single definition of an open task is `WorkflowStepTypes.IsOpenTask` /
`OpenTask` (query): a Task row (the step types are only Start and Task — `Approval` was identical to Task and was
removed by user decision in migration 0036, 2026-10-12; **`Condition`** - a box nobody worked on, no Pre-work or Post-work,
that only chose a path - was removed by the owner on 2026-12-01 and its data deleted completely, migration
`RemoveConditionSteps`: a path's own condition decides) or a Start row **opened by a path**
(`TemplateWorkflowTransitionId` filled), without an action. The process's first Start row (without a path) is only the
start record. Safeguards (e.g. sending an approved process back) come later. **Action visibility (migration 0006):**
`HideOnFirstVisit` / `HideOnRevisit` (not both, CHECK); "revisit" = the process has an older row of the same template
step (`WorkflowStepTypes.IsRevisit`; the rows one call opens share its time, and the start record - the only row no path
opened - counts as older than them: Start → back to Start in the starting call is a return, 2026-11-11), the
rule on the entity (`TemplateWorkflowStepAction.ShownOn`). The task page offers
only the visible ones, the engine rejects a hidden one; in the design the tab shows `↺` (only on return) / `①` (only the
first time). **A path back to its own step (owner's decision 2026-12-01):** a path an action takes may lead to the step it
leaves (Save quote on the start, Receive part on a receiving step): taking the action opens that step again, a new row, a
revisit (`IsRevisit`; on Start, a task for the initiator); with a condition, the step goes round while it holds and the
branch ends when it fails. The designer makes one by dropping an action's tab on its own card or a path's end on the step it
leaves (`TargetProblemAsync` no longer refuses it), the drawings loop it round its card. A transition with
`TemplateWorkflowStepActionId = NULL` is automatic (like the exit from a Start without actions) and never leads back to the
step it leaves (`CK_TplWfTransitions_NoAutoLoop`, `TemplateWorkflowTransition.LoopsForEver`; the design tables' endpoint
says why). `DesignCheck`: a step "can never finish" unless one of its actions can end its branch - no path, or only paths
with a condition.
Engine: `Engine/WorkflowEngine`.

**Path conditions are C# code bound to the transition's GUID.** The rule is a method in the `App.Processes` project marked
`[Transition("<transition-guid>")]` that takes a single fixed request object; a transition without a rule is unconditional.
`ConditionExpression` and `Priority` were removed from the schema, the code and `db/README.md`. **Stability comes first
(README decision 8):** customer process code sees only the `App.Sdk` contract; the SDK changes only by adding; an error in
customer code affects only that process; schema changes arrive as the API's migrations (one set per database,
`App.Persistence/Engines/<Engine>/Migrations`), applied at start. New parts follow the Clean
Architecture layers and the existing patterns. The decision is always made in the backend; the frontend carries no rule
logic. Form fields become a typed C# class through code generation. The rationale for these decisions and the rejected
alternatives are in the "Architecture decisions" section of `README.md`.

**Assignments (user decision 2026-10-07, migration 0026 + 0027 + 0028).** Every "who" list has a single structure:
`Assignments` (the list; entity `Assignment`) + `Assignees` (its rows; entity `Assignee`: `AssigneeType` + a single Id,
`IsExcluded` = "–" excluded, CHECK `CK_Assignees_Target`, the same target once per list). The place that needs a list
holds a single GUID, the column on its own row: `TemplateWorkflowSteps.AssignmentId` (who does it; on Start who starts
it), `WatchAssignmentId` (who watches), `Permissions.AssignmentId` (who has the permission), `Delegations.AssignmentId`
(the delegates), `WorkflowSteps.DelegationAssignmentId` (the list a running step is currently delegated to; 0028). A list
belongs to a single owner; it is deleted when emptied (column NULL = nobody), and deleted when its owner is deleted.
Convenience on the entities `step.Assignees` / `step.Watchers` / `permission.Assignees` (NotMapped; the repository loads
them with `Include(Assignment).ThenInclude(Assignees)`). The old tables (`TemplateWorkflowStepAssignees`,
`TemplateWorkflowStepWatchers`, `User/Position/DepartmentPermissions`, `WorkflowStepDelegations`,
`Delegations.ToUserId`) were moved with their rows and deleted; the SDK's old row classes are read via a subquery in
`ProductTables`. The name "Assignments" is the user's choice. At runtime the "person who can act right now" record is
`AssignedPerson` (the resolver's result, not stored). The single place that writes lists is
`Features/Assignments/AssignmentLists` (`IAssignmentLists.ReplaceAsync`: validates the targets, makes the list match what
was asked, deletes it if empty; kinds `AssigneeTypes.Step/Start/People`); the picker's options in one place
`FlowAssigneeMapping.Choices`; reading a list `Assignees.PeopleOf(list)`; a tracked list
`IAssignmentRepository.GetListAsync`.

**An assignment isn't stored at runtime.** The assignment a step falls to (several targets per step) is resolved on every
query; whoever matches any of the targets sees it, the people of an excluded row drop out, the first action closes the
step. The target's display name is in one place too (`Assignees.LabelOf`); the designer's options come from
`DesignDto.Targets` and are searched with `<bpm-assignee-picker>`. The picker's look (Sally, 2026-09-30): the chosen ones
as rows one under another (kind badge + plain name `Name` + faint detail + ×), a rule line on top ("N assignees · 1
denied · anyone of them can act", a dashed box when empty); a **Deny** button on the row (user decision 2026-10-07; it was
"–" before and wasn't understood) denies the row: red, struck through, a "Denied" label, to undo it the row is removed
with ×; denial always wins; in texts a denied row reads "except …" (`Assignees.LabelOf`), and "Allowed / Denied" on the
Permissions page too; search results are grouped by kind, **the people first everywhere** (user decision 2026-11-15),
each kind under a heading with its count; more than 60 of them, every kind shows its first three - all kinds in sight
at once - and its heading offers "Show all" / "‹ All kinds" (Sally, 2026-11-15: one kind used to fill the list and hide
the others). **The badge colours (Sally, 2026-11-15):** one family, the ink of a kind on its tint - navy person, cobalt
position, teal department / manager / everyone, violet those resolved from the request (`--assignee-*` in
`tokens.css`; the organization chart keeps its own `--org-*`). Outside a picker a chosen target is `assigneeChip`
(badge + name; a delegation's delegates, a permission's rule).
The single place of this rule in the application is `App.Application/Features/Assignments/AssigneeResolver.cs` (namespace
`App.Application.Features.Assignments`): both "work waiting for me" (Dashboard) and "whom does this step wait for / can
nobody approve it" (flow page) use it; delegation included. Don't copy the rule into SQL or another service (the query in
`db/README.md` is only an example for manual checks). `WorkflowSteps` has no assigned-person column and the user doesn't
want one.
**Step delegation (user decision 2026-10-04, migration 0019; renamed to delegation in 0022: the assignment is in the
design, this is delegation — the assignee hands the step to others as well; a list since 0028:
`WorkflowSteps.DelegationAssignmentId` → `Assignees`, person/position/department, "–" excluded; the
`WorkflowStepDelegations` table removed):** the list's people are **added**, the design's targets and everyone's
delegates can still act; a delegate acts in place of the person who delegated, so a row denied on the step does not stop
someone acting through a delegation, dated or step (user decision 2026-11-11: not a bug, "denial always wins" is about the
step's own list); the person who can act on the step right now or an admin adds/removes them (only while the step
waits; the record stays after it is done). The resolver takes the running step too:
`Assignees.Resolve(step, initiator, rowId)` (`LoadAsync` loads the delegations of waiting steps once;
`AssignedPerson.Delegated`, "delegated" on screen). The screen side is `Features/Assignments/StepDelegationsService` +
`GET`/`PUT api/StepDelegations/{stepId}` (PUT the whole list, `SetStepDelegationsRequest`) + `<bpm-step-delegations>`
(people + picker, every change saved immediately, × asks first) (My delegations → **My tasks** → "Delegate" - user decision
2026-11-15, Sally: the person's waiting tasks, Home's list, `DelegationsDto.Tasks` with each one's delegates,
`IStepDelegationsService.DelegatesOfAsync`; the task page's "Who can act" card was removed -, the row's **Settings** dialog in
Process monitor — waiting steps + "Cancel process…"; the phone's own sheet). Dated delegation (leave) is still `Delegations`.
**Watchers (user decision + Sally, 2026-10-07, migration 0024; since 0026 the step's `WatchAssignmentId` assignment):**
person/position/department/department manager/initiator/initiator's manager; `IsExcluded` "–"; no `Everyone`; Task only.
A single resolver `Assignees.Reach` → `WatchersOf(step, initiator)`, a single label `LabelOf(Assignee)`; validation +
saving in the designer `DesignerService.AssignAsync` / `WatchAsync` (both through `IAssignmentLists.ReplaceAsync`;
`SaveStepRequest.Watchers` null = leave alone). A watcher can't do the step; while the step waits it shows on their home
page under **You can watch** (`DashboardDto.Watching` → `WatchedStepDto`: whom it waits for `WaitingOn` —
`AssignedPerson.Label`, if nobody can act `Problem` — `AssigneeResolution.NobodyReason`; no counter, a step they can do
stays in "Waiting for me"), and it drops off the list when the step is done; if the process reached that step, they see
the process (`RequestAccess`, permanently). Part of the version (`VersionStep.Watchers`, not written to JSON when empty —
so old versions don't look "changed"). Designer: **Watchers** under "Assigned to" in the panel (the same picker,
`forWatchers`, saved immediately), the card's **👁** tab (see "Process code" above; hover lists who), "Watched by" in the
flow page description. A
person/position/department used in watchers can't be deleted (`OrganizationService`); watchers that reach nobody give a
`DesignCheck` warning. Search doesn't cover watchers yet (participants + chain).

**Permission model (user decision 2026-10-04, migration 0020 + 0021 + 0023 + 0027).** No roles. A permission = a
**rule** = a `Permissions` row: `Code` + an optional process (`TemplateWorkflowId`; NULL = a general rule). A rule starts
from **nobody**: whoever is on its list, plus admins always (0023 removed the "Everyone" option and `IsOpenByDefault`; in
SDK 1.12 the property is `[Obsolete]`, always false). The list is the rule's assignment (`Permissions.AssignmentId` →
`Assignees`, 0027; it used to be three link tables): only person, position, department (user decision); Allow = an
included row, Deny = an excluded row (`IsExcluded`), **denial always wins** (user: "the deny part is the strongest"); the
screen and the API keep the old shape (`RuleExceptionDto.Level/Id/Allow`). Resolution in one place
`Features/Access/PermissionResolver.cs` → `Grants.Has(user, code, processId?)` / `Explain`: **an admin has every
permission**; if a process is given and has its own rule, that one, otherwise the general rule (the layers don't mix);
that rule's list is evaluated by the assignment resolver (`Assignees.OrganizationOnly` — without delegation —,
`DecidingRow`: an excluded row matching the person, otherwise an included row; a department doesn't pass to its
sub-departments), none of them means no. Rules are loaded tracked via `IPermissionRepository.GetRulesAsync`. The codes in
`PermissionCodes` + their names in `PermissionCatalog` + the rows a migration adds (the first one's are
`Engines/BaselineSql.cs`) change together (`StartupChecks` compares them at startup). **Since 0021 only two codes:** `admin` (all Administration pages: Organization, Delegations "all",
Process monitor, Permissions) and `workflow.design` (general + per process; the general rule also allows creating new
processes). `workflow.start`, `workflow.view` and `page.*` were removed (user decision: "the process has to be
consistent"):
- **Admin = the person sitting in the Administrator position** (user decision 2026-10-04, migration 0023; no `IsAdmin`
  column): only that position is in the `admin` rule's assignment, the position is found from `Grants.AdminPositionId`,
  DTO `OrgPositionDto.IsAdministrator`. The position can't be deleted or removed from the chart (`OrganizationService`
  `AdministratorStays`), its last person can't leave or be deleted (`AdminGuard`); adding an admin = moving the person to
  the position. The Permissions page doesn't change the `admin` rule. Since a person has a single position, a person who
  becomes admin gives up their real position (the user chose this knowingly). The first start opens the position
  (`FirstAdministrator`) and puts it under the root department if there is one; otherwise the first root department made
  takes it in (`OrganizationService.SaveDepartmentAsync`, user decision 2026-11-03: until then nobody could be moved into
  it).
- **Who starts = the process's Start step assignment list** (the single source, read from the live design; "Who can
  start" on the Start step in the designer, the same list read-only on the Permissions page): `Everyone` / department /
  position / person / department manager; every row can be "–" (excluded) with `IsExcluded` (on other steps too). The
  rule in one place `Assignees.CanStart` (`Reach`: the included minus the excluded), the gate
  `Features/Assignments/StartAccess` (`IStartAccess.CanStartAsync`, for the menu `StartableByAsync`): the start form (and
  its preview, lookups and commands), the engine, the menu and the process page ask it. Start has no request-resolved
  targets (Initiator…); if a path returns to Start, the task still goes to the requester (`TargetsOf`). A new process's Start opens with `Everyone`; a design
  whose list reaches nobody gives an error (`DesignCheck`, `Assignees.StartersOf`).
- **Who sees = participants + everyone up the management chain + admin** (not a permission). The chain runs up the
  positions' `ManagerPositionId` to the top: `Assignees.IsAbove(viewer, people)` (the read rule) and
  `Assignees.TeamOf(viewer)` (the person + everyone below them; the process page's list, search `ArchiveQuery.Readers`,
  the `participants` set in the store).

**Always at least one admin:** single place `Features/Access/AdminGuard` (saves the change in a transaction and rolls it
back if no active admin is left); the Organization service's single save and the Permissions service go through it, and
the scaffold `Users`/`Positions`/`Departments` updates and deletes go through the Organization service
(`OrganizationChanges`: its operations in one transaction; a delete is the screen's soft delete with its checks).
"Admin" isn't a role, it is the `admin` permission; a new installation's first admin is made on the setup page (below,
"Sign-in": `setup.html`, `App.Persistence/Auth/FirstAdministratorStore`, only while nobody is an administrator; until
2026-12-10 from `Setup:AdminEmail` / `AdminFirstName` / `AdminLastName` in appsettings.json). Enforcement points: `[RequirePage(AppPages.X)]` (the endpoints of admin pages),
`[RequireDesign(DesignTarget, routeId)]` (`WebApp.API/Filters`, design endpoints: `IDesignAccess` finds the process from
the Id in the route; Any = the Design list, General = a new process). The scaffold design endpoints
(`api/TemplateWorkflows|TemplateWorkflowSteps|TemplateWorkflowStepActions|TemplateWorkflowTransitions`) stay, for designers
only (2026-11-11): the same gate on a row's Id, the service asks it for a process, step or action a request names, a list
needs `Any` and holds only what the caller may design (`IDesignAccess.RightsAsync`, deleted processes too), a delete is the
designer's own (`DesignerService.Delete*Async`, its guards). Their create and update still skip the designer's other
checks (same process, report shaping, a used path moving). Screen: Administration → **Permissions**
(`permissions.html`, `PermissionsService`/`PermissionsController` `api/Permissions`; Sally, 2026-10-05): no tabs. On the
left "Default design access" (the general `workflow.design` rule) and the processes (a chip with who starts it, ✎ on those
with their own list); on the right the process's card answers two questions: **Who can start it** (the Start step's
list, read-only; below it a "Change in the start step →" button opens the step selected) and a collapsed **Design
access** (`workflow.design`'s on-screen name; "who can change its flow and pages in the designer"; whoever is on the list
+ admins, a "Left out" chip, "Set it for this process" / "Use the default again"). **Check a person** in the header gives
both answers together (`PermissionCheckDto.CanStart` + `Allowed`/`Reason`). The scaffold CRUD of the permission tables
was removed (so nobody can give themselves permissions through the API).
**Process = page:** a **Processes** group in the menu (`GET api/Me` → `MeDto.Processes`: only processes they can start
and that can be started right now — `IsStartableAsync`; **an admin sees every process**, user decision 2026-10-05; the
process page follows the same rule, 403 for a non-admin who can't start it; the rule for seeing individual records is
separate: participant + chain + admin); `process.html?id=`: Start new and the process's visible records (with a person
filter) — the list is the same as Process monitor's (`<bpm-process-list>`, `ProcessMonitorService.GetPageAsync`).
**Reports (user decision 2026-10-09, migration 0034):** a report = a process marked `IsReport` (chosen on creation, never
changes; Design → New process → "Report"). Design, page, fields (parameters) and code are the same as a process; the rules
in one place `Features/Reports/ReportRules` (`Shaping`: no actions/paths are added, `Starting`: not started — the
engine's `BeginAsync`, scheduled start; `ProblemsOf` → `DesignCheck`). It opens with the existing start form
(`GetStartFormAsync`, `StartFormDto.IsReport`), in the menu `task.html?template=` (`MyProcessDto.IsReport`); on the page
**Refresh** instead of actions (`<bpm-page>.refreshLists()`) — `page.js` calls it too (`page.refreshLists()`, e.g. after
Save in Companies) — and **Download** above every `<bpm-list>`/`<bpm-tree>` (`PageModel.downloads`). Download:
`IReportExporter` (Format, ContentType, Extension, `WriteAsync(ReportTable, Stream)` — written straight into the response
as the rows become text, never the whole file in memory, memory tests 2026-11-05; `CsvReportExporter`, a singleton
registration in DI — a new format = a new class), the cell text in one place `ReportTable.Cell`, `ReportExportService`
takes the rows from the screen's gate (`CallAsync`, `DataListService`) and answers a `ReportFile` (table + exporter + name;
the controllers send it with `CustomBaseController.CreateFileResult`); the formats `StartFormDto/DataListDto.ExportFormats`;
frontend `http.ts` → `download`.
**Background processes (user decision 2026-10-09, migration 0035):** `TemplateWorkflows.IsBackground` — not in the menu
or in "Start new process" (`MeService` filters it out), started by a scheduled start or by the API; chosen on creation
(New process → Kind: Process / Report / Background, `SaveProcessRequest.IsBackground`). **A report may be one too** (2026-11-25,
migration `ReportsOpenedFromARow` dropped `CK_TplWorkflows_Kind`; `DesignerService` no longer refuses it): not in the menu, opened
only from a row button (`[RowAction]` → `RowButtonsAsync`, which looks at neither flag) - `ReportRules` still keeps it from being
started (the package's "Item history", made in `db/package-inventory.sql`). The web's New process dialog offers one kind, so such a
report is made through the API (`POST api/Design/Processes` with both flags) or the package's SQL.
**Files (user decision 2026-10-08, migration 0033; images first):** `Files` (dbo) is metadata only — `Sha256`, `Size`,
`ContentType` (from the first bytes, `FileTypes`), `FileName`, `ActorId` (the uploader); entity `UploadedFile` (not
`File`: it clashes with `System.IO.File`). The content is in `IFileStore` under its SHA-256 name
(`App.Persistence/Files/LocalFileStore`, root `Files:Path`, `App_Data/Files` if empty; later Azure/S3 behind the same
interface). **An upload is never whole in memory** (memory tests, 2026-11-05): `FilesService.UploadAsync` reads it in 64 KB
pieces into `IFileStore.Begin()` (`IFileUpload`: a temporary file under `<root>/incoming`, moved to its name by `KeepAsync`,
deleted when disposed without it), counts its SHA-256 on the way (`IncrementalHash`) and keeps only its first bytes to tell
what it is (`FileTypes.HeadLength`). Ownership isn't in `Files`: the owner keeps it in its own link table (an item image `process.ItemFile`,
`Kind` = Image). **Reading only through a link:** `GET api/Files/content/{token}`; the token is issued by the screen that
shows the file — every SDK `FileRef` in a response is written as `{ id, name, url }` by `FileRefJsonConverter`
(`IFileLinks` = `WebApp.API/Extensions/FileLinks`, Data Protection, lifetime `Files:LinkMinutes`); since `<img>` can't
send headers, the link itself is the right to read. Upload `POST api/Files` (multipart; `FilesService`: type, size
`Files:MaxBytes`). A new file entering a form: if it is already in the form, is the sender's own upload, or came with its
link (`FileGate`, `PageRules.TakeAsync`), and a field holds at most `Files:MaxPerField` (20). Field type `Files`
(`FieldDataTypes.Files`, value `[{ id, name }]`, C# `List<FileRef>`; the value sent to the screen from one place
`FormValues.ForScreen`; `<bpm-field>` `FilesEditor`: add, ← → reorder, ×; the first = the main one). **Any file since
2026-11-20 (user decisions, README To do #8):** a Files field takes any file but one that runs (the editor uploads with
`attachment=true`, as chat and tickets; no "pictures only" setting - a process that wants pictures says so in its
`[Validate]`); a picture shows, any other file is a card (its kind, name, size) that downloads it - in the form, on a
submitted step and in a list cell (`<bpm-tree>`: a picture's thumbnail or the file's kind). Which is which: every FileRef
a screen gets is written as `{ id, name, url, isImage, size }` (`FileRefJsonConverter` + `IFileFacts` =
`App.Persistence/Files/FileFacts` - read from the file's Files row once, then kept in memory, at most 20,000: a Files row
never changes), and an upload answers with them (`UploadedFileDto`); a FileRef without them is a picture (every Files
field held pictures before). **Rules:** no versions (a new upload is a new file); × takes a file out of a form - only its
reference goes, the row and the content stay, and a submitted step keeps its own for good; **nothing deletes a file no
record refers to any more** (user: no clean-up; only chat retention and a replaced profile picture delete files, through
`IFileCleanup`, as before); a full disk answers 507 "The server has no room left for files" (`FilesService.DiskFull`);
virus scanning is the customer's antivirus on the files folder (an upload whose temporary file it takes away fails),
none built in. **Administration → Files** (`files.html`, `AppPages.Files`, admin; `POST api/Files/Check` →
`Features/Files/FileCheck`): reads every Files row in pages and every content once as a stream (a 16-byte key per
content kept) and says which are Missing from the folder or Changed (their SHA-256 differs) - the first 100 listed, all
counted; it never deletes or mends; leaving the page stops it. Backup: DB + the file folder. Small copies of pictures,
S3 / Azure behind `IFileStore` and search inside files: later (README "To do" 8 and 17).
**Menu groups (user decision 2026-10-08, migration 0032):** a single level under Processes: `TemplateWorkflowGroups` (Id,
Name unique, SortOrder) + `TemplateWorkflows.GroupId` (NULL = no group, directly under Processes). A group holds the
process itself and its lists (`[DataList]`); a group is visible to whoever can open at least one item in it (the menu's
group rule; no new permission). `MeDto.Groups` + `MyProcessDto.GroupId` + `DataListMenuDto.GroupId`; `app-sidebar.ts`
draws nested groups. The rules in one place `Features/ProcessGroups/ProcessGroupsService` (name unique, a group with
processes isn't deleted, only an admin changes them; designers can see them): `api/ProcessGroups` (GET `?process=`, POST,
PUT `{id}`, PUT `Order`, DELETE `{id}`, PUT `Process/{templateId}`). Screen: Design → the **Menu groups** dialog, a Group
column in the Design list, process Settings → a **Menu group** choice (saved immediately). Not part of the version; "Menu
group" in the audit log.
The home page also has a **Start new process** dialog (back at the user's request, 2026-10-05): no separate endpoint, it
shows those with `CanStart` from the same `GET api/Me` list (the old `Processes/Startable` was removed). Identity: the
signed-in person (see **Sign-in** at the end), read through `ICurrentUser` (`ClaimsCurrentUser`). **The menu is decided in the
backend (user decision 2026-10-05):** which page needs which permission is in one place, `Features/Access/AppPages`
(search: everyone; organization, delegations, process-monitor, permissions: `admin`; design: `workflow.design`). The menu
gets it via `GET api/Me` → `MeDto.Pages` (`app-sidebar.ts` only holds label, address, order; Home `always`), and the
controllers are protected from the same catalog with `[RequirePage(AppPages.X)]`
(`WebApp.API/Filters/RequirePageAttribute`; the old `[RequirePermission]` was removed) — a page shown in the menu opens,
one not shown gives 403. Since every page is a fresh load, the menu is drawn immediately from the last `MeDto` kept in the
tab (`main.ts` → `loadMenu`, `sessionStorage` `bpm.menu.<userId>`) and redrawn only if the answer differs; groups opened
or closed by hand also persist for the tab (`bpm.menu.open`). `api/Me` works with a single read: the start lists via
`IStartAccess.StartableByAsync` → `GetStartStepsAsync` (Start steps only), the lists use the same set
(`DataListService.MenuAsync(…, mayStart)`; 2026-10-09: 1.5 s → 0.1 s). A new page = a row in `AppPages` + a label in
`ITEMS`.
**Pitfall:** `GenericRepository.GetAllAsync` returns **tracked** entities (Where/GetAll untracked); since the permission
filter loads the rules tracked, the permission row to edit is taken from `GetAllAsync` (the same object), otherwise EF says
"already being tracked".
**Request read rule (2026-10-03):** who sees a request (flow, task page, values) — single place
`Features/Access/RequestAccess` (`IRequestAccess.CanReadAsync`): the requester + everyone who took an action on its steps
(`WorkflowStepActions.ActorId`) + whoever can do its open task right now (the resolver) + everyone above them in the
management chain (2026-10-04, `Assignees.IsAbove`) + `admin`. A former assignee who never acted doesn't see a finished
request. `TaskService.GetAsync`, `InstanceFlowService.GetAsync` and `StepDelegationsService.GetAsync` (who can act on a
step, 2026-11-11) return 403; the endpoints that fill the page
(preview/lookup/command) additionally check `CanActAsync` (a command marked `ReadOnly`, SDK 1.17: the read rule alone). The scaffold CRUD of the runtime tables
(`WorkflowInstances|WorkflowSteps|WorkflowStepActions` service/controller, the nested endpoints in the template and user
scaffolds) was removed: only the engine writes these records.

**Ticket tracking (user decision 2026-10-13, migration 0041–0043 schema + 0044 seed data, 0054 project workflows and codes;
all five phases of the screens are written):** part of the core product (not a package), its tables are in `dbo`. **A project has tickets:**
everything that belongs to a project is `Project…` (`Projects`, the central table `ProjectTickets`, `ProjectTicketTypes`,
`ProjectTicketComments`, `ProjectTicketFiles`, `ProjectTicketChanges` + `ProjectTicketChangeItems`), the shared
definitions independent of a project are `Ticket…` (`TicketTypes`, `TicketPriorities`, `TicketStatuses`,
`TicketWorkflows`, `TicketWorkflowTransitions`). Person/position/department, permissions (`Permissions.ProjectId`;
process and project scope can't be combined), the "who" list, `Actors` and `Files` are existing structures; the ticket
workflow is **separate** from the process engine (the status on the ticket's row, the allowed moves in the transition
table). Not stored: the key text (`Projects.Code` + `Number`), the ticket's workflow (from `ProjectTicketTypes`), the
workflow's statuses, a change's new value (history keeps only the outgoing value; the current value is only on the ticket's
row). "Who has the ticket" is `OwnerUserId` (Assignee on screen); who can move it is a permission. All three stages are
applied (24 tables): 0041 the ticket record and workflow; 0042 board and sprint (`ProjectBoardColumns`,
`ProjectBoardColumnStatuses` — a status sits in one column per project, one board per project —, `ProjectSprints` — its
state from its dates, one active per project —; on the ticket `ProjectSprintId`, `BacklogRank`, `StoryPoints`); 0043
links (`TicketLinkTypes`, `ProjectTicketLinks`), labels (`ProjectLabels`, `ProjectTicketLabels`), time
(`ProjectTicketWorklogs`, `EstimateMinutes`), custom fields (`TicketFields`, `TicketFieldOptions`,
`ProjectTicketTypeFields`, `ProjectTicketFieldValues` — the value in exactly one of the typed columns), watchers in the
shared "who" list (`ProjectTickets.WatchAssignmentId` → `Assignments`; no separate table), starting a process from a
ticket `WorkflowInstances.ProjectTicketId`. Details in `db/README.md` "Work tracking".
**Code (phase 1, 2026-10-13; `App.Application/Features/Projects`):** the UI word is **ticket** (not "issue").
Single-place rule classes: `ProjectAccess` (a person's right in a project: `project.admin` ⊃ `project.work` ⊃
`project.browse`; the project lead manages without a row; admin everything; the general `project.admin` opens new
projects — no filter on the endpoints, the service asks the same class because the right also travels in the screen
data), `TicketBook` (the **single gate** that writes tickets: create + number, field, status move, rank, delete; a
history row on every write; under a project/ticket lock `IAppLocks`, one transaction — no other code writes to
`ProjectTickets`), `TicketFlow` (the workflow's statuses, the allowed transitions from a status), `TicketColumns` (the
columns written to history and their names; the writer and the reader use the same list), `TicketKeys` (`ERP-12`),
`BacklogRanks` (sparse ranks; when no room is left, `IProjectTicketRepository.RenumberAsync` writes only the rank
column; neighbours in the other order - reordered by someone meanwhile - answer 409 "Reload" and renumber nothing,
2026-11-11), `BoardLayout` (columns; a new project's board = one column per workflow status). Screen services
`ProjectsService`, `BoardService`, `TicketService`; endpoints `api/Projects` (list, `NewForm`, `{code}/Board`,
`{code}/Board/Moves`, `{code}/TicketForm`, `{code}/Tickets`) and `api/Tickets/{key}` (per field
`PUT { field, value }`, `Transitions/{id}`, `Comments`, `Files`); every write returns the current screen data. A general
rule = a rule with **neither** a process nor a project (`Grants.IsGeneral`). A shared lock: `App.Persistence/AppLocks`
(`sp_getapplock`; process data's `Lock` calls it too). Setting `Tickets:DoneDaysOnBoard` (`TicketOption`, default 14;
not written to the customer's `appsettings.json`). **Pitfall:** the Swagger schema name = the class name; a second DTO
with the same name (even in another namespace) breaks Swagger and `npm run types` (`PersonOptionDto` already existed, we
used it). Frontend: **Projects** is one page in the menu among the single pages, like Chat (user decision 2026-10-29: the projects
are listed on it, not each in the menu; every project page marks it, `active="projects"`), `projects.html`,
`board.html?project=`, `backlog.html?project=`, `ticket.html?key=`; `<bpm-project-tabs>` (the project bar: Board, Backlog,
Tickets, Settings), `<bpm-ticket-create>` (event `ticket-created`; presets
`parentId`, `kind`, `sprintId`); styles `css/projects.css`, colours `--ticket-*` (status category), a person's initials
`dom.ts` → `avatar()`, a dropdown menu `dom.ts` → `showMenu()`. On the board the columns a card can go to come from the
backend (`BoardDto.moves`, the card's `moveKey`); on drop "Saving…" and the board is redrawn from the response (no
optimistic update); the filters only narrow the view. **Pitfall (2026-10-13):** when a drag starts (`dragstart`) nothing
may move — Chrome ends the drag immediately if the held element slides out from under the cursor (cards couldn't be
grabbed by their top part: the column's hint row appeared at that moment and pushed the cards down). The hint now sits in
the column header, always laid out and only hidden (`visibility`); the markers during a drag are things that don't change
the layout (border, shadow, opacity). Attachments are images only for now (the product's file rule).
**Backlog and sprint (phase 2, 2026-10-13; schema unchanged):** the sprint's rules in one place `SprintRules` (its state
from its dates: Future / Active / Closed; a new sprint's name; the start condition — not started, no other running one in
the project, at least one ticket in it; the end day after the start; the display order). **What gets planned is a
standard ticket:** only a standard ticket takes a sprint and points (`TicketBook`: `SprintProblemAsync`,
`SetPointsAsync`); a sub-ticket's sprint is its parent's (not stored), an epic has none. Added to `TicketBook`: the fields
`sprint` / `points` (`TicketFields`), `PlanAsync` (dragging in the backlog: sprint + rank as one change),
`LeaveSprintAsync` (moves a sprint's tickets in bulk, each with its own history row, one transaction: on close the
unfinished ones, on delete all of them — deleted tickets too, so no FK remains); history is written with `RecordAsync` +
`CommitAsync`. Screen service `BacklogService` (`api/Projects/{code}/Backlog`, `Backlog/Moves`, `{code}/Sprints`;
`api/Sprints/{id}` `PUT`/`DELETE`, `Start`, `CompleteForm`, `Complete`): moving a ticket needs `project.work`, creating /
starting / closing / deleting a sprint `project.admin`; every write returns the current `BacklogDto`. Shown in the
backlog: the standard tickets of open sprints (finished ones included) and the unfinished standard tickets that are in no
open sprint. When a sprint closes, the finished tickets stay in it, the unfinished ones go to the backlog / a not-started
sprint / a new sprint; only a not-started sprint can be deleted (the row is really deleted, its tickets return to the
backlog). **Board:** if a sprint is running, only its tickets and their sub-tickets (`BoardDto.Sprint`, finished ones
too), otherwise all tickets as before; a ticket created from the board enters the running sprint. Frontend:
`backlog.html` (`<details>` sections, row dragging, the sprint dialog `#sprint-dialog` — Edit and Start are the same
dialog), `<bpm-sprint-complete>` (the same dialog on the board and the backlog; event `sprint-completed`, its detail a
`BacklogDto`), shared helpers `dom.ts` → `dropSpot` (where the dragged thing lands) and `personFilter` (the person filter),
the chips `.ticket-points` / `.ticket-priority`. **Colours (redesign 2026-10-29):** a board column by its first status's
category, a type's square by its kind, the priority by `PriorityLevel` on `BoardCardDto` / `BacklogTicketDto` (1 the most
important … 5; `Features/Projects/PriorityLevels`: the priority's place in `TicketPriorities.SortOrder`, spread over however
many there are — derived on every read, no column; the frontend's one chip `dom.ts` → `priorityChip`).
**Phases 3–5 (user decisions 2026-10-30, migration 0054):**
**A project owns its workflows:** `TicketWorkflows.ProjectId` (NULL = a template of Administration, set = that project's
own; a composite FK lets a project use only its own); a new project copies the chosen template (`TicketWorkflowBook.CopyAsync`),
and the one writer of a workflow is `TicketWorkflowBook.SaveAsync` (statuses and moves as a whole list; a status with
tickets in the project cannot leave it; no move to itself; one move per from → to and per from → name; not "any status"
and a single status to the same target). **A status's settings** (owner, 2026-12-10, migration `TicketStatusSettings`): in
Administration's list each status has its category (to do - the start, in progress - in between, done - closing), **Passive**
(`TicketStatus.Ispassive`: no ticket moves into it - `TicketMoveRights.ForAsync` leaves those moves out everywhere and
`TicketBook.MoveAsync` refuses one, 409 `tickets.moveToPassive`; the tickets in it may leave; `TicketWorkflowBook` refuses it as a
start or added to a workflow anew, kept where it is; Administration refuses making a workflow's start passive) and **Notify**
(`Notifyassignmentid`, its own list written through `AssignmentLists`; `DefinitionItemRequest.Passive` / `Notify`, null keeps
them). An administrator makes a company status from any workflow editor: `POST api/TicketSettings/Statuses` (`NewStatusRequest`
→ `SettingsStatusDto`; a project's editor offers it with `ProjectSettingsDto.CanAddStatus`). Tests
`Features/WorkTracking/StatusSettingsTests`. **Each type its own workflow** (owner, 2026-12-10; no schema change -
`TicketSetupTypes.TicketWorkflowId` was always per type, a company setup chose it per type): an independent project adds workflows
of its own (`POST api/Projects/{code}/Workflows`, `TicketWorkflowBook.NewAsync` - the one start of a new workflow, a template's too:
the first "to do" status not passive, no moves, a name unique among its owner's), gives a type one of them (`PUT
.../Types/{typeId}/Workflow`, `SetTypeWorkflowRequest`; under the project's lock, refused while a ticket of the type is in a status
that workflow lacks) and removes one no type follows (`DELETE .../Workflows/{id}`, soft). `SettingsTypeDto.WorkflowId`; the settings
list the project's own workflows a type follows or not, the board only the followed ones' statuses. Tests
`Features/WorkTracking/TypeWorkflowTests`. **Who may take a move** (owner's decision 2026-12-10, migration `TicketMoveWho`,
README "To do" 5 - it reopened the "workflow conditions" dropped on 2026-11-06): `TicketWorkflowTransitions.AssignmentId`,
the move's own list (`Assignments` + `Assignees`, `AssigneeTypes.People`; empty - whoever may move tickets), written by
`SaveAsync` through `AssignmentLists` (`WorkflowMoveRequest.Who`: null keeps a kept move's list, `[]` removes it; a
deleted move's list goes with it) and copied with a template (`AssignmentLists.CopyOf`); SDK row
`TicketWorkflowTransition.AssignmentId`. The one rule, `ITicketMoveRights` (`Projects/TicketMoveRights.cs`): on top of the
project's `ticket.transition`, `Grants.Lets(user, list)` - no rows: everyone; an administrator always; else the deciding
row, a denied one winning. The board, the Tickets list and the ticket page offer only the moves the person may take
(`TicketFlow.MovesFrom(..., mayTake)`), `TicketBook.MoveAsync` refuses another (403 `tickets.moveNotYours`; bulk changes
go through it); the editors get each move's list (`SettingsMoveDto.Who`, one mapping `SettingsMoveDto.Of`) and the
targets (`WhoChoices`, `ITicketMoveRights.WhoAsync`); the audit log names the list "Ticket move ...: who may take it".
Tests `Features/WorkTracking/MoveWhoTests`. **Where the boxes sit** (owner's decision 2026-12-10, migration
`TicketWorkflowPlaces`, README "To do" 6 A): `TicketWorkflowPlaces` (workflow, status, X, Y; unique per status; not audited -
only the look), written by `SaveAsync` from `SaveWorkflowRequest.Places` (null keeps them; a status not named keeps its
place; a status leaving the workflow takes its place with it), copied with a template; `SettingsWorkflowDto.Places`
(`SettingsPlaceDto.Of`); SDK row `TicketWorkflowPlace`. Tests `Features/WorkTracking/WorkflowPlaceTests`. **The code can change:** `ProjectAccess.Find(code)` looks in `Projects.Code`,
then in `ProjectFormerCodes` (the old codes; a code is free in neither, under the lock `TicketBook.CodesLock`); pages
opened with an old code put the current one in the address. Screen services: `TicketListService` (`GET {code}/Tickets`,
`TicketListQuery`: filtered, sorted and cut in the database), `ProjectSettingsService` (`GET {code}/Settings`,
`PUT {code}`, `DELETE {code}`, `PUT {code}/Types`, `PUT {code}/Types/{typeId}/Fields`, `PUT {code}/Board`,
`PUT {code}/Workflows/{id}`; only a project administrator), `TicketSettingsService` (`api/TicketSettings`, Administration
→ Work tracking, `admin`: the company's types, priorities, statuses, link types, custom fields — a used one is not removed
nor its kind / category / data type changed — and the workflow templates). **On the ticket:** `TicketBook` also writes the
fields `type` (same kind, a type the project uses whose workflow has the status), `estimate` and `field:<id>` (a custom
value; its history item keeps the field's Id, `TicketValues` reads and shows values and durations), the watchers
(`SetWatchersAsync`, people only — user decision; the list is `ProjectTickets.WatchAssignmentId`; only people who may browse
the project: one who no longer may, or was removed, is not shown, blocks no change and drops out when the list is next
written or the ticket moves to a project they cannot browse - only the people added are checked, 2026-11-11) and `CopyAsync` (type,
priority, title, description, parent, labels, custom values; a "clones" link); `TicketParts` writes the ticket's own rows:
labels (a new name makes a project label; 20 at most), links (by key, to a ticket the caller can see, any project but an
archived one; a link whose other ticket is in a project the caller cannot browse, or a removed one, is neither shown to them
nor removed by them - `TicketService.LinksOf`, 2026-11-11), work
logs (removed by whoever logged it or an administrator). Endpoints `api/Tickets/{key}/Labels`, `Links`, `Watchers` (one
who may only see the project adds or removes only themselves; nobody in an archived one), `Worklogs`, `Copies`. Custom fields: a type's fields per
project in `ProjectTicketTypeFields` (required ones asked by Create ticket, `TicketFormDto.Fields`). Watchers hear of
comments (`TicketNotices`, live and in the inbox). **A process from a ticket:** `StartProcessRequest.TicketKey` (someone
who may work in the project) → the engine writes `WorkflowInstances.ProjectTicketId` in the start's own save;
`TicketDto.Processes` / `Startable`, `InstanceFlowDto.Ticket` (only for someone who can see the project). **Home:**
`DashboardDto.MyTickets` / `MyTicketCount` (unfinished, given to the caller, the due soonest first). **Permissions:** the
project codes are rules on the Permissions page (`PermissionsService`, `RuleKey.ProjectId`; a project administrator sees
and changes only their projects' rules, `AppPages.Permissions` = `project.admin`), "Everyone" is a level, and
`AssigneeType` `DepartmentTree` = a department with its sub-departments (`AssigneeResolver.Below`; `Department` alone
stays the department only). **Pitfall:** a row EF inserts with its parent in one save needs the relation modeled
(`HasOne<ProjectTicket>()` on labels, values, work logs; `HasOne<ProjectTicketType>()` on type fields) — otherwise the
child may be inserted first and the FK refuses it. Frontend: `tickets.html`, `project-settings.html`,
`ticket-settings.html`, `<bpm-workflow-editor>` (`ts/components/workflow-editor.ts`, a project's and a template's
workflow), the ticket page's Linked tickets / Processes sections, Watch, Copy, Labels / Watchers / custom fields in
Details, Time tracking and a Work log tab; `task.html?template=&ticket=`; coloured sections `data-tone` (Sally
2026-10-30). **Search by key:** `SearchService` reads a query that is a ticket key of an existing project (ERP-12, a
former code too) as that ticket only — `SearchResultDto.TicketKey` + `Tickets` (`SearchTicketDto`, when the caller can
see the project; a moved ticket's current key only for someone who may browse where it is now - anyone else gets the key
asked, as for a number no ticket has, 2026-11-11); a key of no project is searched as words. The phone has work tracking too (`Mobile/CLAUDE.md`).
**The full work tracker (the work tracking plan, user decisions 2026-11-06; P0-P3 and the last four).** **P0 (2026-11-06, migration
`TicketSearch`):** a ticket takes **any file** but one that runs (the ticket page uploads with `uploadAttachment`;
`TicketFileDto.IsImage` / `Size`: an image is shown, any other file is a card that downloads it); **words find tickets**
(`ITicketSearch`, `TicketSearchText`; `SearchResultDto.Tickets` for words too - the projects the caller may browse, above the
processes); **the screens follow each other**: `ITicketNews.ChangedAsync(projectId, ticketId?)` after every saved change
(TicketBook after its commit, not inside a caller's transaction - the caller tells after its own; the comment, file and part
writers; sprints; project settings) sends "ticket.changed" { projectId, ticketId } to the people online who may browse the
project (`IPresence.Online` + `ProjectAccess`); board, backlog, list and ticket pages read again (`ts/live.ts` →
`followProject`; the phone's `ScreenData.hears`).
**P1a (2026-11-06, migration `ProjectTemplates`):** a project starts from a **template** (`ProjectTemplates`, data the
administration edits: Scrum, Kanban, Bug tracking; Task tracking, Project management; `CreateProjectRequest.TemplateId` - without
one, the old path with every feature) and turns **features** on: Backlog, Sprints, Estimation (`ProjectFeatures`; the rules in one
place `ProjectFeatureRules`: Sprints need the Backlog, Sprints go off only when none runs; turning them off rewrites nothing -
without Sprints the backlog shows no sprint and every unfinished ticket in the backlog, its drag only orders and a ticket keeps
its not-started sprint, which comes back with Sprints, 2026-11-11). **Scrum or Kanban is derived** (Sprints
on or off): `BoardService` shows the running sprint only with Sprints, `BacklogService` refuses without Backlog (sprints without
Sprints), `TicketBook` refuses a sprint without Sprints and points without Estimation; `ProjectHeaderDto.Features / Tone /
IsArchived` tell the screens. A project has a description, a category (`ProjectCategories`), a colour (`ProjectTones`) and can be
**archived** (`Projects.IsArchived`: `ProjectAccess.RightsOf` takes the work and the changes away; `MayUnarchive` brings it back;
`PUT api/Projects/{code}/Archived`); a removed project waits in the **trash** (`GET api/Projects/Trash`,
`POST api/Projects/Trash/{id}/Restore`; who may create projects; no purge - the records stay). Administration: `PUT
api/TicketSettings/ProjectTemplates`, `PUT api/TicketSettings/Categories`.
**P1b (2026-11-06, migration `TicketSetups`) - the two project kinds:** a project's types, their workflows and their fields
are a **setup's** (`TicketSetups` / `TicketSetupTypes` / `TicketSetupFields`, until then `ProjectTicketTypes` /
`ProjectTicketTypeFields`). A **shared-setup project** points to a company setup (`Projects.TicketSetupId`; `CreateProjectRequest.SetupId`):
its types, workflows and fields are changed only in Administration (`PUT api/TicketSettings/Setups`; a change reaches every project
sharing it; a type leaves or changes its workflow only when no ticket is in the way; a shared setup stays); its own settings refuse
them (409, `ProjectKinds.Shared`). An **independent project** points to none and uses its own (`TicketSetups.ProjectId`) - every
project made before is one, so nothing changed for them. The kind is derived (`ProjectKinds.IsIndependent`, `ProjectHeaderDto.IsIndependent`);
the one reader of "which setup" is `IProjectSetup` (`SetupIdOf`, `ProjectsOf`). `TicketWorkflowBook.SaveAsync` checks every project using a
workflow (a company workflow in a shared setup too). Types, statuses and fields have an owner (`ProjectId` NULL = the company's;
Administration lists only those). Not yet: a project's own types/statuses/fields made in its settings, switching a project's kind.
**P1c (2026-11-06, no schema change) - detailed permissions:** `TicketPermissions` (Create, Edit, Move, Assign, Can be assigned, Plan,
Link, Manage watchers, Delete; comments add / edit own / edit all / delete own / delete all; attachments add / delete own / delete all;
work logs add / delete own / delete all; Manage sprints), each a `Permissions` rule like any other - the project's own, else the general
one - and, while none is written, its base right (Work or Admin), so nothing changes until someone writes one. The one evaluator is
`ProjectAccess.RightsOf` → `ProjectRights.May(code)` (the lead may do everything, an archived project nothing, and nobody who
cannot browse the project anything - a rule naming Everyone never reaches past browse, so the move form, a move there and who
can be assigned follow it, 2026-11-11); the screens get
`ProjectHeaderDto.Allowed`. Every write asks its code (`TicketService.Needs`, the board's move, the backlog's plan, the sprints).
Rules: `GET/PUT api/Projects/{code}/Permissions[/{permission}]` (who administers the project), the company defaults
`GET/PUT api/TicketSettings/Permissions[/{permission}]` (an administrator); `ProjectPermissionsService`. Not yet (P1c-2): named access
schemes shared by several projects, custom roles.
**P2 (2026-11-06, no schema change) - rich text:** a ticket's description and its comments are a document of our own, never
HTML: `{"v":1,"blocks":[...]}` - paragraph, heading 1-3, list (bullet / number / check), quote, code (language), panel (info / note /
success / warning / error), rule, table (50 x 20 at most), image (one of the ticket's own pictures, `TicketImages`); inline text with
marks b / i / s / u / code and a link (http, https, mailto only), a mention, a line break; 256 KB and 6 levels at most. The one class is
`Features/Projects/RichText` (`Normalize` checks and writes the one form - a text of plain paragraphs is kept as **plain text**, as every
text was before, so an older phone still reads it -, `MentionsOf`, `FilesOf`, `PlainOf` for search and notifications, `KeepImages` for a
copy); a stored text that is not a document is read as plain text (paragraphs, `<@Id>` mentions), so nothing was migrated. TicketBook
checks the description, TicketService the comments; mentions (`TicketMentions`), the searched text (`TicketSearchText`) and the
notifications' text read it. Web: `ts/rich-text.ts` (the model) + `<bpm-rich-editor>`; the phone shows it (`RichTextView`) and edits
only a plain one.
**P3a (2026-11-06, migration `TicketDetails`) - ticket details:** a **resolution** (`TicketResolutions`, Administration `PUT
api/TicketSettings/Resolutions`) follows the status - the one rule `TicketResolutionRule`: entering a Done status gives the first of the
list unless one is set, leaving takes it away, none is set by hand on a ticket that is not done (field `resolution`, needs Move);
`TicketDto.ResolvedAt` is derived from the history. New fields through `TicketBook` (with history): `startdate`, `flagged`, `remaining`,
`environment` (rich text). **Versions and components** are a project's (`ProjectReleasesService`: `GET api/Projects/{code}/Releases`,
`PUT {code}/Versions` - the whole list, a removed one leaves its tickets -, `PUT {code}/Versions/{id}/Released` - releasing may move the
unfinished tickets' fix version to another -, `PUT {code}/Components`; who administers the project); a ticket's through `TicketParts`
(`PUT api/Tickets/{key}/Versions` { kind Fix / Affects, ids }, `PUT {key}/Components`; an archived version takes no new ticket). Votes
(`PUT {key}/Vote`, anyone who may see the project), web links (`POST/DELETE {key}/WebLinks`, Link) and comment reactions (`POST
api/Tickets/Comments/{id}/Reactions`, the chat's emoji rule; Add comments). Board and backlog cards carry `IsFlagged`.
**Moving a ticket to another project (2026-11-06, migration `TicketFormerKeys`):** `TicketBook.MoveToProjectAsync` (both projects' locks in
id order, then the ticket's): the next number there, the old key kept in `ProjectTicketFormerKeys` (it still opens the ticket; its number is
never given again - `LastNumberOf`), its sub-tasks with it (their type if used there, else the first sub-task type; their status if in the
workflow, else its first), its sprint, versions, components and an epic parent left behind, labels by name, custom values where the type
there has the field, the watchers who may browse the project there; a sub-task does not move alone, an epic with tickets under it does
not move; its history names a former project (and a parent's key there) only to someone who may browse it - "another project",
2026-11-11. `GET api/Tickets/{key}/MoveForm` (the
projects the caller may create tickets in, the types of its kind and their statuses), `POST {key}/Move` (Edit here, Create there). **The one
reader of a key is `ProjectAccess.FindTicket`** (a former code of the project, a former key of the ticket): the ticket page, links, search,
a process started from a ticket. **Options follow the permissions (2026-11-06):** the choices a screen gets are filled by the permission
each is for (moves: Move; people: Assign; priorities, types, labels, versions, components: Edit; link types: Link; resolutions: Move) - no
longer by the Work right; removing a row of the ticket (an attachment - `TicketFileDto.CanRemove` -, a work log) is anyone's with "all",
one's own with "own" (`TicketService.MayRemove`); a card's new place in its column needs Plan or Move.
**The last four (user narrowed the plan, 2026-11-06; migration `BoardFilters`):** **saved filters** - `ProjectFilters`, the one
filter rule `TicketFilter` (`Apply`: what a `TicketListQuery` lets through, in the database - the Tickets list, the saved filters and the
board's quick filters all ask it; `Owner = "me"` is the caller; `Store` / `Read` the saved JSON); `ProjectFiltersService` (`POST/PUT/DELETE
api/Projects/{code}/Filters[/{id}]`; a person's own or shared, changed only by them; the board's - `UserId` NULL, 10 at most - by who
administers the project); `TicketListDto.Filters`. **The board:** a column's limit (`WipLimit`, `BoardLayout.OverLimit`: a warning, never
refused), epic swimlanes (`BoardCardDto.EpicId` - a sub-task's is its parent's -, `BoardDto.Epics`; assignee lanes from the cards), quick
filters (`BoardDto.QuickFilters`: the cards each lets through, decided in the backend). **Bulk change:** `TicketBulkService` (`POST
api/Projects/{code}/Tickets/Bulk`; status, owner, priority, sprint, labels add/remove, fix version, delete; 100 at most; each ticket
through its own writer in its own save, `IUnitOfWork.Discard()` between them, so one that fails stops nothing; the permission is the
ticket page's - `TicketPermissions.ForField`; labels and versions keep no history, as on the ticket page). **Sprint reports:**
`SprintHistory` (pure: walks a ticket's history back from now - each change says what the ticket was from then on, then undoes its old
values - into states; burndown = open points per UTC day, velocity = points in the sprint at its start / done points in it at its
completion; the completion moves its unfinished tickets at the sprint's own `CompletedAt`, and at that moment a ticket that left is
counted as it was just before - `AtCompletion`) and `SprintReportService` (`GET api/Projects/{code}/Reports?sprint=`; needs Sprints and Estimation; nothing stored); web
`reports.html`, own SVG. **Work reports** (owner, 2026-12-10, README "To do" 6 C-F; nothing stored, everyone who may see the
project): `ProjectReportsService` (`GET api/Projects/{code}/Reports/Version?version=` - its tickets by fix version and category,
what it shipped by type, its burndown of tickets and points still open per UTC day from its start day, else its first ticket's,
to now or its release day, a year at most; none asked: the first not released, else the last -, `.../Components` - per component
its tickets open and done, points open, estimate and time spent, the tickets without one in a row of their own, `ComponentId`
null -, `.../Time?from&to&group&person` - the work logged in the period by `person|ticket|component|version|day|week` (ISO weeks;
a ticket with several components or versions: its first by name; by ticket also its estimate and all its time spent), `.../Time/File?...&format`
the same through `ReportExport.Of` (the one exporter path the process reports use) -, `.../Performance?from&to` - per person the
tickets assigned to them now that got done in the period, their points, the time they logged, estimate accuracy (estimate ÷ time
spent of those tickets, %) and their average cycle -, `.../Flow?from&to` - per day created, resolved and each status's count at its
end, and the cycle of each ticket done in it, average and median). The period: UTC days, the last 30 by default, refused backwards
or longer than 366 days. What a history says is one place, `WorkReportRules` over `SprintHistory.StatesOf`: done from the start
of its last stretch in a done status (`DoneAt`), started when it was first in a status of work (neither "to do" nor done), the cycle from there (or, never started, its
opening) to done,
a resolution each move into done from a status that is not, a day's end state (`AtEndOf`). The board's lanes by component
(`BoardCardDto.Component`, its first by name) and the Tickets list's filter (`TicketListQuery.Component`: an Id or `none`;
`TicketListDto.Components`) are `TicketFilter`'s. Tests `Rules/WorkReportRuleTests`, `Features/WorkTracking/WorkReportTests`.
**The code host** (owner, 2026-12-10, README "To do" 6 G; migration `CodeHost`, db/README.md): the company's administrator chooses
GitHub, GitLab or Azure DevOps in Company settings (`PUT api/CompanySettings/CodeHost` - null: none, its secret goes too; `POST
.../CodeHost/Secret` a new one; `CompanySettingsDto.CodeHost` → `CodeHostDto`: the hooks' address - `Server:Address` +
`api/CodeHost/Hook`, `AddressProblem` -, the secret, `SecretProblem` when this server's keys cannot read it, Azure's header). **The way
in is the host's hooks** (decided at the phase's start: nothing read from the host, nothing asked of it again and again; reading its
history is not now): `POST api/CodeHost/Hook` (`CodeHostController`, anonymous, 25 MB, two read at a time) → `CodeHostService.ReceiveAsync` - 404 while
no host is chosen (the body is not read then), 401 unless signed with the secret (`CodeHostHooks.IsSigned`: GitHub's `X-Hub-Signature-256` HMAC-SHA256 of the
body, GitLab's `X-Gitlab-Token`, Azure DevOps's `X-Hook-Secret` - a header its service hook is given; compared in fixed time).
The secret is made by the server (32 random bytes, hex) and kept in `CompanySettings.CodeHostSecret` sealed by `ICodeHostSecrets`
(WebApp.API `CodeHostSecrets`, Data Protection "BPM.CodeHost.Secret", keys in App_Data/keys); not audited (`Skipped`), not in the SDK
row. Reading a hook is one place, `CodeHostHooks.Read` (pure; tests `Rules/CodeHostHookTests`): a push - its branch, gone when
deleted (a zero id, GitHub's `deleted`), and its commits (the first line the title, the whole message searched) -, a pull / merge
request - number, title, branches, state merged / closed / open, its title and source branch searched; tags and other events nothing;
times UTC. Writing (one hook at a time, lock "code-host", one save): an item is written only when it names a ticket
(`TicketKeys.In` - a code's shape, "-", a number, in capitals, 20 at most - then `IProjectAccess.FindTicket`, old keys too) or is
there already (a request's title, state, branches follow); a deleted branch goes with its links; links are only added. Read by
`ICodeDevelopment` (`CodeDevelopment`): `TicketDto.Development` (requests, branches, the latest 20 commits, `CommitCount`; null: none)
and `VersionReportDto.Development` (each item once over the version's tickets: commits, branches, requests open / merged / closed).
Tests `Rules/CodeHostHookTests`, `Features/WorkTracking/CodeHostTests` (sets the company's host back to none).
**Notifications (user decisions 2026-10-27, Sally; migration 0049):** the person given a ticket by someone else, the people
a description or comment mentions (`@`, the chat's `MentionPicker`; stored as `<@Id>`), and on a comment the ticket's people
(reporter, assignee, earlier commenters — a comment that mentions them is their mention instead); **a change of the ticket**
(owner, 2026-12-10: each saved row of its history, `ProjectTicketChanges`) its people - reporter, assignee, watchers (people
rows) - as **Moved** (the status changed: "To Do → In Review") or **Changed** (its fields, by `TicketColumns.LabelOf` or a custom
field's name), a move also the people of the new status's list (`TicketStatuses.NotifyAssignmentId`, `Assignees.PeopleOf`), not the
one it gave the ticket to (Assigned) nor the ones it newly mentions (Mentioned); never the actor, never
someone who cannot browse the project. Live: `TicketBook` notes each change it records and, after its commit (not inside a
caller's transaction), calls `ITicketNotices.ChangedAsync`; the inbox derives them (`TicketNotices.ChangesAsync`: a change keeps
only the status it left, the one it went to is the next move's left status or the ticket's status now; the statuses' lists are
read for the 500 latest moves). `NotificationDto.Text` says the statuses or the fields; push `push.moved` / `push.changed`. Live and in an inbox; **no page of its own** (user): the Notifications row of the
menu under the person's picture (top right; it carries the count — 2026-10-31, as on the phone) opens a panel over any page. **Nothing is stored but the mentions and a read time:** the inbox is derived — given = the last
change of `OwnerUserId` (or the ticket being opened), comments from `ProjectTicketComments`, mentions from
`ProjectTicketMentions` (who/when from the comment, the description's change, or the opening). The one place for who hears
what, live and in the inbox, is `Features/Notifications/TicketNotices` (`ITicketNotices`: `AssignedAsync`, `MentionedAsync`,
`CommentedAsync` → news `notice` { ticketId }; `OfAsync` the inbox); the mention rows' single writer is
`Features/Projects/TicketMentions` (called by `TicketBook` for the description — the change's Id — and `TicketService` for
comments, in the same save). Screen service `NotificationService` (`GET api/Notifications?before`, `Badge` — counted up to
100, with the latest unread —, `PUT Read` → `NotificationReads.ReadAt`, news `notice.read`); `TicketDto.Mentions` (names) and
`Mentionable` (who can browse the project, for someone who can work).

**Ticket mentions in the frontend:** `ticket.ts` renders description and comments as rich text (`ts/rich-text.ts` → `render`, the
mentions with today's names) and edits them in `<bpm-rich-editor>`, whose "@" picker shares the chat's matching and list
(`composer.ts` → `peopleMatching`, `drawMentionMenu`); a notification opens `ticket.html?key=#comment-<id>`.

**Chat (user decisions 2026-10-15; migration 0045–0048, phases 1–4 written):**
part of the core, the same backend and database; the user will ship desktop and mobile apps later (every operation is an
API endpoint). UI words: **Chat** in the menu; channel, direct message, thread, reply, mention, meeting. The tables and
what their rows mean: `db/README.md` "Chat". **Counts as logged in:** identity is still `ICurrentUser`; since a
WebSocket can't carry headers, the live connection opens with a ~1 minute ticket taken from the API (`IRealtimeTickets` =
`WebApp.API/Extensions/RealtimeTickets`, Data Protection, like `FileLinks`). **The real-time hub (core):**
`Features/Realtime/IRealtime.Send(userIds, news)` — services call it **after** the operation is saved;
an event carries only news (`{ type, data: { channelId, number } }`), the content always comes from the API, with access
checks; `WebApp.API/Extensions/RealtimeHub` (singleton, connections in memory, a bounded queue per connection — a
connection that can't keep up is closed, the screen reconnects and fetches what it missed from the API), endpoint
`/api/Realtime/Socket?ticket=` (`app.MapRealtime()`); several servers later, behind the same interface. Frontend
`ts/api/realtime.ts` (`onNews(type, handler)`, `onReopened`; a single connection per page, reopens with a wait when it
drops). **Rule classes (`Features/Chat`):** `ChannelAccess` (who sees / writes / manages, whom the news goes to: Public —
everyone sees and writes — writing is joining —, members and admin manage; Private — the people the list reaches —
`Assignees.OrganizationOnly(...).PeopleOf`, without delegation; Direct — its people; nobody writes in an archived one;
**an admin can't see private channels and direct messages**), `ChannelBook` (the single writer: open / change / archive /
join / leave a channel, write a message — its number under the channel lock `chat.channel:{id}` —, edit — the old text to
`ChannelMessageVersions` —, delete — soft —, the read marker; name uniqueness with the `chat.names` lock, direct messages
with the `chat.direct` lock), screen service `ChatService` (`api/Chat`: `GET ?channel=` sidebar + channel + the last 50
messages, `Channels/{id}/Messages?before|after`, `Browse`, `Picker`, `POST Channels`, `POST Direct`,
`PUT Channels/{id}`, `Archive`, `Join`, `Leave`, `PUT Read`, `POST Typing`, `PUT|DELETE Messages/{id}`). The news names in
one place `ChatNews`. Setting `Chat:MaxMessageLength` (`ChatOption`, default 10,000). The sidebar (redesigned with Sally 2026-10-28, tightened 2026-10-31: the user saw two searches and a needless New message):
on top one box, **Search** - while it has words, the sections give way to what it found: the caller's channels and
conversations by name, then anyone in the organization (the People list's, at most 20), and last "Search messages for ...",
which opens the hits on the right (Enter takes the first row) - and **@** Mentions beside it, with the unread count
(`ChatDto.UnreadMentions`, computed in the backend); then the assistant; then folding sections
(`<details>`, what is folded remembered in `localStorage` `bpm.chat.folded`): **Channels** (a "+" menu: Create a channel,
Browse channels), **Direct messages** (its "+" opens a conversation with several people; the conversations written in and the open one, the latest first; two lines: who
with their online dot and when the last message came, under it its start — "You: …" — `ChatChannelItemDto.LastAt`,
`LastText`, `LastIsMine`, the main flow's latest message not removed, 80 characters, a file only: "Sent a file") and
**People** (user request 2026-10-15, kept — a "Your team" section in its place was tried and rejected on 2026-10-28:
everyone else in the company, by name, with position, the ones without a conversation of their own — `ChatDto.People`;
click = a conversation opens). The short time is `message-list.ts` →
`shortWhen`. Frontend: `chat.html` + `ts/screens/chat.ts`, `<bpm-message-list>`
(draws; "older", "edit", "delete" events), `<bpm-composer>` (Enter sends; "send", "typing"), `ts/api/chat.ts`,
`css/chat.css`, colours `--chat-*`; the single helper that turns addresses into links `dom.ts` → `linkedText` (no
innerHTML); the neutral mode in the picker `forMembers`. **Testing note:** the tabs of one browser share one sign-in (the
refresh cookie) — to test with two people, use a normal + a private window.
**Phase 2 (2026-10-15, migration 0046; user decisions: mentions are stored, no "also send to the channel", search on the
same path as process search, attachments of any file type — except executables):** **reply threads** are one level deep
(`ParentMessageId` is the thread's root; a reply to a reply goes to the same root), replies take numbers from the
channel's sequence too, but the unread and @ counts count **only the main stream**; a reply doesn't move the read marker.
**A mention** sits in the text as `<@person-Id>` and is shown with today's name (`ChatMessageDto.Mentions`); its
rows (`ChannelMessageMentions`) are built from the text on write and on edit (single rule `MessageText`), and a
`mentioned` news goes to the mentioned person who can see the channel. **A reaction** is one row per person per emoji,
doing it again = undo; the emoji column is `Latin1_General_BIN2` (under the default collation 👍 and 🎉 compare equal);
an 8-emoji palette on screen (`message-list.ts` → `EMOJIS`), the backend accepts any short emoji
(`MessageText.EmojiOf`). **Pinning** is only `PinnedAt` (who pinned it isn't kept; a deleted message's pin goes away);
anyone who can write can pin and react. **Attachment:** `POST api/Files?attachment=true` (`FilesService`: an image from
its first bytes, otherwise `FileTypes.Runs` — by extension or an "MZ" start — rejects it, the type from the name
`FileTypes.OfName`; a non-image file is always sent as a download, `FileContent.Inline`), only the writer's own upload
that isn't bound yet can go into a message (`ChannelBook.FilesProblem`); a message with attachments can have empty text.
**Search:** `IMessageSearch` = `App.Persistence/Engines/SqlServer/SqlServerMessageSearch` (`CONTAINSTABLE` on
`ChannelMessages.SearchText`; the text `MessageText.SearchTextOf`: mentions by name, `SearchText.Normalize`; if
full-text is missing the screen says so, no LIKE); the visible channels = the public ones + the private ones the list
reaches + the direct messages one is a member of (`ChatService.VisibleTo`). Endpoints: `GET ?channel=&around=` (the
channel opens around that number, `HasNewer`), `Channels/{id}/Messages?before|after|around`, `GET Messages/{id}`,
`GET Messages/{id}/Thread?before|after`, `GET Channels/{id}/Pinned`, `GET Mentions`, `GET Search?q=` (hits
`ChatHitsDto`, `OpenAt`: for a reply the root's number), `POST Messages/{id}/Reactions`, `PUT Messages/{id}/Pin`;
`PostMessageRequest` + `ParentId`, `FileIds`. News `message.added|changed` + `id`, `parentId`; `mentioned`. Frontend: a
side panel on the right (`#chat-side`: Thread / Pinned messages / Mentions / Search messages), Mentions and Search
messages in the sidebar, the channel's @N badge; `<bpm-message-list>` events "older", "newer", "edit", "delete", "react",
"pin", "thread" (head = the thread's root, `highlight(number)`, the edit box survives a redraw); `<bpm-composer>`
attachments with 📎 / paste / drop (`uploadAttachment`), the "@" person picker `MentionPicker` (the chosen person
becomes `<@Id>` by their Id, not by a name search; the edit box uses it too), "send" { body, fileIds }.
**Phase 3 (2026-10-15, migration 0047; user decisions: the menu's badge and the notifications, retention also deletes
attachments):** **muting** `ChannelMembers.MutedAt` (`ChannelBook.MuteAsync`; in a private channel the row is created if
it's missing; `PUT api/Chat/Channels/{id}/Mute`, Mute / Unmute in the channel menu, for direct messages too): a muted
conversation is faded, no count, no notification, not in the badge — the @N of a message mentioning you still shows.
**The menu badge** (`GET api/Chat/Badge` → `ChatBadgeDto`, single rule `ChatService.BadgeAsync`; the sidebar's set of
conversations in one place `SidebarOf`): the number = the unread messages of non-muted direct messages + the unread
messages mentioning you in channels (in muted ones only the mentions), and if there are other unread ones a dot instead of
a number (`HasUnread`); `<bpm-sidebar>.chatBadge`, `.nav-badge` / `.nav-dot` on the Chat link. **Notification:** the
backend decides who gets alerted (`ChatService.Alert` → `ChatNews.Notify` "notify"): a direct message's people, the
people a message mentions, for a reply the thread root's author and those who replied in the thread — those who can see
it, except the writer and those who muted the conversation; on an edit the newly mentioned. Its text
`GET Messages/{id}/Notice` (`ChatNoticeDto`; `MessageText.PlainOf`, 200 characters). On every page `ts/alerts.ts`
(`main.ts` → `watchAlerts`): refreshes the badge after news (batched over 0.8 seconds), shows a `Notification` if permitted
(tag = the message Id: tabs show the same notification once), doesn't show it if the conversation is on screen
(`showingConversation`), a click opens `chat.html?channel=&around=&thread=&reply=`; the permission is asked with one click
from the strip on the chat screen. **Online and status (2026-10-28, migration 0051; user decisions):** online = at least one open live
connection (`IPresence` = `RealtimeHub`, in memory). What the others see is one rule, `Features/Realtime/PresenceStatus`:
not connected → Offline; otherwise the person's own choice (`Users.Availability`: Busy, Away; NULL = Available — chosen in
the user menu, `PUT api/Me/Availability`, `MeDto.Availability`, written with `ExecuteUpdate`: no audit entry, no
`UpdatedAt`), or without a choice Away after `Chat:AwayMinutes` (10) without activity, else Available. Activity: a page sends
"active" on the live connection at most once a minute while the person uses it (`realtime.ts`), opening a connection counts
too; the hub reads the choice when a person's connection opens and `IPresence.Choose` changes it. Busy is only shown —
notifications still come (user decision). Changes go to everyone every 2 seconds in a batched `presence`
{ statuses: { userId: status } } news; `ChatDto.Presence` (the sidebar's people who are online, and how),
`ChatChannelItemDto.PersonId` (the person of a one-to-one direct message); the People list puts the online ones first
(`PresenceStatus.RankOf`). On screen one helper, `dom.ts` → `withStatus` (a dot on the initials: green available, red
busy, amber away; none offline; tokens `--presence-*`), and the words Busy / Away beside the name in the sidebar. When the
person changes, the live connection reopens with the new person (`realtime.ts`). **Retention:** `Chat:RetentionDays`
(`ChatOption`; no deletion without it), `TimerRunner` hourly `IChatRetention` =
`App.Persistence/Chat/ChatRetentionStore` (EF `ExecuteDelete`, batches of 500 threads): a thread goes whole — once the
root and all its replies are past the period; reactions, mentions, old texts, attachment links; the file row is deleted
separately, and if something else (ticket tracking, a process table) uses it, the database refuses and it stays; the
content goes via `IFileStore.Delete` if no file with the same SHA-256 remains. So that numbers don't go backwards after
deletions, the next number = the larger of the highest message number and the highest read marker + 1
(`ChannelBook.LastNumberOf`; no column).
**Phase 4 — meetings (2026-10-15, migration 0048; user decisions: every employee who gets the link can join — the meeting
of a private channel too —, the API starts LiveKit, LiveKit's official binary is used, its source in the product owner's
GitHub forks: `github.com/utkuberberoglu/livekit` commit `8a74bad` (v1.14.1), `github.com/utkuberberoglu/client-sdk-js` tag
`v2.22.3`; before upgrading, the fork is brought level with "Sync fork"):** `Meetings` (card = `ChannelMessageId`; the
channel, the starter and the start time come from the card; `EndedAt`) + `MeetingParticipants` (a row per join). The
media server `WebApp.API/Extensions/LiveKitServer` (`BackgroundService` + `IMediaServer`): starts `livekit-server.exe`
from `Meetings:ServerPath` (`release/download-livekit.ps1`, 1.14.1 - 1.14 closed ways for one participant to crash it -, a fixed SHA-256; `BackEnd/WebApp.API/livekit/` isn't in
git, it goes into the package) with `App_Data/livekit.yaml`, restarts it 5 s after it stops, stops it with the API (a job
object on Windows: `ChildProcesses` — LiveKit closes even if the API is killed; at startup it closes one left over from the
same path); the install generates its own key (`App_Data/meetings.key`, 64 hex); the pass is a LiveKit access token
(HS256 JWT, with .NET's HMAC, no package; `PassFor`/`Read`). The browser's connection setup goes through `MeetingRelay`
(`/api/Meetings/Media/{rtc…}`, `MeetingService.MediaPath`): the token and "may they enter"
(`IMeetingService.RefusalAsync`) are checked, the WebSocket is relayed both ways, the validation call is forwarded to
LiveKit — the certificate and the open port are the API's own; the media goes directly over UDP 50000–60000 + TCP 7881
(opened in the firewall). Who came and went: `MeetingPresence` (first connection = joined, the last connection closed for
10 s = left) → `MeetingService.JoinedAsync/LeftAsync` → `MeetingBook`. Rules: `MeetingService.RefusalOf` (a single rule:
a non-deleted person, the meeting is ongoing, the media server is running), the single writer `MeetingBook` (start: the
card in the same transaction as `ChannelBook.PostAsync`, its text `meetings.cardText` "📹 Meeting"; `EndIdleAsync` — `TimerRunner` every
round, `Meetings:EmptyMinutes` default 5; `CloseOpenAsync` — every time the media server starts). In chat:
`ChatService.StartMeetingAsync` (`POST api/Chat/Channels/{id}/Meeting`; announced like a new message — `Announce`, shared
with PostAsync), `ChatChannelDto.CanMeet`, the card data `ChatMessageDto.Meeting` (`ChatMeetingDto`: who is inside, the
number who joined, the duration; the card isn't editable — `ChannelBook.EditAsync` refuses it, not only the screens), news `meeting.changed` (sent by `MeetingService`). The meeting
page `api/Meetings/{id}` (`MeetingDto`: no name for someone who can't see the conversation) and `POST {id}/Join`
(`MeetingJoinDto`: path + pass). Frontend: `meeting.html` (import map), `ts/screens/meeting.ts` (loads the component with
`import()`), `ts/components/meeting-room.ts` (`<bpm-meeting-room>`: preview and device choice, the stage — the shared
screen or the speaker large, the last large one stays until someone else speaks, 8 small, pages —, Mute / Camera / Share
screen / Allow sound / Leave; events "join", "left"; video is attached only while shown), 📹 Meeting in the chat header
(opens the tab immediately so the browser doesn't block it), the card `message-list.ts` → `meetingCard`, the channel name
in one place `message-list.ts` → `channelLabel`, the direct message name in one place `ChannelPeople.DirectNameOf`;
styles `css/meeting.css`, `--meeting-*`. A temporary API (type generation) shouldn't start LiveKit:
`Meetings__Run=false`. **The next phase waits for "continue" — don't write it without asking:** 5 the link with processes
and ticket tracking (a separate decision). Each phase's schema is drawn in the chat and approved first.
**Meeting additions (user decisions 2026-10-27, Sally; no schema change):** **hosts** =
whoever started it (the card's writer) + whoever can manage its conversation (`ChannelRights.CanManage`) — the one rule
`MeetingService.HostOf`. **Lock = waiting room** (one setting): locked, nobody comes in by the link alone — `JoinAsync`
returns `Waiting` and the person knocks; a host lets them in or turns them away; unlocking lets every knocker in; when the
last host leaves it unlocks by itself. Door state in memory, `Features/Meetings/MeetingDoor` (singleton; a meeting does not
outlive the media server, so nothing is stored); the relay refuses a locked meeting to whoever was not let in
(`RefusalAsync`). Host actions through LiveKit's room API on this machine (`IMediaServer.MuteAsync` / `MuteAllAsync` /
`LowerHandAsync` / `RemoveAsync` → `LiveKitServer` Twirp `livekit.RoomService`, a one-minute room-admin pass). **Raised hand**:
the person's own LiveKit attribute `hand` (`MediaAttributes.Hand`; the pass grants `canUpdateOwnMetadata`); **reactions**: the
data topic `reaction`, only the chat's `EMOJIS` are shown, nothing kept. **Attendance** (hosts): from `MeetingParticipants`,
`GET api/Meetings/{id}/Attendance` and `/Attendance/File?format=CSV` (`IReportExporter`). News `meeting.room` { meetingId } to the
people in it and at its door. **The meeting's chat is its card's thread**: whoever is in the meeting now may read it and write
in it (post, edit and delete their own, react — not pin) even when the conversation is not theirs to see — the one exception
to ChannelAccess, in `ChatService.OpenThreadAsync`; the thread's news also go to the people in the meeting (`InMeetingOf`).
Endpoints `api/Meetings/{id}/Lock`, `Door/{userId}/LetIn|TurnAway`, `Mute`, `People/{userId}/Mute|LowerHand|Remove`.
Frontend: `<bpm-meeting-room>` adds the People / Chat side panel (`chatPane`, the screen fills it), ✋ Raise hand, 😊 React, ⚙
Devices (camera / microphone / speaker switched while in it), connection bars (`ConnectionQualityChanged`), 🔒 Lock; it
announces "host" { action, userId } and "chat"; `meeting.ts` does the knocking, the host calls and the chat (`<bpm-message-list>`
with `canPin: false`, `canReply: false` and its own `start` line + `<bpm-composer>` with `compact`: one rounded field - 📎,
the text, ➤ lit when there is something to send - Sally 2026-10-27; the channel's box keeps its look); `meeting.html` loads
`chat.css` for them.
The chat is open when one comes in (user decision 2026-10-27; Sally: the panel's head is two tabs, Chat and People N; the chat
is only the messages - no card above them, no day lines - and the box under them). **Nothing is squeezed thin (user,
2026-10-27):** the large one is the biggest 16:9 box its area holds (container units; a shared screen fills it, whole) and
never lower than `--meeting-main-min-height`; the small ones are 16:9 and never narrower than `--meeting-small-min-width` -
fewer go on a page instead (`MeetingRoom.perPage`, a `ResizeObserver` on the stage); where the room is too narrow for the
stage and the panel side by side (a container query on `.meeting-body`), the panel lies over the stage instead of squeezing
it, and then does not open by itself. **The camera before going in says what is true:** starting / on / off / failed / none /
blocked (`CameraState`); Join waits while it starts, and going in uses exactly that state; the buttons say what they do (Stop
camera, Mute) as inside, and the person's choice inside is kept for the next time; a "could not" goes when the next try works. Background blur was left out (it would be a
second exception to README decision 7).

**Sign-in (user decisions 2026-10-27, Sally; migration 0050):** e-mail + password; our own code on .NET's primitives (no
package — ASP.NET Core Identity's approach as the model, not its library). `Users.Username` was removed (the sign-in name is
`Email`); `Users` got `PasswordHash` NULL (= no password yet), `SecurityStamp`, `AuthenticatorKey`, `RecoveryCodes`; the
events are `SignInEvents` (schema and rules: `db/README.md` "Sign-in"). **Single-place classes (`App.Application/Features/
Auth`):** `Passwords` (`IPasswords`: PBKDF2-HMAC-SHA512 over HMAC-SHA256(pepper, password), `v1$k1$rounds$salt$hash`,
constant-time compare, rehash when old, the same time for a missing hash), `TwoFactor` (`ITwoFactor`: TOTP RFC 6238 with
±30 s, the key sealed with AES-GCM under a sub-key of the pepper, 10 hashed recovery codes), `QrCode` (our own encoder,
byte mode, level M, versions 1–40 → an SVG data link), `Lockout` (the rule, derived from the events: `Clears`, `Until`,
`Locks`; every lockout is `Auth:LockoutMinutes` long, none lasts until an administrator unlocks - owner, 2026-12-23), `Sessions` (opens a session's tokens and lifetimes, makes the events), `AuthService` (the person's own: sign in,
the two-step code, refresh, sign out, sign out everywhere, change password, set it with a link, two-step on/off, new
recovery codes), `SignInAdminService` (`ISignInAdmin`: a person's state, their link, unlock, the events for the audit log,
the first administrators' links, retention). Contracts for infrastructure: `IAuthKeys` (the pepper —
`WebApp.API/Extensions/AuthKeyFile`: `Auth:Pepper` or `App_Data/auth.key`, made only while no password exists, file ACL
narrowed), `ISignInTokens` (`SignInTokens`: Data Protection, one purpose per `TokenKind` — Access, Refresh, Link,
TwoFactor; inside: user, stamp, `TokenUse` Session/Remember/App), `ISignInThrottle` (`SignInThrottle`: fixed one-minute
windows per address + e-mail and per address, in memory), `ISignInStore` (`App.Persistence/Auth/SignInStore`: the sign-in
columns written with `ExecuteUpdate` — no audit entry, no `UpdatedAt`; only the events a lockout depends on are read,
`Decides`). **API (`WebApp.API/Extensions/SignIn.cs`):** `AddSignIn` — Data Protection keys in `App_Data/keys` (DPAPI,
machine scope, app name "BPM"), the `Bearer` scheme (`BearerHandler`: the access token's stamp checked against the
person's on every request, the usual envelope on 401/403), a **fallback policy that requires a signed-in person**
(`[AllowAnonymous]`: the `api/Auth` sign-in calls, `api/Files/content/{token}`, the realtime socket and the meeting relay
with their own tickets, the process pages' scripts and styles; an open endpoint that takes a body limits it to
`SignIn.OpenRequestBytes`, 16 KB, before anything is read - only the code host's hook takes more; `OpenEndpointTests`); `RunSignInChecks` — the pepper; **the setup page** while nobody is an administrator
(owner's decision 2026-12-10: the first administrator is in the database, never in appsettings.json): `SetupGate` (a
singleton) is opened at the start (`IFirstAdministrator.NeededAsync`, `App.Persistence/Auth/FirstAdministratorStore`) and the
log gives the page's address; the sign-in page sees `InfoDto.NeedsAdministrator` and opens `setup.html`, where the name, the
e-mail and the password make the administrator (`POST api/Auth/FirstAdministrator`, `AuthService.FirstAdministratorAsync`: the
gate, the throttle, the password rules, then `PlaceAsync` - the person made or taken by e-mail, the Administrator position
made when there is none, one transaction under the lock `first-administrator`, which looks again that there is none - and a
browser session); the gate then closes. **Nothing else is asked** (owner's decision 2026-12-24: the one-time setup code from
`App_Data/setup-code.txt` was needless trouble, don't bring it back): whoever opens the page first makes the administrator, so
every installation text says to do it as soon as the site opens. An administrator never disappears (`AdminGuard`), so the gate
is decided at start and never opens again on an installation in use - keep it so, nothing else guards the page. Tests
`Features/Auth/FirstSignInTests` (`NewInstallationTests`: two at the same moment make one; `ApiHost.Admin()` makes the tests'
administrator this way). And
the administrators' links in the log and `App_Data/first-sign-in.txt` while administrators exist but nobody has a password
(an installation from before passwords; deleted once somebody has). Endpoints: `api/Auth` (`SignIn`, `SignIn/Code`,
`Refresh`, `SignOut`, `SignOutEverywhere`, `PUT Password`, `GET|POST Link`, `POST FirstAdministrator`, `GET TwoFactor`,
`TwoFactor/Setup|Enable|Disable|RecoveryCodes`) — a browser's refresh token goes into the HttpOnly cookie `bpm.refresh`
(path `/api/Auth`, SameSite=Strict; a session cookie unless "Keep me signed in"), an app (`App = true`) gets it in the
answer; `api/SignIns` (`GET People/{id}`, `POST People/{id}/Link`, `POST People/{id}/Unlock` — `[RequirePage(Organization)]`;
`GET ?take&person` — Audit), and the audit log's area **Sign-ins** (`AuditAreas.SignIns`, `AuditDto.SignIns`, one request).
`GET api/Me` carries the user menu's `Email`, `PositionName`, `DepartmentName`, `IsAdmin`. The scaffold
`Users`/`Departments`/`Positions` endpoints stay (every operation by API) but need a sign-in and their writes are
`[RequirePage(Organization)]` (an update or a delete goes by the Organization screen's rules - "Always at least one
admin"); `PasswordHash` is in none of their requests or answers. Settings `Auth:*` (`AuthOption`; the defaults apply
without them, never written into the customer's `appsettings.json`). **Not there, by decision:** a per-device session
list / revoking one session (refresh tokens are not stored), who unlocked (the event has no actor), the request log, reset
by e-mail (#12).

**Profile and pictures (user decision 2026-10-29; migration 0053):** a person's own settings, reached from the menu at the
top right (web) and Me (phone): their picture, their password and two-step sign-in (the Auth service's), later more — never
their e-mail, name or position (the organization's). The picture is `Users.PhotoFileId` → `Files`; the one place for it is
`Features/Profiles/ProfileService` (`PUT api/Me/Photo` { fileId } — a JPEG / PNG / WebP / GIF the caller uploaded with
`POST api/Files`, at most `Files:PhotoMaxBytes`, 2 MB; `DELETE api/Me/Photo`); a change is news to everyone
("person.photo" { userId }) and the replaced file goes through `IFileCleanup` (`App.Persistence/Files/FileCleanup`: the one
place that deletes files nothing needs — chat retention uses it too; a file something still points at stays). Everyone's
pictures are one list, `GET api/People/Photos` (`PeoplePhotosDto`: person → link); the link is lasting and signed
(`IFileLinks.PhotoUrlOf`, another Data Protection purpose than the hourly file links) and `api/Files/photo/{token}` serves a
file only while it is someone's picture (`IUserRepository.IsPhotoAsync`), kept by the browser for good. Screens draw an avatar
from a person's id with that list — the id must be in the answer, not only the name.

**The mobile app's backend (user decisions 2026-10-28; migration
0052):** the app (Flutter, `Mobile/`) uses the same API; what was added for it:
- **Times are UTC on the way out:** `AppDbContext` marks every `DateTime` column it reads as UTC (`ReadAsUtc`, one value converter
  in the loop at its end), so every answer writes the "Z" and a phone in any time zone shows the same moment; the screens' own
  `AsUtc` helpers were removed. Raw SQL reads (search, the audit store's grouping) still mark their own.
- **`GET api/Notifications/Inbox`** (the phone's Notifications, under the avatar - user decision 2026-10-29): the caller's
  waiting tasks (`IDashboardService.WaitingAsync`: Home's own reading of the open steps, `OpenStepsAsync`, without the rest
  of Home) and the first page of their ticket notifications (`INotificationService.GetAsync`) in one answer, `InboxDto`
  (`Features/Notifications/InboxService`). Chat is not in it: it keeps its own tab.
- **`GET api/Processes/Overview`** (the phone's Processes tab): per process, how many of the caller's visible processes run
  and have completed - the process page's rule (`ProcessMonitorService`: `SeenThroughAsync` whose, `TakesPart` for a running
  one; the completed ones one grouped count, `CountFinishedByProcessAsync`). Not in `api/Me`: the web asks for that on every
  page and needs no numbers.
- **`GET api/Dashboard`** is the caller's Home; `{userId}` stays for the web and must be the caller (403 otherwise). **My
  processes** (user decision 2026-10-28): 10 rows, the ones waiting for the caller first, then the running ones, then the
  ended ones, the newest first within each — sorted and cut in the database (`IWorkflowInstanceRepository.GetStartedByAsync`;
  the counts `CountStartedByAsync`); the open task's name comes from the open rows Home reads anyway, no extra query.
- **`GET api/Info`** (anonymous; `Features/Info/InfoService`): the product version (`ProductVersion`: `version.txt` beside the API,
  or `release/version.txt` above it - in the repository since 2026-12-24, the one place of the number -; "development" otherwise), `OldestApp` (raised only when the API stops answering
  an older app), `Bridge` (the web pages' contract with the app, `FrontEnd/ts/app-bridge.ts`), `Push` (on or off), `MaxFileBytes`
  (`Files:MaxBytes`: the app refuses a larger upload before sending it).
- **Task news:** `EngineResult.Opened` / `Closed` carry the task rows a call opened (its sub-processes' too) and closed (the acted
  row, a cancelled process's open rows). `IWorkflowEngine` is `TellingEngine` around `WorkflowEngine` (DI: the concrete engine is
  registered too): after a successful call `ITaskPeople` (`Features/Assignments/TaskPeople`: who can act on rows, as Home sees it;
  `WaitingForAsync` the badge's count) finds the people and `ITaskNews` (`Features/Engine/TaskNews`) tells them — news
  `task.opened` / `task.closed` { stepId } and a push (none to the one who did it). For an action the closed row's people are found
  before the call (afterwards it has its action). `StepDelegationsService.SetAsync` tells the people added and taken off
  (`ITaskNews.Changed`). Not told (by decision, for now): a dated delegation starting, a person moved in the organization.
- **Push notifications** (`Features/Push`): `IPush.Tell(userIds, PushNote)` like `IRealtime` — after the change is saved. A push
  carries no content: `PushNotes` is the one place for its kinds (`message`, `task`, `ticket`, `test`; silent `channel.read`,
  `notice.read`, `task.closed`), ids (an alert's main one is `id`), thread and plain fallback text; the phone fetches the text
  from one place, `GET api/Me/PushText?kind=&id=` (`PushTextService`: the words for every kind, from the screens' own notice
  answers — `ChatService.GetNoticeAsync`, `TaskService.NoticeAsync` (`GET api/Tasks/{stepId}/Notice`),
  `NotificationService.TicketAsync` (`GET api/Notifications/Ticket/{ticketId}`, the caller's latest notification about it) — so the
  Android app and the iPhone's notification extension only show it). Triggers: `ChatService.Alert` (whoever the browser notification is for), `ChatService.ReadAsync` (silent, the reader's
  phones), `TicketNotices.TellAsync`, `NotificationService.ReadAsync` (silent), the task news. An alert (`WhenAway`) goes only to
  someone not using the product on a screen right now (`IPresence.IsActive`: online and not idle); silent ones and the test always.
  Devices: `UserDevices` (`db/README.md` "Push notifications"), the rule of which count `PushTargets`, the person's own
  `DevicesService` (`PUT api/Me/Devices`, `DELETE api/Me/Devices/{token}`, `POST api/Me/Devices/Test`), the icon's number
  `AppBadgeService` (`GET api/Me/Badge`: the Chat badge + unread notifications + tasks waiting). Sending is WebApp.API's:
  `PushQueue` (singleton `IPush` + `BackgroundService`, a bounded queue that drops the oldest), `ApplePush` (APNs over HTTP/2, ES256
  JWT from `App_Data/push/apns.p8` + `apns.json` { keyId, teamId, bundleId, sandbox }) and `GooglePush` (FCM HTTP v1, the service
  account `App_Data/push/fcm.json`, RS256 JWT for an OAuth token; data-only messages, high priority for alerts) — our own code, no
  package; `Push:Proxy` (`PushOption`) for a server behind a proxy. Without keys: off, one warning at startup.
- **`InstanceFlowDto.History`:** every start and task row (loops and parallel branches included) -
  the done ones in the order they were done, then the waiting (or stopped) ones in the order they opened (user, 2026-11-15:
  ordered only by opening, a waiting step opened in the same call as the step before it came above it); the web flow page's
  step history is this list too: opened, came from (step + action of the path), state Pending / Completed / Stopped, who acted and when and as what
  (`ActorType`: User / Timer / Schedule), why a pending one takes no action yet (`WaitsFor`, `IProcessFamily.WaitOf`) — every
  time the process was at a step, in the phone's step sheet. Who a pending one waits for is its node's. The flow view fills
  `FlowNodeDto.Actions` too (`DesignFlow.ActionsOf`, the designer's one place): the phone's drawn flow shows every action of
  a step, the taken one apart.
- **One reaction palette:** `MessageText.Palette`, sent as `ChatDto.Reactions` and `MeetingDto.Reactions` (the web's
  `message-list.ts` → `offerReactions`; a meeting shows only these).
- **Settings for a customer's server:** `Server:Address` (user decision 2026-11-05, in place of 2026-11-03's
  `Frontend:Address` + the web's `settings.json`; `ServerOption`, the older key still read): the server's one address -
  the web pages are the API's own and call where they came from (no CORS any more), the first sign-in link starts with
  it, README "Addresses". The phone app has its own one place, `Mobile/assets/settings.json` → `serverUrl` (not read by
  the backend; the app compares it with `api/Info` → `Address`). The rule
  is `Features/Info/ServerAddress.Check` (https, a name and an optional port, no path); `CheckServerAddress` warns at
  start, `GET api/Info` gives `Address` / `AddressProblem` (the web's `address-notice.ts`, the phone's start gate). The API
  never writes its own address into answers: the paths it gives stay `/api/...`, each client resolves them),
  `ReverseProxy:Addresses` (`ReverseProxyOption`, `WebApp.API/Extensions/ReverseProxy`: the
  forwarded headers are believed only from these addresses / networks — ASP.NET believes everyone when its lists are empty, so the
  middleware runs only with a list), `Auth:IssuerName` (the name an authenticator app shows; `TwoFactorSetupDto.AppLink` is the
  `otpauth://` link a phone opens), `Frontend:Path` in `release/setup/appsettings.json`. The versioned `page.css` is anonymous
  like the live pages' styles (a `<link>` sends no token).
- **Meetings on phones:** the relay takes the pass from the address (the browser's LiveKit client) or from a Bearer
  `Authorization` header (the phone's LiveKit client) and hands it to LiveKit in the address (`MeetingRelay.PassOf`). Someone at
  a locked meeting's door who gives up says so (`DELETE api/Meetings/{id}/Door` → `MeetingDoor.StopKnocking`): the hosts no
  longer see the knock. The media server's own TURN relay, off unless set (`MeetingOption.TurnDomain` + `TurnUdpPort`, and
  `TurnTlsPort` with `TurnCertFile` / `TurnKeyFile` as PEM): `LiveKitServer.ConfigOf` writes LiveKit's `turn:` section; the
  clients get it from LiveKit itself.

**The assistant (user decisions 2026-10-31; migration 0055):** named by `Assistant:Name` (AIAsistan; `AssistantOption`, the defaults apply
without it). **It is on while an administrator has a computer for it switched on** (2026-11-07, below; `IAssistantMachineService.IsOn`, the
one test of "on" - a computer switched on but not connected is on: the answer then says the model is not ready -
no setting: `Assistant:Enabled` and `Assistant:Address` are gone). It lives **only in
Chat**: each person has one conversation, `Channels.Kind` `Assistant`, opened by `POST api/Chat/Assistant` (`ChannelBook.OpenAssistantAsync`);
its answers are ordinary messages whose `ActorId` is the one `Assistant` actor (`Actor.AssistantId`, a fixed Id, its row in the schema; no
made-up person; `ChannelPeople.Names` knows it, its picture `FrontEnd/assistant.png` is in `GET api/People/Photos`). **The flow:** a message in that conversation →
`ChatService.PostAsync` → `Features/Assistant/AssistantService.AskAsync` gathers the facts **while the person is the caller** from the
screens' own services (a number in the text: `IInstanceFlowService.GetByNumberAsync`, otherwise `IDashboardService`; their rights are the
rule, the numbers are computed there, no database access, no free SQL) → `IAssistantQueue` = `WebApp.API/Extensions/AssistantQueue` (one
at a time, typing news meanwhile, no caller in it) → `IAssistantModel` = `AssistantLink` (a connected computer, below) → `ChatService.PostAnswerAsync` →
`ChannelBook.PostAnswerAsync`. **The answer fills in as it is written** (user request 2026-10-31): the model answers piece by piece and the queue sends the text so far, at most twice a second, as `ChatNews.AssistantText` to the person it is for - the one news that carries content, because nothing is saved until it is finished; in a thread it comes finished. Every question stands alone: the model is not given the conversation. Why it cannot answer (no such
process, not theirs to see, the model not running) comes as a message from it. Rights: as a direct message (admins do not see it); no
meetings in it. **On or off, the conversation stays (owner's decision 2026-12-04 - his messages seemed gone while no computer was
on):** `ChatDto.Assistant` lists it whenever it exists, and before its first opening only while the assistant is on (none offered
while off; `POST api/Chat/Assistant` opens the existing one off too, a new one only on). While off it is **read only**:
`ChannelAccess.LoadAsync` reads `IsOn` once a request (`ChannelPeople.AssistantIsOn`) and `RightsOf` gives it no `CanWrite` - so no
message, edit, delete, reaction, pin, typing, `CanEdit` false -, `ChatChannelDto.Unavailable` carries the sentence the screens show
in place of the box, and a message is refused (409) with that same sentence (`ChannelPeople.UnavailableOf` →
`AssistantService.Unreachable`: "AIAsistan cannot be reached right now. To use it, contact your system administrator."; an
administrator reads "connect a computer or switch one on in Administration → Assistant"); its dot is a person's -
`ChatDto.Presence` has the assistant as Available only while it is on. Reading, older pages, search, mentions, pins, mute and
notifications' links work as for any conversation (`CanSee` is unchanged), and what it has unread counts in its row and the badge
alike (it is listed, so it can be read). When `IsOn` changes (`AssistantMachineService.TellAsync`: switch, pair, remove, leave)
everyone online hears `AssistantNews.Switched` ("assistant.switched" { isOn }): the chat lists it again and an open conversation
takes the box or the note. The phone has it too (`Mobile/CLAUDE.md`). Analysis: `_bmad-output/planning-artifacts/ai-assistant-analysis.html`.
**The assistant's computers (user decisions 2026-11-07; migration `AssistantMachines`):** the model runs on a Windows PC of the
customer's, which **connects out** to the server (nothing reaches the PC: NAT, firewalls and homes are fine) - the **Arvord AI** app,
`AssistantPC/` (one file: the window, the installer, the Windows service; it runs **Ollama**, MIT, a fixed version it downloads and checks
by SHA-256, on 127.0.0.1 only). **Pairing:** an administrator's code (`POST api/Assistant/Code` → `IAssistantCodes` = `AssistantCodes`,
Data Protection: the server's address + a new computer's Id, `Assistant:PairingMinutes`, 15) is pasted into the app, which trades it once
(`POST /api/Assistant/Pair`, anonymous, the sign-in's throttle) for its Id and a key - only the key's SHA-256 is kept (`AssistantMachines.KeyHash`,
hex; never in the audit log); the code's Id is the row's, so a code works once; pairing again from the same computer (its Windows
name) deletes its earlier row unless that one is connected, so the page shows each computer once. **The connection:** a WebSocket `/api/Assistant/Socket`
with `Authorization: Machine {id}.{key}`, its messages one shared file `WebApp.API/Extensions/AssistantMessages.cs` (`MachineProtocol`,
linked into the app; hello / status / piece / done / request from it, welcome - with the suggested models and whether each fits it - /
ask / cancel / remove / bye / refused to it); **the app's window manages it too** (user decision 2026-11-07): switch, install, remove -
each a request run as the PC's administrator (Windows asks; `--request` writes into a folder only administrators and the service
write), sent by the service, done by the server through `AssistantMachineService` like the page's (not in the audit log: no person),
so the window and the page always show the same; `POST /api/Assistant/Leave` when the
app is disconnected on the PC. **One writer:** `Features/Assistant/AssistantMachineService` (pair, verify, switch `IsOn`, choose the Ollama
`Model` - the app keeps only that one on the PC: once it is ready the others are deleted, and a download left for another
choice is cleared by restarting Ollama, which prunes unused parts -, remove a model from its disk - the one in use too, which first
stops being the choice -, test its speed, remove the computer; the rules `AssistantMachineRules`: the key, the model's name and
when two names are one model (`SameModel`: "gemma3" is "gemma3:latest", Ollama's rule - the app's `ModelNames.Same` and the
page's `sameModel` read them alike), the suggested models - Qwen3.5 4b / 9b / 27b - and whether one fits its memory); **what a computer is now** (connected, memory, graphics cards,
models on its disk, a download's progress, its speed, when it was last seen) is told by the app and kept in memory by `AssistantLink`
(`WebApp.API/Extensions`; it is `IAssistantModel` and `IAssistantLink`: an answer goes to a connected computer that is on with its chosen model
ready), never stored. Every administrator's change is sent to the computer at once (welcome, with the server's app SHA-256 - another one
and the installed app updates itself from `/downloads/ArvordAI.exe`, putting the old one back when the new one does not get going); a
computer's change reaches the administrators' page as `assistant.changed` (gathered once a second). The state words are one rule,
`AssistantMachineService.StateOf` (Offline, Off, Failed, Downloading, NoModel, Loading, Ready). Administration → **Assistant**
(`AppPages.Assistant`, admin; `api/Assistant`). The app is built by `release/build-assistant-app.ps1` into `FrontEnd/downloads/` (package
and server bundle call it; not in git).

**The installation report (user decisions 2026-11-19; README To do #25):** once a month the server tells arvord.com that it
runs, so we know who uses the product - `Features/Installation/InstallationReport` says what (the installation's id, derived
one way from the sign-in pepper - `InstallationReportRules.IdOf`, nothing stored -, `Server:Address`, `Auth:IssuerName` when
set, the version, the database, people not removed and how many of them have set a password) and nothing else;
`LICENSE` 8(e) lists the same fields (a rule test holds the record to them). The answer's newest version reaches
an administrator as `MeDto.NewVersion` (the user menu's "Arvord X is available."). **How often, the one place:**
`InstallationReporter` (singleton; the timer runner calls `RunAsync` last in every round): at most once a calendar month (UTC),
on its day 1-28 (`DayOf`, from the id) or the first round after it (`IsDue`; a month already tried, or a later one - a clock
put back -, never again); the month is written to `App_Data/installation-report.json` (`IInstallationState` =
`WebApp.API/Extensions/InstallationStateFile`, written whole and moved into place) **and read back before anything goes out**
- nothing is sent when it cannot be kept, so no error, timeout or restart sends twice; one try (`IInstallationLink` =
`InstallationLink`: a POST, 10 s, no redirect, a 4 KB answer at most, the system's proxy), no retry - a failure is one log
line; two rounds never send together; before its day a round reads nothing (the file once, at the first round, then memory).
Each report is logged as it goes. Never on a development machine (`Program.cs` gives `sends: !IsDevelopment()`) nor in the
tests (no timer runner; `ApiHost` puts `FakeInstallationLink` in the link's place). **No setting turns it off** (user
decision; the licence's 6(g) forbids blocking it). The counts: `IInstallationFacts` = `App.Persistence/Installation/
InstallationFacts`. Tests: `App.Tests/Rules/InstallationReportTests` (every rule above, no network). Don't add a field, a
retry or a second call without the user: the licence says what goes and how often. The receiving side at arvord.com is
ours, not the product's: a small program of its own with its own database, kept outside this repository (written 2026-12-24;
it answers with the repository's `release/version.txt`). Until it answers, each try is one log line.
