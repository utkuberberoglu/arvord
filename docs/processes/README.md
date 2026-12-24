# Building processes

This guide is for the developers of a company that runs the product, and for the AI coding tools they use. It explains how
a process is built: what you design in the product's designers, what you write in C#, and how the two fit together. The
pages under it are short and task-shaped. Start here, then read the page for the task at hand. The
[worked example](example-leave-request.md) builds one process from start to end.

## The words

- **Process** - a piece of work that runs from start to end: a leave request, a purchase. Its *definition* is designed and
  saved as versions; each *run* has a number (**Process No.**) and a status: **Running**, **Completed** or **Cancelled**.
  There is no other status. Some names in code and in the database still say "request" (`WorkflowInstances`,
  `RequestNumber`); on screen it is always "process".
- **Step** - a point in the flow. **Start** is where a process begins; the person who starts it is the **Initiator**. A
  **Task** step waits for a person. There are no other kinds: a path's own condition decides where the process goes.
- **Action** - a button on a step (Send, Accept, Reject). Taking it finishes the step.
- **Path** - an arrow from a step to the next one, for one action (or automatic, out of a Start without actions); an
  action's path may lead back to its own step, which then opens again. Every path that holds is followed. An action with no
  path, or whose paths all fail, ends its branch. When no task is left open, the process is Completed.
- **Field** - one value of the process (Start date). All the fields together are the **form**: the process's own record,
  kept with the run.
- **Page** - how a step shows the fields: `page.html`, `page.css` and `page.js`.

## Two halves: the design and the code

| The design | The code |
| --- | --- |
| Made in the product: the **Flow designer** (steps, actions, paths, who does each step) and the **Page designer** (fields, pages, tables) | C# files in `BackEnd/App.Processes/<Process>/`, written by you; the designers write the first version of some of them |
| Stored in the database of the installation, saved as numbered versions | Files in your repository, compiled into `App.Processes.dll` |
| A run finishes on the design version it started with (its steps, fields, `page.html` and `page.css`) | Not versioned: the code and `page.js` you have now serve every run, whatever its version |

## Everything is bound by GUID

Every element of a design has an Id (a GUID). Code names the element by that Id in an attribute:

| Attribute | Binds | To the Id of |
| --- | --- | --- |
| `[Process("...")]` | the process class | the process |
| `[Field("...")]` | a property of the form class | a field (a table's column too) |
| `[Action("...")]` | a method that runs when an action is taken | an action |
| `[Transition("...")]` | the condition of a path | a path |
| `[StepEnter("...")]`, `[StepExit("...")]` | code that runs when a step opens / is left | a step |
| `[Lookup("...")]`, `[FieldDefault("...")]` | the choices / the read-only value of a field | a field |
| `[SubProcess("...")]` | the start forms of a sub-process | the step's "starts that process" row |
| `[DataModel("...")]`, `[DataModule("...")]`, `[DataList("...")]` | a table class, a shared module's class, a list page's method | none in the design: a new GUID of your own (the designer makes a table's), never changed |

Why: renaming a process, a step, an action or a field in a designer never breaks code. A method's name is for people; the
GUID binds it. An Id is never given to anything else. The other side of it: code finds its design only in a database that
has the same Ids, so a design and its code belong together.

## The folder of a process

```text
BackEnd/App.Processes/LeaveRequest/
  LeaveRequestProcess.cs      the [Process] class; partial, so every other file adds to it
  LeaveRequestFormData.cs     the form class; the designer owns the block between
                              "// bpm:form-fields begin" and "// bpm:form-fields end"
  Paths/          [Transition]  path conditions          GoTo<To>After<From><Action>.cs
  Steps/          [StepEnter] / [StepExit]                On<Step>Enter.cs / On<Step>Exit.cs; a step's Post-work also
                                                          saves this process's row of a table (a block per table)
  Fields/         [Lookup] / [FieldDefault]               a field's choices or read-only value
  Saves/          writing to a table, action code      <Table>Record.cs (opens and saves this process's row),
                  [Action]                             Save<Table>On<Action>.cs, On<Step><Action>.cs (an action's code
                                                       from the Flow designer)
  Commands/       [Command]  what page.js and lists call
  SubProcesses/   [SubProcess]  start forms               Start<Process>On<Step>.cs
  Models/         [DataModel]  the process's tables
  Migrations/     NNNN_name.sql  table changes the product does not make itself (Edit table writes its own)
  Pages/Default/  page.html, page.css, page.js, page.config.json   the page every step shares
  Pages/<Step>/   the same files, for a step that has a page of its own
```

These are the folders the designers write into. All process code compiles into one assembly, so the folder of a C# file
does not change what it does (an older process may keep its choices and values in `Sources/`; they work there). Three things must hold: every C# file of the process is in the namespace the designer wrote
(`App.Processes.<Folder>`), because tables are found in the process class's namespace; migration files are in
`<Folder>/Migrations/`; and the process class stays `partial`. Where you put code the designers never write (page rules,
validation, your helpers) is your choice.

## What the product does, and what you decide

The product runs the flow: it decides the next step on the server, stores the form, checks who may act and who may see a
process, shows the pages, makes and extends your tables (it only adds), and runs every call into your code behind a guard.
It writes starting code when you ask it to (a path condition, step code, a table, a field's choices, "Write to a table").

You decide the rules: path conditions, how fields show ([page rules](page-rules.md)), [validation](defaults-and-validation.md),
defaults, what is written to which business table and when ([writing to a table](writing-to-a-table.md)), the tables and
their migrations, and how the pages look - on a phone too, always
([pages](pages.md#every-page-works-on-a-phone)). **The product never copies form data to a table by itself:** what writes a table
is code in your folder - the designer starts it, you see it and own it.

## How the code runs

- **On a development machine** (the API in the Development environment with `ProcessCode:Path` set, as
  `appsettings.Development.json` sets it) the API watches `BackEnd/App.Processes`. When a `.cs` file or a migration file
  changes - written by a designer or saved in your editor - it compiles all process code in memory and switches to it. No
  restart, no Visual Studio build. A strip at the top of the Flow designer, the Page designer and the start and task pages
  shows the state: the errors as `file(line): message`, then "The saved code is compiled and running." While the code does
  not compile, the last working code keeps running. All process code is one assembly, so an error in any process's file
  holds back every change.
- **On a server** the API runs the `App.Processes.dll` it was built with. The designers cannot write files there; code,
  pages and the form class are made on a development machine and reach a server with a new build of the API.
- After each compile, and at every start of the API, new tables, columns, keys and migrations are applied.
- **The check** is a build: `dotnet build BackEnd/App.Processes/App.Processes.csproj`. It references `App.Sdk` only. The
  in-memory compile on a development machine can see more of the API's assemblies, so it does not prove that code uses
  `App.Sdk` alone.
- **Failures stay in their process.** An exception in your code refuses the call: nothing is saved, the person sees "The
  process code failed (Class.Method)...", and the log has the details. A structural mistake (a wrong signature, two methods
  for one Id, a bad GUID, a table class the product cannot store) makes that process *unavailable*; the others keep running.
- Your methods are synchronous and called with one request object. One instance of the process class serves every call.

## Contents

| I want to... | Page |
| --- | --- |
| See a whole process built | [Worked example: a leave request](example-leave-request.md) |
| Add fields, use the form class | [The form class and its fields](form-and-fields.md) |
| Hide a field, make it read-only or required, compute a value | [Page rules](page-rules.md) |
| Fill the first form, refuse bad values | [Defaults and validation](defaults-and-validation.md) |
| Give a field choices or a read-only value | [Choices and read-only values](choices-and-values.md) |
| Show lists, call C# from page.js, add list pages and buttons | [Commands and lists](commands-and-lists.md) |
| Run code when an action is taken | [Actions](actions.md) |
| Write form values to a business table | [Writing to a table](writing-to-a-table.md) |
| Make tables, relations, migrations | [Data tables](data-tables.md) |
| Read the product's tables, people and managers | [Product tables and the organization](product-tables-and-organization.md) |
| Run code when a step opens or is left, decide a path | [Steps and paths](steps-and-paths.md) |
| Start sub-processes, undo on cancel | [Sub-processes and cancel](sub-processes-and-cancel.md) |
| Lay out a page, write page.js, make it work on a phone (every page must) | [Pages](pages.md) |
| Work with days and times | [Dates and times](dates.md) |
| Know what to do and not to do | [Rules](rules.md) |
| Know what the product cannot do yet | [Current limits](limits.md) |

The contract itself is the source: `BackEnd/App.Sdk/*.cs` (C#) and `BackEnd/App.Sdk/web/*.d.ts` (page.js). It only grows:
a product update adds members and never removes or changes one.

The GUIDs in the samples (`00000000-0000-0000-0000-...`) are placeholders. In your code each one is the real Id the
designer wrote; the [worked example](example-leave-request.md#where-each-id-comes-from) says where each kind comes from.
