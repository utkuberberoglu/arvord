# Process code

This folder is the company's process code: one subfolder per process (and per shared data module, if any). A process is its
design - made in the product's Flow designer and Page designer, stored in the database - plus the C# here, bound to the
design by GUID. Product updates never write to this folder.

**Before writing or changing process code, read [`../../docs/processes/README.md`](../../docs/processes/README.md)**, then
the page for the task (actions, page rules, data tables...). The contract is `../App.Sdk/*.cs` and `../App.Sdk/web/*.d.ts`.

## Rules that prevent the worst mistakes

- Reference only `App.Sdk`. Never `App.Application`, `App.Domain`, `App.Persistence`, `WebApp.API` or Entity Framework.
- Bind by GUID, and take every design Id from a file the designer wrote or from the design. Never invent, reuse or copy an
  Id from another process. A new `[DataModel]` or `[DataList]` gets a new GUID that never changes.
- Never edit between `// bpm:form-fields begin` and `// bpm:form-fields end` in `<Process>FormData.cs`: the designer
  rewrites that block. Keep a `Saves/` file's `// bpm:fields` line - and a step's Post-work block's `// bpm:fields <Table>`
  line - while the designer should add lines above it. Keep one `[StepExit("<step-guid>")]` per step, the Id written so.
- Keep every C# file of a process in its namespace (`App.Processes.<Folder>`) and the process class `partial`. A table stays
  in the process that made it: another process uses it where it is, by its full name (`App.Processes.<Folder>.<Class>`) -
  never copy or move its class (`docs/processes/data-tables.md` "Using another process's table").
- Rules and calculations live in C#, never in `page.js`.
- Every page works on a phone, without being asked: one column at 360px, the page never scrolls sideways, touch targets of
  40px, nothing that only a hover shows (`docs/processes/pages.md` "Every page works on a phone").
- What is written to a business table, and when, is visible code: this process's row in the Post-work of the steps chosen
  for each field (the Page designer starts it: `Saves/<Table>Record.cs` opens and saves the row, each step's `[StepExit]` has
  its fields' lines), a grid's rows the same way, one table row per grid row by the row's `[RowId]` (`Saves/<Table>Rows.cs`,
  a loop in the step's Post-work), the record chosen in a Dropdown the same way (`<Table>Record.Open(context, chosen)`: a change
  to a list's rows is a process, so who changed what is on record), other writes in `[Action]` methods; the product never copies form data to a table by itself. A
  process's status is only Running, Completed or Cancelled: an outcome a report needs is a column the process writes.
- Link by Id, never by name. Times in UTC. Every text a person sees in English.
- Refuse with `ActionResult.Reject`, `StepResult.Reject`, `CommandResult.Fail` or `request.Error` (one plain sentence),
  not with an exception.
- A destructive table change is a migration file in `<Process>/Migrations/`, written for both databases (SQL Server and
  PostgreSQL); never change a migration that has run.
- Keep no state in fields of the process class: one instance serves every call.
- A problem in the tool (designer, engine, SDK) is reported, not worked around in one process.

## How to check work

- Build: `dotnet build BackEnd/App.Processes/App.Processes.csproj` from the repository root - 0 errors. It references
  `App.Sdk` only.
- With the API running on a development machine, every save compiles in the API. Errors show in the strip at the top of the
  Flow designer, the Page designer and the start and task pages (`file(line): message`); "The saved code is compiled and
  running." when it is done. An error in any file holds back every change.
- A structural mistake (wrong signature, two methods for one Id, a bad GUID) makes the process unavailable; the reason is in
  the API's log and in the designers.
- Table problems show as notes under the table in the Page designer's Data panel; failed migrations above the list.

## What not to touch

- `App.Processes.csproj` (it only imports the product's `../Processes.targets`) and `ProcessesAssembly.cs`.
- Anything outside this folder: it is the product's, and an update overwrites it.
- `bin/` and `obj/`.
