# BPM

A business process management (BPM) product. The customer is the **developer team** that takes
the product and installs it for its own company; it designs the processes itself, writes the path rules
itself and deploys to its own environment. Single-tenant installation (not SaaS).

Schema details: [`db/README.md`](db/README.md) · Developer notes: [`CLAUDE.md`](CLAUDE.md)

## Quick start

**Requirements:** .NET 10 SDK (Visual Studio 2026 to open the solution), Node.js (only for the `typescript` compiler), and
one database: SQL Server (Express is enough) or PostgreSQL 18 or later.

```powershell
# 1. Database: nothing to run - the API makes its database and brings it up to date at start (an empty database, or
#    none if its login may create one). Only the settings below.

# 2. Settings: BackEnd\WebApp.API\appsettings.json -> Database:Engine (SqlServer or PostgreSql) +
#    ConnectionStrings:Database (the connection string),
#    Server:Address (the server's one address, e.g. https://arvord.acme.com - see "Addresses" below),
#    Frontend:Path (the FrontEnd folder, relative to the API's folder or absolute; without it only the API runs -
#    after a publish to another folder give its full path), optional Auth:IssuerName (the name an authenticator app
#    shows), ReverseProxy:Addresses (the proxies in front of the API, e.g. ["10.0.0.5"] or ["10.0.0.0/24"])

# 3. Build the frontend (ts/ -> js/)
cd FrontEnd; npm install; npm run build; cd ..

# 4. The meetings' media server (LiveKit, pinned version, SHA-256 checked; the package includes it itself)
powershell -ExecutionPolicy Bypass -File release\download-livekit.ps1

# 5. API + UI (same origin); the API makes the database, then starts LiveKit itself
dotnet run --project BackEnd\WebApp.API --launch-profile https
# https://localhost:7288/  ·  Swagger: https://localhost:7288/swagger

# 6. Optional, after the first start: sample data, in the SQL both databases run
sqlcmd -S ".\SQLEXPRESS" -d BPM -I -b -i db\sample-organization.sql
#    or: psql -h localhost -U postgres -d bpm -v ON_ERROR_STOP=1 -f db/sample-organization.sql
```

**Addresses (user decision 2026-11-05, in place of the three settings of 2026-11-03):** the server has **one address**
(one name: the web pages at its root, the API under `/api/`), e.g. `https://arvord.acme.com`. Each side that needs it
writes it once:

| Who | Where | Notes |
|---|---|---|
| The server | `BackEnd/WebApp.API/appsettings.json` → `Server:Address` | The links it writes (the first sign-in link) start with it; `GET api/Info` gives it. |
| Web pages | nowhere | The API serves them (`Frontend:Path`), so they call the server they came from (`/api/...`). |
| Phone app | `Mobile/assets/settings.json` → `serverUrl` | The app's own, the one place of it: every build reads it (`release/build-mobile.*`, `flutter run`, Xcode); `company.json` has none. |

The rule (`App.Application/Features/Info/ServerAddress`, and the app's `Company.serverOf`): `https://`, a name and an
optional port, nothing after it (`https://api.acme.com` works too: it is just a name). Empty or wrong, the API says so at
start, the sign-in page and administrators see a notice saying what to fill in, the app shows only what to fill in, and
an app whose address is not the server's `Server:Address` says so when it starts (`GET api/Info` → `Address` /
`AddressProblem`). An older `Frontend:Address` is still read while `Server:Address` is not there. Serving the pages at one
name and the API at another (`acme.com` + `api.acme.com`, CORS) is gone: one server, one name.

Upgrading: the API applies its new migrations at start. A SQL Server database made before 2026-11-02 below schema version
55 first takes `db/legacy/migrations/*.sql` in order; at 55 the API takes it over once. Sign-in is by e-mail and password:
on a new installation the sign-in page opens the setup page, which makes the first administrator with the setup code in the
API's log and in `App_Data/setup-code.txt`.

**Meetings (server setup):** the API starts the meetings' media server (LiveKit, `BackEnd/WebApp.API/livekit/`) itself
and stops it together with itself; the customer's server needs no Go or any other installation. It generates its key itself at first startup
(`App_Data/meetings.key`; each installation has its own). The browsers' connection setup goes through the API's own address and certificate
(no extra certificate); video and audio go directly to the media ports and are encrypted with WebRTC. Only the media
ports are opened in the firewall:

```powershell
netsh advfirewall firewall add rule name="BPM meeting media UDP" dir=in action=allow protocol=UDP localport=50000-60000
netsh advfirewall firewall add rule name="BPM meeting media TCP" dir=in action=allow protocol=TCP localport=7881
```

| Setting (`appsettings.json` → `Meetings`) | Default | What |
|---|---|---|
| `Run` | `true` | `false`: no meetings on this server |
| `Port` | 7880 | LiveKit's port that only the API connects to (not opened in the firewall) |
| `RtcTcpPort`, `RtcPortStart`–`RtcPortEnd` | 7881, 50000–60000 | Media ports (opened) |
| `NodeIp` | empty | Joining from outside (from the internet): the server's address as seen from outside |
| `EmptyMinutes` | 5 | How long after the last person leaves the meeting ends |

Sizing (from a trial on this machine, a rough guide): a 50-person meeting ≈ 1 core, ~0.6 GB memory, ~190 Mbit/s from the server
(~3–4 Mbit/s per participant). On Windows LiveKit can't protect itself based on CPU load; for a large customer the media server
should run on a separate Linux machine (not in the first version). When the API restarts, meetings drop for a brief moment, browsers
reconnect on their own.

**Folders**

| Folder | Content |
| --- | --- |
| `db/` | sample data and the inventory package's designs (SQL both databases run), `dev/` tools, `legacy/` (the SQL Server schema and migrations up to version 55, frozen); the schema itself is the EF model (`BackEnd/App.Persistence`) |
| `BackEnd/` | .NET solution: `App.Domain`, `App.Application`, `App.Persistence`, `WebApp.API` (Clean Architecture), `App.Sdk` (the process code contract), `App.Processes` (process code: rules, form classes, page files) |
| `FrontEnd/` | Framework-free UI: HTML screens, `css/`, `ts/` (source) → `js/` (compiled, not in the repo) |
| `_bmad/`, `_bmad-output/`, `.claude/` | Design/planning tools and their records (UX decisions, skills) |

## Technology

| Layer | Decision |
| --- | --- |
| Database | SQL Server (development: `.\SQLEXPRESS`, DB name `BPM`) |
| Backend | .NET Core (ASP.NET Core Web API) |
| Frontend | HTML + CSS + TypeScript (only `tsc`, ES modules) + Web Components; no framework (see decision 7) |
| Flow canvas | No library, hand-written SVG (`<bpm-flow>`): both the process flow view and the designer (the library option in decision 7 wasn't needed) |
| Pages | The `App.Processes/<Process>/Pages/<Name>/` folder: `page.html` + `page.css` + `page.js` + `page.config.json` — the drag-and-drop designer and the editor edit the same HTML (decision 7) |
| Process data | A request's form data is in `WorkflowInstances.FormData`; the process's business data is in the `process.<Process>_<Model>` tables generated from the `[DataModel]` classes (decision 8) |
| Design system | `_bmad-output/planning-artifacts/ux-designs/ux-BPM-2026-10-29-redesign/DESIGN.md` (creatio.com's palette: orange `#FF4013`, navy `#0D2E4E`, blue `#004FD6`; Montserrat + Open Sans; Linear's shell) → plain CSS variables in `FrontEnd/css/tokens.css` |
| Rule code | C# — in the project, in `.cs` files |

## Architecture decisions

### 1. The backend decides the next step

When an action is taken on a step, **only the backend** decides which path to
take. The frontend doesn't decide and doesn't send a result.

**Why:** A process also moves on while the browser is closed (another user approves
days later, a timeout expires, another system triggers it through the API). The deciding party must be
the side that is up in every case. Also, a "go to this step" message coming from the frontend
can be manipulated.

### 2. Path rules are written in C# and bound to the transition's GUID (2026-09-29 update)

A `TemplateWorkflowTransitions` row contains neither code nor a rule name. The rule is a C# method in the project
(`App.Processes`) marked with that transition's **own GUID**; when the name
changes, the link doesn't break. The method takes a single fixed request object:

```csharp
[Transition("<transition-guid>")]
public bool LongLeave(TransitionRequest<SampleFormData> request)
    => request.Form.TotalDays > 5;
```

A transition without a rule is unconditional. **Every matching transition is followed** (not the first match):
if two paths match, the process splits into parallel branches; branches that reach the same step open separate tasks
(no join); if none matches, the branch ends there, as for an action without a path (owner's decision 2026-12-01: "if no
waiting step remains we count it as done"; before, the action was rejected). When no open task remains,
the process is Completed; there is no end step and no Rejected outcome (2026-09-30, migration 0005:
an action without a path ends its branch; information such as a rejection is read from the process's own data).
The steps are only Start and Task (2026-12-01: the Condition step - a box nobody worked on, which only chose a path - was
removed and its data deleted, migration `RemoveConditionSteps`; a path's own condition decides). A path an action takes may
lead back to **its own step** (2026-12-01): the step opens again, a new task, a revisit; only an automatic path may not.
A path **can go back to the start step** (2026-09-30 decision): a task opens for the initiator,
who corrects it with Start's actions and sends it again; the process isn't redrawn. A separate
"Revise request" step was proposed; the user chose going back to the start. The correctness of the branches is the responsibility of the developer and
the analyst; the engine applies them. (The earlier "resolve by name, first match in `Priority`
order" design changed with this decision; `ConditionExpression` and
`Priority` will be removed.)

**Why:** The developer writes the rule and deploying isn't a problem. In return
we get IntelliSense, compile-time error catching, a real debugger (breakpoints),
unit tests and git versioning. Text expressions in the database
or JS can give none of these.

**Rejected:** deciding in JS and sending the result to the backend (against decision
1); keeping expression text in the database and interpreting it (can't be debugged); a hybrid
model (maintaining two mechanisms). One mechanism: C#.

### 3. Form fields become a typed class through code generation

The fields defined in the designer (`TemplateWorkflowFields`) are generated into the project as a typed
C# class (`SampleFormData.Amount`). Rule code uses this class;
typing `form.` shows the fields in autocomplete. If a field is deleted
or renamed, a rule that looks at it doesn't compile — the error is caught while writing
code, not in production.

**One file (user decision 2026-12-01):** the form class is `<Process>FormData.cs` alone. The designer owns one block
inside the class, from `// bpm:form-fields begin` to `// bpm:form-fields end` (a `[Field]` property per field; a table's
row class is nested there), and rewrites only that block when the fields change; the rest of the file - the developer's
own members, usings, comments - stays as it is (page.css's designer block is the same idea). Until then the fields were a
second part of the class, `<Process>FormData.g.cs`, next to a hand-written part that was almost always empty; the designer
merges such a pair into the one file the next time it writes the fields (or when the page designer toolbar's Form data is opened) and
deletes the `.g.cs`; a file whose class it cannot find safely is not written. **Rejected:** two files for one class (the
user: "two of the same thing cannot be").

### 4. The designer runs in developer mode

The designer screen runs on localhost, connected to the local database. Clicking the line
between steps opens that path's rule file in the IDE
(if the file doesn't exist, its skeleton is generated). Mechanism: a `vscode://file/...:line`
link, or a `/dev/open-rule` endpoint, open only in the Development environment,
running `code -g` / `devenv /edit`.

This experience is specific to the development environment; in production a rule change means a new
deploy.

### 5. AI is a Copilot-like assistant

Looking at the process definition and the typed fields, it suggests C# code for a path rule;
the developer reviews and saves it. Because the generated code has to pass the compiler,
a wrong field name is caught in the build.

**The people's assistant (2026-10-31, migration 0055):** a separate thing from the above, and only in Chat: each person has a
conversation with AIAsistan, which tells where a process is and what work they have. The backend gathers the facts with the
person's own rights and computes the numbers; the model only words them. Once opened, the conversation stays in Chat with its
messages whether the assistant is on or off - off, it is read only and says why (owner's decision 2026-12-04). Details: `BackEnd/CLAUDE.md`.

**Where the model runs (2026-11-07):** on a Windows PC of the customer's, not on the server - the **Arvord AI** app (`AssistantPC/`,
one file) installs itself as a service, runs Ollama (MIT, a fixed version checked by SHA-256) and **connects out** to the server with
a key it got for a one-time code (Administration → Assistant), so nothing has to reach the PC. An administrator chooses its model on that
page; the model is the customer's choice and licence, the product ships none. Not training: the model reads what each question needs
(the next step is reading the company's records and documents for it, with the same rights), never learns the company's data. Rejected:
running the model beside the API (a server rarely has the memory), the customer opening a port on the PC, a ready tunnel tool (frp,
chisel: antivirus programs flag them, and they need another port on the server), a cluster tool (GPUStack: Linux workers the server must
reach).

### 6. The frontend has no rule logic

The frontend draws, navigates, generates the form from the definition, opens the IDE, shows the test
panel. It carries no calculation or decision logic. If a live preview is needed, it calls
the same backend method through a `preview` endpoint.

### 7. No framework in the frontend: HTML + CSS + TypeScript + Web Components

React is not made a core dependency. The UI is written in plain HTML/CSS and TypeScript;
TypeScript is only compiled to ES modules with `tsc` (no bundler),
the browser runs normal JavaScript. The palette items of the pages designed with drag and drop
are written as standard Web Components (custom elements); a page
is a plain HTML file in the process's folder (below, "Page design").
A page definition carries only the view; conditions and calculations still stay in C#
(decisions 1 and 6).

The frontend lives in a separate project folder (`FrontEnd/`; flat structure: `index.html`,
`css/`, `ts/` → `js/`). The code's language is English (identifiers, comments, error
messages); the text shown on screen and the validation messages returned to the user are also
English (2026-09-28 decision, language support later). Static files are served from the same
origin as the backend (`FrontendExtensions.UseFrontend`, the path comes from the
`Frontend:Path` setting); there is no separate Node server and no CORS. One endpoint per
screen: numbers, flags and lists are calculated in the backend, the frontend only
draws. DTO types are generated from Swagger (`npm run types`), not copied by hand. Fonts and icons are hosted inside the product
(the customer's network may be closed to the internet). Styling is plain CSS variables derived from `DESIGN.md` and
defined only in `css/tokens.css`; Tailwind
isn't used.

**The only exception — the meeting page (user decision 2026-10-15):** a video meeting in the browser needs the media server's client
library; writing our own would take months. `livekit-client` (Apache-2.0) is put inside the product with a pinned version
(`FrontEnd/vendor/livekit-client/`, with its license and the notices of the packages embedded in it), only `meeting.html` loads it with an import
map and only `ts/components/meeting-room.ts` uses it; no other page or file sees it. For its types the same version is
a dev dependency. If the library changes, one file changes.

**Why:** The product will live on a ten-year scale and will be installed on the customer's
own server. Browser standards don't break backwards; the toolchain around React,
on the other hand, changes every few years and needs constant maintenance. Since the frontend has no
rule logic, the complex client state React solves doesn't exist in this
product. Web Components also open a way for the customer's developer to write their own component and
add it to the palette — the same philosophy as writing C# rules.

**Page design (2026-09-30 update):** a page is not in the database but **in a file**, and not JSON
but **plain HTML + CSS + JS** ("designing a frontend with JSON is absurd" — the first version was `*.page.json`,
removed). One folder per page:

```
App.Processes/<Process>/Pages/<Name>/
  page.html          fields <bpm-field name="StartDate"> (FormData property name); section <section data-bpm-section>
  page.css           only for this page (rules start with .bpm-page-root)
  page.js            optional: export default function (page) { ... }  (App.Sdk/web/bpm-page.d.ts)
  page.config.json   link: { process, step } GUIDs (step null = default page)
```

One source, two views: the drag-and-drop page designer (`page-designer.html`) reads
and writes `page.html` (it moves only the standard structure — section, field, text, divider; other
HTML written in the editor is kept as it is), the developer opens the same files in VS / VS Code. A default
page per process (`Pages/Default`) + a step-specific page if needed. The backend **filters the HTML on the server**: the `<bpm-field>`
of a field hidden on the step is removed, the remaining names are turned into field GUIDs, fields that weren't placed are
appended at the end; an unknown name is a warning in the designer. A `<script>` tag doesn't run; the only script is `page.js`
(dynamic `import`, an error closes only that script). **cshtml was rejected:** Razor generates the page on the server,
while the product's frontend is a static structure that gets its data from one endpoint (decision 7); preview, lookup, table
editing would still need JS (two models) and every HTML change would need a build. **The easy way to
fetch data:** `page.js` calls the process's named commands in C# by name —
`await page.command("projects", {...})` (`[Command("name")]`; it both reads and writes, returns data or
`CommandResult.Fail("message")`; the endpoints are `POST Tasks/{step}/Commands/{name}` and
`Processes/{template}/Commands/{name}`). **The split between query and command was removed (2026-10-01, user
decision: no confusion, one concept):** SDK 1.2's `[Query]`/`page.query` no longer exists; no SQL or table name ever comes from the browser. **A single entry
gate (2026-10-01):** no separate controller is written for each command (the customer would have to write code in the core,
hundreds of processes = hundreds of controllers, each writing its permission check separately); the request goes through the screen service and
the permission is checked there, in one place: on the task page a query, command and lookup is accepted **only from the person who can
do the task right now** (`TaskService.CanActAsync`), on the start page only from those on the list of the process's Start
step (`ProcessStartService.CanStartAsync` → `IStartAccess`). **Layered visibility**, with one rule, "hidden data never goes to the browser": (1) the step
setting, without code (`TemplateWorkflowStepFields`; in the designer right-click → Hidden/Read-only/Editable/
Required; step tabs "All steps" / step, 2026-10-02 — a section with nothing visible left in it isn't drawn, a part is
hidden on a step with `data-bpm-hide`), (2) a data-dependent C# rule (SDK 1.1 `[FieldStates]`; it only narrows, can't widen;
calculated values), (3) page/component JS is visual only (collapse, tab). Fetching and filling data is
in C#: `[Lookup]` (+ filling other fields when picked), `[Defaults]` (first request), `[Validate]`.
Table field (repeated rows; the columns are fields with a `ParentFieldId`, migration 0007),
pasting from Excel. Custom field components are the process's own Web Components
(`App.Processes/<Process>/Components/<name>.js`, contract `App.Sdk/web/bpm-component.d.ts`).

**The only exception — the flow canvas:** Writing things like dragging nodes, drawing connections, zoom and undo
from scratch takes months. For this a framework-independent, MIT-licensed
diagram library is used (candidates: AntV X6, LogicFlow).
The library only draws; the BPM knowledge lives in our `TemplateGraph` model
(`TemplateWorkflowSteps` + `TemplateWorkflowTransitions`) and the library
sits behind a single adapter module. The choice is made with a spike that draws the same model with both
candidates. The read-only view of a running process
(waiting/completed steps) is drawn without a library, with hand-written SVG.

**Rejected:** React + React Flow (ecosystem maintenance burden, the canvas depends on a single
company); the commercial JsPlumb Toolkit (closed source, a small single company,
unclear redistribution license — a riskier dependency than React);
Rete.js (client-side flow processing, against decision 1); a canvas with no library at all
(fighting canvas problems before the BPM engine); Lit (not needed
for now; if a need arises, it is added on top of Web Components without a rewrite).

### 8. Stability contract: process code sees only `App.Sdk` (2026-09-29)

The most important goal is stability: a new version of the product must not break the customer's processes,
a process/page/path the customer adds must not break the core, the next developer
must be able to pick up comfortably where the last one left off.

- **A single gate:** the customer's process code (`App.Processes`: form classes, path
  rules, action handlers) refers only to a small, dependency-free contract
  project (`App.Sdk`); it doesn't see entity, repository or Application types. The core's
  internals change freely.
- **Fixed requests:** every extension point takes a single request object
  (`TransitionRequest<TForm>`, `ActionRequest<TForm>`) and returns a result object;
  new information is added as a property, the signature doesn't change. Context interfaces are read-only
  and aren't implemented by the customer. No removal; aging out with
  `[Obsolete]`; the SDK is semantically versioned, an incompatible major version isn't loaded.
- **Isolation:** an exception or timeout in customer code rolls the action back;
  if a process's code doesn't match the schema, only that process is shut down, the others keep running.
- **Data:** every link is a GUID; a GUID isn't reused, deletion is soft; the type of a used
  field doesn't change; form data is stored by field GUID - read by name through the database's views
  `WorkflowInstanceValues`, `WorkflowStepValues` and `WorkflowInstanceTableValues` (2026-12-02, migration `FormValueViews`;
  storing by name was weighed and rejected: a code is free again after a delete, and the change would spread into the
  customers' code; `db/README.md` "Reading form data by name").
- **Upgrade:** schema changes come as migrations generated from the one EF model, one set per database
  (`App.Persistence/Engines/<Engine>/Migrations`, EF's `__EFMigrationsHistory`); the API applies them itself at start,
  to our database and to the customer's alike (decision 11).
- **Fitting Clean Architecture:** `App.Sdk` refers to no project;
  Application connects to it through an adapter; the `App.Processes` assembly is provided by the composition root
  (`WebApp.API`); the engine is `App.Application/Features/Engine`, the screen services
  and controllers follow the existing patterns.
- **Canary:** the sample leave process was written against the SDK inside `App.Processes`; on 2026-10-03
  it was deleted, together with all the sample processes, at the user's request. New test processes are built from the designer.
- **Process data — model first, the core generates the table (2026-09-30, SDK 1.2):** a process keeps its own business
  data (balance, line item, master data) in `[DataModel("<guid>")]` classes
  (`public Guid Id` required; string, numbers, bool, DateTime, Guid, enum). At startup, in every
  environment, the API creates the table as `process.<Process>_<Model>` and adds a column for a new property (NOT NULL
  when the property is required and the table is empty or it has a `[DefaultValue]`, otherwise NULL - a required one then
  with a warning);
  it doesn't delete columns or change types (a warning is logged, a deliberate migration is needed).
  `process.DataModels` keeps which model GUID owns which table (even if the class name
  changes, the table stays the same). Access: `request.Context.Data.Set<T>()` → `Find`, `All`,
  `Where("UserId = @u", new { u })` (always parameterized), `Add`, `Update`, `Remove`.
  **A path condition, an action handler and a `[Command]` can write** (2026-10-01, user decision: the developer
  is as free as possible; whether to write is their decision, the permission gate decides who can call it),
  inside the call's transaction: if it is rejected or fails, nothing written stays; page
  rules (FieldStates, Defaults, Validate, Lookup) only read. Market equivalent: Appian CDT, K2 SmartBox (the platform generates the table).
- **Relations, keys and migrations in process models (2026-10-02, SDK 1.7, user decisions; written as in Entity Framework
  since 2026-11-27, SDK 1.17, user decision):** a relation is a `Guid ...Id` column and a **real FK** with an index (target:
  a model of the same process, of another process or of a shared module, or a product table). It is written as in EF - a navigation (`public LeaveType LeaveType`) next to its key column, and if wanted the
  list on the other side (`public List<Leave> Leaves`); neither is a column. The key column is found as EF finds it
  (`[ForeignKey]`, else `<Navigation>Id`, else `<Model>Id`, else the one `[References]` column to that model), a list's
  other side is the one relation pointing back (or `[InverseProperty]`'s), `[NotMapped]` leaves a property out;
  `[References(typeof(X))]` alone stays a relation, and the only one to a product table. Many-to-one = a reference;
  one-to-many = its reverse; many-to-many = **an explicit link model** (two references + `[Unique(a, b)]`; no hidden join
  table, the link can have its own columns); one-to-one = a reference + `[Unique]`. **No cascade** (user decision
  2026-11-27: removing one kind must never remove every leave of it): a row others point to is not removed, and the refusal
  names who points to it. Columns: `[MaxLength]`, `[Precision]`, `[Index]`, `[Unique]`, `[Required]`,
  `[DefaultValue]`; NULL comes from the C# type. **Reading is LINQ through EF:** `Context.Data.Query<T>()` - navigations
  in the query, `Include` (the SDK's own, so process code never references EF and an EF update never changes it), joins
  with the other models and the product tables in the same query (one context per request on the product's connection
  and transaction: `ProcessQueries` / `ProcessDataContext`, excluded from EF's migrations); writing is `Set<T>()`: a set
  navigation fills its key column, a related row the table does not have yet is added with the row, one it has is only
  pointed to. The core only
  adds (table, column, FK, index); a NOT NULL column without a value is added to a filled table as NULL and logged;
  if broken data blocks an FK/uniqueness, it isn't created and that is logged. **A destructive change is the process's migration
  file** (`<Process>/Migrations/NNNN_name.sql`, embedded, once, `process.DataMigrations`);
  order: tables/columns → migrations → keys, so a migration fixes the data the new key needs.
  **A process's tables are used by other processes (owner's decision 2026-12-06, replacing 2026-12-05's "Share this table…"):**
  a table stays in the process that made it - its name `process.<Process>_<Model>`, its rows, its class with its navigations
  and lists to its own models - and any other process reads and writes it as its own (`Query/Set<App.Processes.<Folder>.<Class>>()`,
  `[References]` and navigations from its own models, the page designer's sources and the record chosen in a Dropdown); moving
  a table into a module failed whenever its class named a type of its process. Who uses a table is read from the code ("Used
  by"); the owner is not deleted while one does, and a process pointing to a model of a process whose code has problems is
  unavailable, saying whose. **Shared data modules** (`[DataModule]`, SDK 1.14) stay for data that belongs to no process.

  | What | Where | Who writes it |
  | --- | --- | --- |
  | Product (process definition, organization, permission, running process, steps) | `dbo.*` | only the core |
  | A request's form data | `dbo.WorkflowInstances.FormData` (JSON by field GUID) | the engine (page rules) |
  | The process's business data | `process.<Process>_<Model>` | process code (through the model) |
  | Model → table record | `process.DataModels` | the core (API startup) |
  | The process's migration record | `process.DataMigrations` | the core (API startup) |

  Process code can't write to `dbo`; `dbo` isn't the contract, the SDK views (`Organization`) are the contract.

- **Drag-and-drop data binding (2026-10-01, SDK 1.4, migration 0009):** the user found writing fields, LINQ,
  `page.js` and CSS on every page "absurd"; the designer's Data panel lists the tables, and a dragged table
  produces (1) a record-picker field (`Reference`: the picked record's Id + its name at that moment — user decision, an archive snapshot)
  and fields that fill when it's picked, or (2) a `<bpm-list>` list; the C# (`[Lookup]` / `[Command]`) is written **once**
  and becomes the developer's (user decision: the designer doesn't overwrite it), the Id always comes. Later: filling fields from a list
  row, `[DataModel]` tables, `Reference` in a table column.
- **Reading product tables (2026-10-01, SDK 1.3):** process code queries all of the product tables
  in the database with read-only LINQ: `request.Context.Query<WorkflowInstance>().Where(...)
  .OrderBy(...).Take(20).ToList()` (`Where`, `OrderBy`, `Skip/Take`, `Count`, `Sum`, `join` run
  in SQL). The classes are `App.Sdk.Tables`: name = the table's singular, property = column name; statuses are strings,
  deleted records included (`IsDeleted`; the old `IsActive` property stays too, computed from it — SDK 1.16), no navigation (`join`). Left out
  (user decision 2026-11-09): the chat's tables (its conversations, messages and meetings - even an administrator does not read them), the
  sign-in secrets (`Users.PasswordHash`, `SecurityStamp`, `AuthenticatorKey`, `RecoveryCodes`, `AssistantMachines.KeyHash`,
  `UserDevices.Token` / `StampHash`), the records that are bookkeeping, not data (EF's `__EFMigrationsHistory`, and the
  process schema's own `process.DataModels` and `process.DataMigrations` - user decision 2026-11-15). Until SDK 1.17 (2026-11-09) only the 16
  tables of 2026-10-01 were mapped - the tables made after them were never added; now every other table is, and a test
  (`App.Tests/Features/PageDesign/TableTests`) holds the model to `ProductTables.Offered`, so a new table cannot be forgotten. **Why not the entities:** if the `App.Domain` entities were given directly, every
  table change would make all of the customer's processes fail to compile; the SDK classes are the contract,
  when a table changes only the mapping in the core (`App.Persistence/ProcessData/ProductTables.cs`,
  `SELECT <SDK properties> FROM dbo.<Table>` + EF `SqlQueryRaw`) is updated. Another request's
  form values are typed: `Context.FormOf<SampleFormData>(instanceId)`. The `[DataModel]` tables are read
  with LINQ too, `Context.Data.Query<T>()` (above, SDK 1.17); `Data.Set<T>().Where("...")` still works.
  Reading from an external database (a named connection) later, a separate decision.

The frontend only draws the page, collects the data by field GUID and sends the action
(`POST Tasks/{stepId}/Actions`); drag-and-drop page design is added later without changing this data
contract. Open decision: is the template's real source the database
or a file in the repo (GUIDs must be kept across environments; suggestion: a file)?

### 9. An update doesn't touch the customer's processes (2026-10-05)

Every path belongs either to **the product** or to **the customer**; the list is in one place: `release/product-paths.txt`. An update writes only the product's
paths (and deletes the ones removed from the product); it never writes to the customer's paths.

| The product's (the update writes them) | The customer's (the update never touches them) |
|---|---|
| `BackEnd/App.Domain`, `App.Application`, `App.Persistence`, `App.Sdk`, `WebApp.API` (except the settings file), `CleanWebAPI.sln`, `BackEnd/Processes.targets` | `BackEnd/App.Processes/**`: process code, pages, components, process migrations, the form classes (the designer writes only their fields block) |
| `FrontEnd/**` (with the compiled `js/` in the package) | `BackEnd/WebApp.API/appsettings.json` (connection string; comes once, at setup) |
| `db/legacy/**`, `db/dev/**`, documents, `release/**` (the schema itself is in `App.Persistence`) | The designs, organization, records and `process.*` tables in the database |

- **No product rule in the customer's folder:** `App.Processes.csproj` only imports `../Processes.targets` (the SDK
  reference, copying pages/components, embedding migrations); if a product rule changes, only that file is updated.
- **The SDK guard:** `PublicApiAnalyzers` in `App.Sdk` (`PublicAPI.Shipped.txt` / `Unshipped.txt`): if a member is removed or
  its signature changes (RS0017), or a new member isn't added to the list (RS0016), the product doesn't compile. New member → the IDE fix
  writes it to Unshipped; when a version is released, the Unshipped lines move to Shipped. The JS contract (`App.Sdk/web/*.d.ts`)
  follows the same rule through review. If the SDK major version changes, an old process assembly becomes "unavailable" at startup
  (`ProcessCatalog`).
- **The package (the first way):** `release/package.ps1 -Version 1.4` → `Arvord-update.zip` (product files +
  the `release/manifest.txt` SHA-256 list + `update.ps1` + `NOTES.md` ← `release/notes/1.4.md`, template
  `_template.md`); with `-Setup` a first-install package (skeleton + a basic `appsettings.json` + samples,
  `release/setup-paths.txt`). The customer: `update.ps1 -Target <installation>` — it finds product files changed by hand
  with the manifest, lists them and stops (`-Force`: writes, a copy of the changed ones goes to `release/backup/<time>`), deletes the files removed
  from the product, and writes out the new migrations and the next steps.
- **Git (the second way):** the customer keeps their own private repo, adds the product repo as a remote only to pull from, merges the version
  tag; because of the ownership split no conflicts come up, and nothing is shared.
- **Migrations:** a product migration that touches customer data carries a `Customer data impact:` line in its header,
  preserves the behaviour and goes into the release note.
- **Sample process:** comes only with the setup package (it behaves like the customer's process; they use it or delete it),
  an update doesn't bring it back. The test processes on the development machine aren't kept in the product repo.

### 10. The backend stays C# (2026-11-01)

Considered and decided against a rewrite in Rust, while there were no customers yet (the only cheap moment). The
reason is the product's promise, not the language: the customer's developer team writes its processes in C#
(decisions 2 and 8), saved code runs at once (Roslyn in the API), and the handlers are found by attribute and GUID
at run time. A Rust backend would either make the customer write Rust (few enterprise teams can) or need a second
language for process code (a new design, and Rust's safety would not cover it). The product's risks are rule
errors (who may see what, which step opens), which no compiler catches - tests do. What Rust would bring (a more
closed binary, less memory) solves no measured problem: the API uses ~150 MB, the bottleneck is the assistant's
model. If a measured bottleneck ever appears, it becomes a separate component (as LiveKit and llama.cpp are), not
a rewrite. What would reopen the question: dropping developer-written processes for a no-code designer, or
targeting small devices.

### 11. SQL Server or PostgreSQL, the customer's choice (2026-11-02)

The customer installs the database they want: most companies already run SQL Server, and a company without one gets
PostgreSQL, with no size or user limits and no fees (SQL Server Express stops at 10 GB a database, ~1.4 GB of memory and
4 cores; past that it is a licence, and in the server + CAL model everyone who reaches the data through the application
counts). One setting picks it (`Database:Engine`). How, so that it stays simple and another database can be added:
- **One schema source, the EF model** (`AppDbContext.cs`, `AppDbContextSchema.cs`); each database's migrations are
  generated from it (`Engines/<Engine>/Migrations`). Two hand-written SQL schemas would have to be kept the same by hand
  forever, and a third database would be a third copy.
- **Everything that differs is one class per database** (`App.Persistence/Engines/<Engine>/`: EF's provider, the lock,
  the two full-text searches, the process tables' column types, a few SQL pieces). The rest of the code does not know
  which one runs; the little SQL still written by hand is written once, in the part both understand.
- **The API makes its database and keeps it up to date itself** at start: the customer runs no sqlcmd or psql; the
  first administrator comes from a setting.
- **The two behave alike:** the same table and column names; text compares without regard to case on both (PostgreSQL
  18's `ci` collation, which is why 18 is the floor); every time is UTC without a time zone; the ids are made by the
  application.
- **Not done:** moving an existing installation's data from one database to the other (the customer chooses at install;
  a tool can come later if asked).
The older SQL Server schema (version 55) is frozen in `db/legacy/` and taken over once (`SqlServerTakeOver`).

### 12. The product tests itself, on the customer's server too (2026-11-03)

The product's risks are rule errors (decision 10: who may see what, which step opens), and no compiler catches them.
The tests check the rules as the documents write them (`BackEnd/CLAUDE.md`, `db/README.md`), not as the code happens
to do them: a test names its rule, and one that breaks says which rule the product no longer keeps. A failing test is
a product bug until shown otherwise - the test is not loosened to make it pass.
- **One command, for us and for the customer:** `release/test.ps1` builds the tests outside the installation (a
  running API keeps its own files locked), runs them, writes `release/out/tests/<time>.html` (and `.trx`) and leaves
  no process behind; `-Engines`, `-Area` and `-Filter` narrow it. `App.Testing`, `App.Tests`, `FrontEnd/tests` and the
  script are product paths (decision 9): every update brings them, and after a setup or an update the customer runs
  the same command - "does the product work on this server, on this database?".
- **The layers:** `App.Tests/Rules/` - the rule classes, no database; `App.Tests/Features/<Area>/` - the real API in
  the test's own process (`App.Testing/ApiHost`), real HTTP and the live connection, called as real people, on a
  scratch database `arvord_test_*` of each configured engine (the API makes it as on a new installation; only such a
  database is ever dropped); `Features/Memory/` measures the process and runs alone, after the others;
  `FrontEnd/tests/` - the pages' own small rules, Node's built-in runner on the compiled `js/` (no package).
- **Nothing of the product is faked** (no mocks): only what lies outside it, when a test needs it - the meetings' media
  server (`FakeMediaServer`), push, the assistant's model. Each test API has its own content root (`App_Data`: keys,
  files, the first sign-in link), runs no timer loop (a test runs the timers itself) and never touches the live
  database.
- **Libraries:** xUnit v3 (Apache-2.0) and `Microsoft.AspNetCore.Mvc.Testing` (MIT); assertions are plain `Assert` -
  not FluentAssertions (paid since v8) or Moq.
- **What a server needs:** the .NET SDK and a login that may create a database (SQL Server `dbcreator`, PostgreSQL
  `CREATEDB`): `Tests:SqlServer` / `Tests:PostgreSql` in `appsettings.json`, else the product's own server.
- **Not yet:** screen tests in a real browser (Playwright, user decision 2026-11-03) and the standard for the
  customer's own process tests (`App.Processes.Tests`).

## Data model decisions (summary)

- All Ids are `UNIQUEIDENTIFIER` (default `NEWSEQUENTIALID()`), no INT.
- Design tables have the `Template*` prefix (`TemplateWorkflows`,
  `TemplateWorkflowSteps`, `TemplateWorkflowStepActions`,
  `TemplateWorkflowTransitions`); the runtime is `WorkflowInstances`,
  `WorkflowSteps`, `WorkflowStepActions`.
- There is versioning (2026-10-03; earlier it was "no versioning"): **Save version** in the designer makes the whole design
  a new version (v1, v2…) but doesn't select it (2026-10-04, migration 0017: a design that isn't ready must not go live).
  A process has at most one selected version (`TemplateWorkflowVersions.IsActive`, filtered unique index);
  whether the process takes new requests is a separate decision, on the process's own row: `TemplateWorkflows.Status`
  = `OnDesign` (never went live) / `Active` / `Passive` (stopped, the selected version is kept). Going live, selecting a version,
  stopping and resuming are admin only (Process settings; in Save version the admin also sees the "Save and use for new
  requests" shortcut). A new request starts on the selected version (while the process is Active) and finishes on the version it started on
  (`WorkflowInstances.TemplateWorkflowVersionId`); a submitted step keeps its own values
  (`WorkflowSteps.FieldValues`). C# process code and `page.js` aren't versioned.
- Whom a step falls to isn't stored at runtime; the targets of the template step (several people /
  positions / departments / department manager / initiator / the initiator's manager per step) are evaluated at query time.
  Anyone who matches any of the targets sees it, the first action closes the step (2026-09-29, migration 0004).
- **Assignments (user decision 2026-10-07, migration 0026–0027):** every "who" list has a single structure: `Assignments`
  (the list) + `Assignees` (its rows; `IsExcluded` = excluded). The place that needs the list keeps one GUID: who does the step
  (`TemplateWorkflowSteps.AssignmentId`; on Start, who starts), who watches (`WatchAssignmentId`) and who holds
  the permission (`Permissions.AssignmentId`). The previous five tables (`TemplateWorkflowStepAssignees`, `TemplateWorkflowStepWatchers`,
  `UserPermissions`, `PositionPermissions`, `DepartmentPermissions`) were moved with their rows and deleted. All of them go through a single
  resolver (`Features/Assignments/AssigneeResolver`). In 0028 both delegations moved to the list too: the delegates of a dated
  delegation (`Delegations.AssignmentId`, `ToUserId` removed) and the list a running step has been handed to at that moment
  (`WorkflowSteps.DelegationAssignmentId`, `WorkflowStepDelegations` removed).
- One action is taken on a step: `WorkflowSteps.WorkflowStepActionId` links to a single
  `WorkflowStepActions` row; the who/when information lives only in that
  row. A step has no separate status column — no action means waiting,
  an action means completed; cancellation is at the instance level.
- Permissions are given in the rule's assignment to a user/position/department; an excluded (`IsExcluded`) row takes the permission away and
  always wins (until 0027 there were `IsGranted` and "the most specific level wins"). No role layer.
- A user's department isn't stored separately; it is derived from their position
  (`Users.PositionId → Positions.DepartmentId`).
- "Who did it / who granted it" audit columns aren't kept (`GrantedByUserId`,
  `CreatedByUserId` etc. were removed). If a real audit need arises, a separate log
  table is opened. If the same information exists elsewhere, no column is added (SSOT).

## Where we left off — 2026-09-18

**Status:** The schema has 15 tables; the `BPM` database on `.\SQLEXPRESS`
matches `db/schema.sql` exactly. The sample leave process is loaded. The backend
(`BackEnd/CleanWebAPI.sln`, .NET + EF Core) compiles and connects to `BPM`
(`GET /api/Departments` returned the sample data). `FrontEnd/` is served from the same
origin as the backend (`https://localhost:7288/`; `http://localhost:5264`
redirects there, only `/swagger` stays on http), no CORS. **The home page
works:** a single call, `GET /api/Dashboard/{userId}` (the waiting / overdue /
in-progress / completed-this-month counts, the waiting tasks table, my processes);
assignment targets (today the step's assignment, `Assignees`) and delegation are resolved in the backend, the overdue flag
comes from the backend. Verified with the sample data: Yavuz (InitiatorManager) sees 1
waiting + 1 overdue task, Umut sees his own "In progress" process.
**The process flow view works:** `instance.html?id=…` gets, with a single call
(`GET /api/WorkflowInstances/{id}/Flow`), the template steps as nodes and the transitions
as arrows; each node's status (Completed / Pending / Overdue /
NotReached), the paths taken and the responsible person are calculated in the backend.
The `<bpm-flow>` Web Component draws SVG without a library (layered automatic
layout, arrow labels in the column gaps). Below it, the step history table.
The process names on the home page link to this page.
**The Organization screen** (`organization.html`, "Organization" in the menu): on the left,
separate Departments / Positions / People lists, each with add /
edit / delete (`<dialog>` forms). On the right `<bpm-org-chart>`: departments as boxes in a tree
by parent department, inside each box only that department's
positions (a tree by manager position), people on the cards; the card of a position that reports to a manager in another
department says "↑ manager".
Drag and drop: person → position (can also be dragged from the list; dropping it on the People list
removes their position), position → under another position / to the top
level / into another department's box. Backend: `GET /api/Organization` + CRUD and
drag-and-drop commands; every change returns the whole current organization.
Delete = making it passive; active department and position names are unique (filtered unique
index, `db/README.md`). Validation messages are shown to the user
(FluentValidation + service; English since 2026-09-28). The menu is in one place (`<bpm-sidebar>`).
Frontend: TypeScript 5 + `openapi-typescript` (DTO types from Swagger,
`npm run types`), `ts/api` (http + resource functions), `ts/screens/`
(`home.ts`, `instance.ts`, `organization.ts`), `ts/dom.ts` (shared
helpers), the `<bpm-sidebar>`, `<bpm-status>`, `<bpm-flow>` and
`<bpm-org-chart>` Web Components; `main.ts` picks the screen by `<body data-screen>`.
No user sign-in; the user is picked from the top bar.
BMAD v6.12.0 is installed, `/review` and `/test-plan` are BPM-specific.

**Latest decisions (2026-09-28):** The organization chart has a single root
(`Departments.IsRoot`); whether a record is in the chart isn't stored, it is derived from its
relations (the `IsInChart` column was rejected, SSOT) — this is why `Positions.DepartmentId` can be
`NULL`. Removing from the chart isn't deleting; deleting is only from the list, soft,
and undone with Restore. One position per person stays. Detail: `db/README.md`
"Organization chart and placement". The `ParentDepartmentId` decision (#2) was closed with this.
The frontend is framework-free (decision 7). Before that: path rules
in C# (decisions 1-6); cleaning out redundancy (`Users.DepartmentId`,
`TemplateWorkflows.CreatedByUserId`, `ApprovalRule`, `WorkflowSteps.Status`
were deleted; waiting = `WorkflowStepActionId IS NULL`).

**Known snag:** `uv` was installed, but on this machine `uv python find` takes ~6 minutes;
the `uv run` calls of the BMAD skills get stuck on it. The fix
(pinning `UV_PYTHON` or finding the cause) is an open item.

**Decisions waiting for an answer** (borderline redundancy — delete or not?):

| # | Item | Status | Suggestion |
| --- | --- | --- | --- |
| 1 | ~~`DueHours` / `DueAt`~~ | Removed (0025); replaced by the timer (Timer) | Closed (2026-10-07) |
| 3 | ~~`Users.Username` + `Email`~~ | Sign-in by e-mail; `Username` removed (0050) | Closed (2026-10-27) |
| 4 | ~~`UpdatedAt`~~ | Present in every table that can change, and filled from one place on save (0040, `TimestampInterceptor`; in process tables the data layer) | Closed (2026-10-12) |
| 6 | `Departments.ManagerUserId` | Tied to a person; the rest of the chain goes through positions. On the Organization screen it is picked as a person in the department form | Change it to `ManagerPositionId` (the form field turns into a position picker) |
| 7 | Transition integrity | `FromStepId` can contradict the action's step | `UNIQUE (Id, TemplateWorkflowStepId)` on `TemplateWorkflowStepActions` + a composite FK from the transition |

## To do (ordered with the user, 2026-10-07)

The must-haves of a BPM that we are missing (research 2026-10-07). The order is the user's; a finished item isn't deleted, it stays marked
with [x] (user request). For the "To discuss" ones, a decision first, then code.


**Next, in this order (user, 2026-11-20):**
1. **The user writes one more process by hand** with the product's own tools (designer, page designer, process code) - to
   see what writing a process is like today. What gets in the way is fixed in the tools, not in the process
   (the product is the tool for building processes). First. **What the user looks at while writing it:** the code itself -
   can a process be written more simply, is the architecture right; a developer must be able to make a variable (a value
   of the process) easily while writing code, and to read an existing one just as easily.
   **Next within it (user, 2026-12-02; the leave process is the first one, written 2026-12-01/02 - what it found is in
   `release/notes/1.0.md`):**
   - **Many rows from one form:** adding and removing rows of a table from a Table field (a bulk entry: one grid row = one
     row of the process's table) and of the process's own tables' rows in general. Phase 1 done 2026-12-04: a grid column
     can be a Dropdown (a record per row, its Id kept; BackEnd/CLAUDE.md "Table lines"). Phase 2 done 2026-12-05 (SDK 1.18):
     a grid row's stable Id (`[RowId]`, kept by the server's rules, never trusted from the browser) and right click a grid →
     "Write to a table…" - one table row per grid row, its Id the grid row's, in the Post-work of the steps ticked
     (`Saves/<Table>Rows.cs` + a loop); a row taken out of the grid is deleted from the table, or marked where the table has
     `IsDeleted`; an outcome for all rows is the action's own code (a loop), saved by the step's Post-work (BackEnd/CLAUDE.md
     "A grid's rows to a table"). **Column modes per step (an outcome per row the approver sets) are not built** (owner,
     2026-12-05: not needed; whoever changes something must be on record as the one who did, and he does not want a
     feature that could blur that - don't propose it again unless he asks). **A change to a row is a process** (owner,
     2026-12-05): a row is changed by starting a process from its row button (Edit) or by starting one by hand - as the
     package's Item and Company cards do (`[RowAction]`, record forms) - never by editing a table in place; so who changed
     what is always a process's record. No direct "edit the table's rows" screen. Done 2026-12-05 for it (BackEnd/CLAUDE.md
     "The record chosen in a Dropdown"): **"Write to a table…" → the record chosen in a Dropdown** (a
     chosen record updated, none chosen a new one the form then names; the Dropdown offers every record, those removed from use
     marked, no read-only value; a Checkbox to `IsDeleted` takes one out of use), and **row and start buttons from the designer**
     (a list's "Add a row button…" - `[RowAction]`, a Dropdown of the list's table gets the row's record -, the page's "Add a start
     button…" - `[StartButton]`; BackEnd/CLAUDE.md "Row and start buttons from the designer"). **A process uses another
     process's tables** (owner's decision 2026-12-06, after his LeaveRequest2's `LeaveTypes` - with its `leaves` list - could not
     be moved into a shared module; the "Shared table" / "Share this table…" of 2026-12-05 were taken out, never shipped): the
     table stays its process's, another process picks, reads and writes it (the page designer's "Other processes" group, the
     record chosen in a Dropdown of it), the owner's Tables list says "Used by" (BackEnd/CLAUDE.md "Another process's tables").
     Still open: a process table's own rows have no screen (starting rows go in by a hand-written migration); ready values for a
     grid's rows.
   - **Then the data design parts** of the page designer (the Tables list, Edit table, the bindings shown) - a look at
     how they read and what is missing.
   - **The user writes 2-3 more processes by hand**, as the test of all of it.
   - **The screens in Turkish** (owner, 2026-12-06; more languages later): step 1 done - `CompanySettings` (the language an
     administrator chooses, everybody's), `ts/i18n.ts` with every language its own file (`ts/i18n/en.ts`, `tr.ts`; keys), the
     menu, the user menu, Home, Company settings. Step 2 done the same day: every screen's texts as keys (three agents, areas
     run / design / work, about 2,400 keys) with their Turkish. Also done that day: the server's sentences
     (`App.Application/Texts`, about 1,200 keys, background jobs and the names the server makes included), the pages' tab
     titles, the Audit log's kinds and columns, ASP.NET's binding refusals and the Arvord AI app (`AssistantPC/Texts.cs`).
     Left: step 3, the owner's look at every screen in Turkish (long words, İ/ı); the phone app's own words, as he decides.
2. **Team inbox (#14):** the saved design, `_bmad-output/planning-artifacts/shared-inbox-design.html`; its six open
   decisions first, then code.
3. **Move our own server to a provider with a data centre in Turkey** (user, 2026-12-04; after the items above): the
   candidates and their checks are the owner's notes; what moves (the API with its database, files folder and `App_Data`
   keys; the site) goes with `release/publish-server.ps1` + `deploy.ps1` and `Website/publish.ps1`.
4. **The company's own settings from appsettings.json into Company settings** (owner, 2026-12-10; after the public
   launch): what is the company's decision moves to the database and to Administration → Company settings, as the first
   administrator did (the setup page) - the company's name (`Auth:IssuerName`: the authenticator apps' name, the
   installation report's company), the retention periods (`Audit:RetentionDays`, `Chat:RetentionDays`,
   `Auth:SignInRetentionDays`), the password and session rules (`Auth:MinPasswordLength`, `SessionHours`, `RememberDays`,
   `LinkHours`, the lockout settings), the upload limits (`Files:MaxBytes`, `PhotoMaxBytes`, `MaxPerField`),
   `Tickets:DoneDaysOnBoard` and the assistant's name (`Assistant:Name`). What the server needs before its database or
   that belongs to the machine stays in the file: the connection, paths, ports, proxies, timers, `Auth:Pepper` (kept
   apart from the database on purpose).
5. [x] **Ticket workflows easier to read** (owner, 2026-12-10; first put after the public launch, then done the same day at
   his word - "apply the whole plan phase by phase" -, the decisions below his to me: "you decide"; FrontEnd/CLAUDE.md "A ticket
   workflow drawn and edited", BackEnd/CLAUDE.md "Who may take a move"). Decided: "from any status" moves leave an "Any status"
   card; a pair is two rows, "Both ways" ticked while the way back exists; a move's list takes people, positions and
   departments (the delegates' kinds) and the project's permission is needed too; the list stays beside the drawing.
   Before it a workflow was a list - its
   start status and its moves "from a status (or any status) → to a status, the button's words" -, edited by
   `<bpm-workflow-editor>` (a project's Settings, Administration → Work tracking templates and Setups: one component),
   saved whole by `TicketWorkflowBook.SaveAsync`. The drawing reuses the process designer's `<bpm-flow>` (cards with
   their button rows, arrows, a path back to its own card, dragging an end onto a card) - no second drawing. In this order:
   1. **A box-and-arrow view, read only:** above the list, drawn from it (a status a card in its category's colour, its
      moves as button rows with arrows, the start status marked); no schema or backend change; the list → drawing data a
      pure function with its page test. Decide first: "from any status" moves as an "Any status" card on the left, or a
      mark on the target card.
   2. **"Both ways" on a move:** a box on the move's row that asks the way back's button words and makes two moves (two
      rows, no column: "one move per from → to" holds); a double arrow in the drawing. Decide first: such a pair shown as
      one row with both words, or as two rows.
   3. **Who may take a move:** `TicketWorkflowTransitions.AssignmentId` (the "who" list of the product, `Assignments` +
      `Assignees`; empty = as today, everyone with `ticket.transition`), a migration per database, its SDK row class's
      property; `AssignmentLists` writes it, a project's copy of a template and the Setups copy it; one gate - the project's
      `ticket.transition` and the move's list, denial wins - for the ticket page, the board's dragging, the Tickets list and
      bulk change; a person picker on each move's row, the list as chips in the drawing; the ticket page and the board
      offer only the moves the person may take (the phone follows the backend). Customer data impact: none (an empty list
      behaves as today). This reopens "workflow conditions", dropped on 2026-11-06 - the owner put it in this plan; decide
      first: the kinds a list takes (person, position, department, department manager) and whether the project's
      permission is needed too (proposed: both).
   4. **Drag-and-connect editing:** on the drawing (`<bpm-flow mode="design">`'s drop, menu and select events) - drag from
      a card to another to make a move (its words asked), right click to rename, delete or make it the start, "Add
      status"; the cards laid out by themselves (no positions stored), saved whole as today. Decide first: the list stays
      beside it, editing the same data (proposed: yes, for the keyboard).
   Each: its words in every language's file, its tests (page tests; the third also rule and system tests on both
   databases), `FrontEnd/CLAUDE.md` / `BackEnd/CLAUDE.md`, the release note; the three places that show the editor are
   looked at together.
6. **Work tracking: a Jira-like workflow drawing, versions, components, time and reports, code hosts** (owner, 2026-12-10:
   "now, phase by phase, all of it"). In this order, each phase done before the next:
   - A. **The status workflow drawn as in Jira** (the owner's picture): a start circle with "Create" into the start status,
     each status a small rounded box in its category's colour, each move an arrow with its name on it (a pair both ways two
     arrows), "from any status" a small "ALL" tag into its status. The owner places the boxes (dragged; each status's place
     saved per workflow - a new table, copied with a template; placed by itself until moved); a box's handle dragged onto
     another makes a move, an arrow's end dragged retargets it, right click as now. Its own drawing (`<bpm-status-flow>`):
     a process's cards hold their buttons, here the names ride the arrows; the `plain` option of `<bpm-flow>` goes again.
   A done 2026-12-10 (`<bpm-status-flow>`, `TicketWorkflowPlaces`). B-F done 2026-12-10 (`ProjectReportsService`,
   `reports.html`; BackEnd/CLAUDE.md "Work reports"). G done 2026-12-10 (migration `CodeHost`; BackEnd/CLAUDE.md "The code host"):
   decided at its start - the way in is the host's hooks (nothing read from the host; its history, or a server the host cannot
   reach, is not now), the secret made by the server and kept sealed in the database with the App_Data keys, one host.
   - B. **Log work in a window** (the ticket's "Log work": time, day and time, the remaining estimate, a note).
   - C. **Versions:** a version's page - its tickets by status, its progress, what it shipped (by type, as release notes);
     the version burndown.
   - D. **Components:** the board's lanes and the Tickets list grouped and filtered by component; a component report.
   - E. **Time:** a time report (by person, ticket, component, version, day / week; estimate against time spent; download)
     and a performance report (per person or team: tickets and points done, time logged, how close the estimates were, cycle
     time - all derived from the history, nothing stored).
   - F. **More reports:** created against resolved, cumulative flow, cycle time (control chart).
   - G. **Code hosts:** GitHub, GitLab and Azure DevOps - the company's administrator chooses and sets one up (Administration);
     a ticket key in a commit, branch or pull/merge request links it to the ticket; the ticket shows its development
     (commits, branches, requests and whether merged) and a version sums it up. The way in (webhook or reading the host)
     and where the keys live are decided when the phase starts.
   After 6 (owner, 2026-12-10, done the same day): a status's settings - passive, who hears a ticket moved into it, the
   categories worded as start / in between / closing, a new status made from the workflow editor - and notifications of a
   ticket's moves and changes to its people (migration `TicketStatusSettings`; BackEnd/CLAUDE.md "A status's settings",
   "Notifications"). Then each ticket type its own workflow in a project, as in Jira (BackEnd/CLAUDE.md "Each type its own
   workflow").
Process statistics (#9) are not now (user, 2026-11-20).

1. [x] **Timer runner** (2026-10-07) — on a Task step whose time is up, the Timer actor takes the action
       (`TimerRunner`, `IWorkflowEngine.TimerActAsync`); if it can't, `TimerProblem`. A setting + the ⏱ tab in the designer.
2. [x] **Scheduled start** (2026-10-07, migration 0030) — the 📅 tab on the Start step; Once/Daily/Weekly/Monthly,
       on whose behalf; `TemplateWorkflowSchedules` (`Schedule` in Actors).
3. [x] **Audit log** (2026-10-07, migration 0031) — `AuditLogs`: for changes to design, lists, permissions,
       organization and delegation: who, when, what changed (old → new); written from one place at save time
       (`AuditDbContextInterceptor`), can't be changed (trigger), the retention period is the customer's setting (`Audit:RetentionDays`);
       Administration → Audit log. Personal data isn't masked (enterprise product, user decision).
**The soft-delete column `IsDeleted` (user decision 2026-10-12, migration 0039, SDK 1.16):** the column that holds the "is it deleted"
information is named `IsDeleted` in every table (1 = deleted); the old `IsActive` got confused with the process status Active / Passive. In the core, six tables
(`Departments`, `Positions`, `Users`, `TemplateWorkflows`, `TemplateWorkflowFields`, `Delegations`), in the inventory package `Item`, `Company`
and, newly, `PurchaseQuote` (today `SupplierPrice`; removed with the Remove button in Prices); `Warehouse`, opened later, carries the same column too. `TemplateWorkflowVersions.IsActive` (the selected version)
isn't deletion and stays. Detail: `db/README.md` "Soft delete".

**A row's own timestamps (user decision 2026-10-12, migration 0040, SDK 1.16):** every table whose rows change in place, or can change,
has `UpdatedAt` (NULL = never changed), filled from one place on save; it is known without looking at the audit log. `Permissions`, `TemplateWorkflowRelations`,
and in the package `Item` and `Company`, which had no creation time, got `CreatedAt`. The list and who fills it:
`db/README.md` "A row's own timestamps".

4. [x] **Sub-process** — a step starting another process and waiting for it to finish (reusing a shared part).
       *The schema and the engine are written (2026-10-12, migration 0037 + 0038, SDK 1.15); the designer is next.* Design: the many-to-many table
       `TemplateWorkflowRelations` (step → the process it will start; one step can start several different processes). Runtime: a single column,
       `WorkflowInstances.ParentWorkflowStepId` (sub-process → the step that started it; every sub-process has a single parent — 0037's many-to-many
       table `WorkflowInstanceRelations` was removed in 0038). No new step type: the rows attach to a Task step.
       Engine: when the process reaches that step, it starts a sub-process for each row; how many and with which data is said by the
       parent process's code (`[SubProcess("<relation-guid>")]` → a list of start forms; without code, one with an empty form); a sub-process
       opens on behalf of the person who took the action that led to that step, with its start's only action; no action can be taken on the parent step
       before the sub-processes finish; when the parent process is cancelled, its sub-processes are cancelled too; a parent process isn't attached to a running process. It is part of the version.
       Designer (2026-10-12): a **Sub-processes** section in the Task step's panel — adding by picking a process, removing (asks first),
       the code's status per row and "Add code / Open code" (writes the skeleton to `SubProcesses/Start<Process>On<Step>.cs` once),
       a sub-process that can't be started is red; a "Starts A, B" line on the card; "Sub-process" in the audit log.
       Pages (Sally, 2026-10-12): a **Process family** card on the flow and task pages — the processes above, this process,
       the sub-processes below (an indented list; Parent / This process / Sub-process; with the name of the starting step; the number opens the process). On a step
       waiting for its sub-processes, the task page writes the reason instead of the actions.
       **Done 2026-11-15 (user: "do them all"; migration `SubProcessesDone`):** a step that moves on by itself once its
       sub-processes have all finished (`SubProcessesDoneActionId`, credited to "Sub-processes"); starting a process with several
       start actions as a sub-process (the action chosen on the relation, `StartActionId`); the sub-process mark - a ⧉ tab under
       the card in the designer, "⧉ Sub-processes: 1 of 2 done" on the flow page. `process.ProductionRelation` stays as it is
       (decided 2026-11-15): the core's sub-process covers production under production; it would be needed only if a production
       got several parents. The two test processes "Sub-process demo: parent / child" (No. 60, 61) stay in the live `BPM` for now
       and are deleted later (user, 2026-11-15).
5. [x] **Business calendar** — working hours and holidays; the timer/SLA counts by them. Plan approved (user decisions
       2026-11-15, Sally): **one company calendar** - its time zone, working week (several ranges a day: a lunch break) and holidays
       (an eve: off from a time on its first day; every year or this year only) - and every count of working time comes from it
       (`Calendar/WorkingTime`, `BackEnd/CLAUDE.md` "Business calendar"). [x] A1 the schema (migration `BusinessCalendar`), the rule
       and its tests, the calendar made at start (2026-11-15); [x] A2 Administration → Business calendar (week, holidays on a year
       view, "Try it"; admin only, a holiday deleted for good, in the audit log; 2026-11-15); [x] A3 timers count working time - a step's
       choice, clock time stays the default; [x] A4 scheduled starts in the calendar's time zone, and on a non-working day: run /
       next working day / skip (a schedule's choice, run stays the default) - both 2026-11-15, migration `TimerCountsAndDayOff`. Later, by decision: `Context.Calendar` in the SDK,
       `.ics` import. Announcing holidays is not part of it: a separate announcement system will be written (user, 2026-11-15).
6. [ ] **Claim** — when someone says "I'll take it" for a task that fell to a department/position, it drops from the others.
       *Not now (user, 2026-11-15).* It stays a small thing of its own, for process tasks only (2026-11-20): the shared inbox
       (#14) became tickets, which already have "assign to me".
7. [ ] **Parallel join and multiple approval** — *Postponed (2026-10-08; researched).* Two separate items: (a) "Who decides" on a step:
       Anyone (today's) / Everyone must approve (if one rejects, it is rejected at once) / At least %N — Power Automate, Nintex,
       Kissflow, Camunda multi-instance; (b) a "Wait for all" join step (today, if two branches go to the same step, the step opens
       twice). Open decisions: (a) first?, choosing the "accepting action", are the voters fixed when the step opens
       (a list on the running step) or live, writing the votes to the action table.
8. [x] **Attachments** — **decided and written 2026-11-20 (user).** Where and how stays as it was: the content in the
       server's folder (`Files:Path`) under its SHA-256, the same content once, written to a temporary file and moved;
       `Files` holds only what it is; read only through a signed link (#17 below). **Written:** a process form's `Files`
       field takes **any file** but one that runs, as chat and tickets do (no setting; a process that wants pictures only
       says so in its `[Validate]`) - a picture shows, any other file is a card with its kind, name and size that downloads
       it, on the form, on a submitted step and in a list cell (every FileRef a screen gets carries `isImage` and `size`,
       from the file's row: `IFileFacts`); at most `Files:MaxPerField` files in a field (20); a full disk answers in words
       (507); **Administration → Files** with "Check files" - every row's content is there and its SHA-256 is right (on
       demand, admin; it only says). **Rules:** no versions - a new upload is a new file; a file taken out of a form only
       loses its reference there (its row and content stay; a submitted step keeps its own files for good); **no clean-up of
       files nobody refers to** (user) - so no link table for a step's files either (a step's files are read from its
       values); chat retention and a replaced profile picture still delete theirs, as before; virus scanning is the
       customer's antivirus on the files folder, none built in; how long files are kept is the customer's. **Not now:**
       small copies of pictures (a list shows the picture itself; only if lists get slow), S3 / Azure behind `IFileStore`
       (with the first customer who asks), search inside files. Detail: `BackEnd/CLAUDE.md` "Files".
9. [ ] **Reports** — average duration, bottleneck step, process volume, timer/SLA breaches. *A sample was shown,
       waiting for a decision. Not now (user, 2026-11-20): later.*
10. [ ] **Integration** — starting/acting through the API (`ApiClient` in Actors), webhook. Plan first, then code; not now
        (user, 2026-11-15: too detailed for now).
11. [x] **Withdrawal by the initiator** — taking the request back before anyone acts on it. *Decided 2026-11-15: not built - a
        started process stops only when an administrator cancels it (Process monitor).*
12. [ ] **Notifications (e-mail, then Teams)** — near the end. Researched (2026-10-08), stages: (1) outgoing notification
        (a task arrived, a timer is approaching, a process finished) — one interface, the provider is the customer's setting: an on-premises SMTP relay
        or Microsoft 365 Graph `sendMail` (Exchange Online SMTP AUTH basic auth shuts down at the end of 2026); an outbox written
        in the same transaction as the engine + sending/retrying in the background; the content is generated from the Ids
        at send time. (2) a link to the task in the e-mail (after sign-in #13, one-click approval: a signed one-time link or an
        Outlook actionable message). (3) incoming e-mail → starting a process: one mailbox per process (request@…),
        the sender is matched with `Users.Email` (the initiator), subject/body go to fields, attachments with #8; reading via a Graph notification or
        polling once a minute; replies are matched by the process number in the subject (ServiceNow "watermark").
14. [ ] **Team inbox (shared inbox)** — *Postponed (2026-10-08; researched); needs a connection to the company's mail
        server.* **Design saved 2026-11-20 (user: design now, code later - the user comes back to it):**
        `_bmad-output/planning-artifacts/shared-inbox-design.html`. Not a module of its own (user: tickets, a shared inbox and
        process tasks as three things would be too much, in code and to understand): **an e-mail to a shared address opens a
        ticket** of a project the mailbox belongs to - assignment, status, internal notes (today's comments), files,
        notifications, search and permissions are the work tracker's; new is only the mail side (IMAP/SMTP first, matching a
        chain to its ticket, "Reply to customer" from the shared or one's own address, a contact outside the company). Sent
        mail carries only the reply's own text, never the quoted history or a note. Six decisions wait in the document's
        section 8. What follows is the 2026-10-08 research. A shared address per department/team (support@, purchasing@); every incoming conversation is a record: whom it is assigned to, status
        (open/on hold/done), internal note, replying from the system with that address; a manager sees all of their team's (organization chain)
        conversations and workload; a process can be started from a conversation. Examples: Front, Hiver, Help Scout, Zendesk,
        Google Groups Collaborative Inbox. Connection: Microsoft 365 Graph (with Exchange "RBAC for Applications" the application
        reaches only the shared mailboxes that are connected), Google Workspace Gmail API, on-premises Exchange/IMAP. Legal: only shared
        (role) mailboxes are connected; opening an employee's personal corporate mailbox to a manager runs into the proportionality/prior notice
        requirements of KVKK Principle Decision 2026/2035 (16.09.2026) and the Constitutional Court (AYM) 2018/31036 (12.01.2021).
        Will work together with #6 (claim): saying "I'll take it" for a conversation is the same mechanism as claiming a step (user, 2026-10-08).
13. [x] **Sign-in (authentication)** — written (2026-10-27, migration 0050; user decisions, Sally). Our own code,
        no package (ASP.NET Core Identity's approach was taken as the model): e-mail + password; the password hash is PBKDF2-HMAC-SHA512
        (210,000 iterations, a salt per person) + a pepper key kept outside the database (`App_Data/auth.key` or
        `Auth__Pepper`; not regenerated while passwords exist); access token 15 min (checked on every request against the person's
        `SecurityStamp`) + a refresh token that isn't stored (an HttpOnly cookie in the browser, in the response for an app); the lockout is
        derived from `SignInEvents` (4 wrong → 15 min, a stop after 3 lockouts, only an admin unlocks); optional two-step sign-in
        (TOTP + QR + 10 recovery codes); invitation / reset link (admin "Copy sign-in link", one-time); the first
        admin's link is in the log and in `App_Data/first-sign-in.txt`; `Users.Username` removed. Screens `login.html`,
        `password.html`, `<bpm-user-menu>` at the top right, the sign-in status in the Organization person window, "Sign-ins" in Audit
        log. Detail: `db/README.md` "Sign-in". **Remaining:** a request log (who, when, method + address, status code,
        duration; no body — discussed on 2026-10-08); no per-device session list and no closing a single session (on purpose:
        the refresh token isn't stored); who unlocked isn't recorded; reset by e-mail with #12.
15. [x] **Inventory and trade package** (2026-10-08, plan approved; optional, given to the customer) — with the platform's own
        processes: items (no semi-finished/finished split, `IsForSale`), a self-referencing many-to-many product tree, companies
        (customer and/or supplier), purchase quotes + their notes, purchase (partial receipt), sale (partial delivery), production order,
        count. Each item's counts are in a table (`Stock`: only Ready since 2026-10-26 - Embedded and Reserved are worked out on
        read -; the total isn't stored, it is summed on screen; user decision: a table, not a view), the movement table was removed on 2026-10-11 (module migration 0006; it is in the record of past processes). The received/delivered/made quantity isn't stored either (2026-10-11, module migration 0007: `Received`/`Delivered`/`Made` removed; no "remaining" check per line);
        only the `StockBook` class writes the counts, in the same
        transaction; negative stock is blocked (DB CHECK + a single lock). Permission: the process's Start list (Administrator
        + Utku Berberoğlu; changed from Design). No column was added to `WorkflowInstances`; the number comes from there with a join.
        What came to the core (SDK 1.14): the shared data module `[DataModule]`, `[DataList]` list pages (the
        Inventory group in the menu, `data.html`, `<bpm-tree>`), `IProcessData.Lock`, `IFlowContext.RunStepId`,
        `Tables.WorkflowInstance.RequestNumber`; on start, the request row is saved before the process code (same
        transaction). Setup: `db/package-inventory.sql` (Embedded has been calculated since 2026-10-26, no drift check needed).
        Picking a record per row in a table field came with SDK 1.17 (an item is chosen by code or name on each row, 2026-11-24).
        **Names (user decision 2026-10-09, short):** processes Item, Count, Produce, Buy, Quote, Sale;
        reports Prices, Stock report, Production report, Purchase report, Sales report, Companies
        (the purchase/sales/production lists turned into report processes: date range, company or item, "Only open", a row ▸ expands,
        CSV). Production is separate work from purchasing: the Production group stays separate. The quote note ("Add note to a quote") stays
        as it is for now; a note structure for all processes will be thought about later (user, 2026-10-09). The Company process
        deleted on 2026-10-09 (the form on the Companies page) came back on 2026-11-24 (Q3, the owner reversed it): **Company** is a
        background process opened from Companies (New company, Edit), Companies is a list, a company's orders are in the Sales and
        Purchase reports (its row's Sales / Purchases open them filtered). Sales: Sale ·
        Sales report · Companies. **The Stock list was deleted** (user decision 2026-10-09): Stock report (now the package's)
        took over all of it — Search, Show (All / For sale / Not for sale); image, row ▸ parts, row buttons.
        Products: Item · Stock report. **The counts are named after the column** (user decision 2026-10-09): Ready, Embedded,
        Reserved, Total = Ready + Embedded + Reserved (not stored, 2026-10-11 module migration 0005; the single-row Warehouse of that day was removed too — warehouses came back in a new form on 2026-10-12, below —: a movement
        that isn't on the production line is on the shelf). **Production reserves its parts** (user decision 2026-10-09, module migration 0003):
        when a Produce order is opened, every part needed, down to the lowest level (order quantity × tree; a subassembly is made inside the order), is reserved from the shelf
        (Ready) for the order (Reserved); if anything is short, the order is rejected. **Production in one go** (user decision 2026-10-11):
        on the Production step **Done** (the whole order is made, the parts are consumed from what was reserved) or **Cancel** (nothing is made,
        every reserved part goes back to the shelf); "Made now" and recording part by part were removed. Handing to the line by hand and OnLine were removed too.
        Production report (2026-11-25): the orders with where each is, made, scrap, lot and performance; a row not finished opens onto
        the parts set aside for it (its Structure button, Order No. field and diagram were removed, Q2).
        **Tables with plain names** (user decision 2026-10-11, module migration 0004): the `Inventory_` prefix was removed (module tables
        have no prefix; the core rule is `DataModels.Find`). Purchase and sale are separate tables (`Purchase`/`PurchaseLine`, `Sale`/`SaleLine`;
        the old `Order.Kind` removed); production is `Production` + `ProductionItem` (production ↔ item many-to-many: several products in one production —
        the Produce process writes a single product today); the product structure is Item ↔ Item many-to-many (`ItemComponent`); the counts are `Stock`, the rule class
        `StockBook`. The table of sub-productions was opened (module migration 0008): `ProductionRelation` (production ↔ production many-to-many,
        `ParentProductionId` / `ChildProductionId`; the quantity isn't stored, it derives from the parent's products × the tree) — no code yet
        writes or reads it. `ProductionItem.Ready` + `InProcess` (module migration 0010) were never written, removed in 0021. **Production log and performance (user decision 2026-10-26, module migration 0021):** `ProductionLog` — who, from when to when, how many good and how many scrap pieces they made; that day's target is written into the row from the recipe; performance = (good + scrap) × target ÷ duration, quality = good ÷ total, both derived; the single gate is `ProductionLogBook` (one run of an item at a time). Production is still done in one go (stock on Done); Produce's Production step records the runs (Start run / Finish run, 2026-11-25) and the Production report shows the performance; the station column comes with phase 7. **Quantities** became whole numbers on 2026-10-11 (module migration 0009), and since 2026-10-23 they are **in the item's unit and decimal** (user decision, module migration 0017): the `UnitOfMeasure` table (code, name, how many decimals — pcs 0, kg/m/l… 3), every item is tied to one (`Item.UnitOfMeasureId`; the text `Item.Unit` removed), quantity columns `DECIMAL(19,6)`, prices `DECIMAL(18,4)`. Since 2026-11-25 every form's quantity field is decimal (Produce's and the orders' too); there is no unit screen (the Item card takes the unit by its code). Next: the behaviour of sub-production (who reserves, rejecting cycles, showing it in the tree) and order tracking — separate steps. **Warehouses (user decision 2026-10-12, module migration 0013):** the `Warehouse` table (the name is unique among the non-deleted ones, no code column, exactly one default warehouse; the migration opens `Main`) and the counts per item **per warehouse** (`Stock`: its own `Id`, `ItemId` + `WarehouseId` unique; earlier it was a single row per item). `Item` and `ItemComponent` didn't change. **Warehouse types (user decision 2026-10-23, module migration 0015):** what a warehouse is (main, production, finished goods…) is in a separate table, `WarehouseType` (name unique); every warehouse is tied to a type (`Warehouse.WarehouseTypeId`, required), a type can have several warehouses; the existing warehouses got the `Main` type. Behaviour by type doesn't exist (don't add it without asking); the Warehouses page (2026-11-25) adds and changes warehouses, a type screen doesn't exist. **Recipes (user decision 2026-10-23, module migration 0016):** the product structure is in the recipe — `ItemRecipe` (item, name, exactly one default; an item can have several recipes) + `ItemRecipeLine` (the old `ItemComponent`, `ParentItemId` removed). The list sent to production is `ProductionItemPart` (a part of the recipe or its alternate, `ReplacesItemId`, quantity): it doesn't change once sent and isn't tied to the recipe; `ProductionItem.ItemRecipeId` tells which recipe it was sent with. `Stock.Reserved` was removed: what is reserved is the list of uncompleted orders (the "Ready → Reserved" description above was valid until this date). Picking an alternate on the order (Produce's "Alternates chosen") and the recipes on the Item card came on 2026-11-25. **CRM and document groundwork (user decisions 2026-10-26, module migration 0026–0029):** country (ISO, 249) and currency (USD default, EUR, TRY, CNY) tables; addresses are worldwide (region, country) and can be linked to anything (a company, our own company — `Company.IsOwnCompany` —, a warehouse, a sales document), an address line doesn't change; on the company a tax office (optional), web, owner, a single payment term (its direction comes from the document), a special price list, group company; contacts (`Contact` + `CompanyContact`); purchase and sale have the same shape (in the header the contact, payment term, validity, the other party's no.; on the line discount and VAT percentage, cost on sales; totals aren't stored; a quote is a phase of the process); `PurchaseQuote` → `SupplierPrice`; lead, opportunity (stage, stage history, loss reason, source), activity (one table). Support tickets, contracts, campaigns and exchange rates are deliberately left out; screens and forms later. **Card master data, warehouse, receipt / delivery (user decisions 2026-10-26, module migration 0022–0025):** another unit + factor (`ItemUnitConversion`; quantities are still in the item's unit), barcode, tax rate, sales price list, lead time / minimum order, reorder level per warehouse, weight and dimensions, the card's files in one table (`ItemFile`); no item group. Addresses in one table (`Address`, `Warehouse.AddressId`); no warehouse column on documents, moving between warehouses is `StockTransfer` + `StockTransferLine`. Receipt and delivery are a row per step (`PurchaseReceipt`, `SaleDelivery`). `Stock.Embedded` was removed, it is calculated. The processes (porting) and the screens don't exist yet. **Repair (user decision 2026-10-23, module migration 0020):** `Repair` (a product that came in for service; Id = the repair process's Id; product, serial no., the company that brought it, a reason other than a part), `RepairFault` (the faults found, one-to-many: part, its lot, reason, quantity), `RepairPart` (parts taken from the warehouse; `StockBook.UseInRepair`), `RepairReason` (the list of reasons), `WarrantyMonths` on the card. Warranty and fault rates are derived. The repair process, its form and its reports don't exist yet. **Brand, model, lot and serial (user decision 2026-10-23, module migration 0019):** `Brand` (name unique), `BrandId` + `Model` on the card (brand + model is one card), `Tracking` (None / Lot / Serial), `LotPrefix`, `ShelfLifeDays`; `ItemLot` is both a lot and a serial (serial = a lot of 1; `Number` is unique across all items, the system gives a prefix + 7 digits; the step that created it is `WorkflowStepId`, the supplier and the order come from there), `ItemLotDelivery` (the lot shipped in a sale). Stock isn't kept lot by lot, picking a lot isn't required (`ProductionItemPart.ItemLotId` empty = not picked). On receipt and on Done a lot / serial is created automatically; since 2026-11-25 the card has its tracking fields, receiving takes the supplier's lot number and the expiry, a delivery names the serial numbers that leave; picking lots for production is not there yet; product-by-product traceability (`ItemLotComponent`) with the scanning form. **Recipe extras (module migration 0018):** part scrap `ItemRecipeLine.ScrapPercent`, process loss `ItemRecipe.LossPercent`, cycle time `ItemRecipe.StandardSeconds`; empty = not given; scrap and loss are applied when an order is sent (2026-11-24: each part's total grossed up by the share lost and rounded up to its unit once), performance is a separate step. **Alternates (user decision 2026-10-16, module migration 0014):** `ItemAlternate`, the card's many-to-many relation to itself (`ItemId`, `AlternateItemId`: Alternate can be used in place of Item; `IsTwoWay`, on by default = each can replace the other, if off, one way only). A pair is a single row, a card can't be its own alternate; being an alternate doesn't spread (A–B + B–C doesn't mean A–C); tied to the card, not the recipe. Since 2026-11-24 a production order can send an alternate instead of a part (same unit only; `ReplacesItemId`); the Item card lists and writes its alternates (2026-11-25). Using it is optional: every operation that doesn't pick a warehouse works in the default warehouse (`StockBook` can be given a warehouse), the reports and the product tree show the total of the item's warehouses (`StockBook.Totals`, not stored). The Warehouses page came on 2026-11-25; still to discuss as separate steps: picking a warehouse on forms, a process for pulling goods between warehouses (transfer). **Count** is a background
        process (not in the menu and not on the home page), opened from Warehouses (the whole warehouse) or a Stock report row (one item); since 2026-11-25 a sheet
        of one warehouse: Book worked out, Counted typed, a line left empty not counted; Approve corrects the shelf by each line's difference from its book
        (`StockBook.CountFrom`), Send back for recount needs the approver's reason. **Prices became a report too** (the same day): Search, Only valid (on by default);
        quote ▸ its notes, buttons Add note / Order; in the Buying group. The package has no list page left (`[DataList]` stays in the core).
        **From report to work (2026-10-09):** row buttons (SDK `[RowAction]`; in the list's `[DataList]` or in
        the report's `[Command]`) — Stock report: Edit, History, and behind "⋯" Count,
        Make (an item that has parts), Order, Sell (for sale); Prices: Add note, Order (supplier, currency, item,
        price filled in). The button opens the related process with the form filled in; only those who can start
        that process see the button.
        **The pages' rewrite (design 2026-11-24, `_bmad-output/planning-artifacts/ux-designs/ux-BPM-2026-11-24-trade-package/`):**
        the shared groundwork is in the module (2026-11-24, no schema change; `BackEnd/CLAUDE.md` "The pages' shared
        groundwork"): the one stylesheet `Inventory/Styles/trade.css`; "where it is" for every report (`WhereItIs`,
        the state words `TradeState`); order progress derived (`OrderProgress`: ordered, received / delivered, remaining);
        a supplier's price for a quantity ("for quantity" = at least that many) and its least order (`SupplierPrices`);
        money with the currency's decimals and the totals (`Money`); one item choice per table row (`ItemChoices`); a
        count against its sheet's book (`StockBook.CountFrom`); scrap, loss, another recipe and alternates on sending
        a production (`StockBook.PartsFor`, `StartProduction(items, instead)`); a cancelled production gives its parts
        back (`CancelProduction`, from the process's `[Cancelled]` code) and Reserved counts only open productions;
        Done puts the logged good pieces on the shelf when runs counted any, else the quantity ordered (question 10, the
        lead's working answer, still open); guards for "Remove from use" (`RemoveFromUse`); per-warehouse numbers
        (`WarehouseStock`); reorder suggestions (`Reordering`); an item's history with "Ready after" (`ItemMoves`).
        **The pages and processes (2026-11-25, done; `BackEnd/CLAUDE.md` "The pages"):** the menu keeps 12 items (Warehouses
        and Reorder suggestions in; Quote and Add note to a quote opened from Prices; Company, Item history and Count opened
        from rows); Buy and Sale are one shape - Quote (Save quote comes back to it by a path to the step itself - since
        2026-12-01, when the product dropped the Condition step it went through; Close quote, once the quote was saved, ends it
        with a reason: "Quote closed" in the reports) → Order → Approve (not by the initiator; the party and the items checked
        again; Send back and Reject with a reason) → Receive goods / Deliver (part - back to the step by a path to itself while
        something is still to come, the order ends after the last -, or close - with a reason while something is
        still to come) -, the order written from the quote on and counted as on order / to deliver only once approved; Count
        is a sheet; Produce records runs; the Stock report's ▸ is an item's structure; a record form saves a known code only
        when it was opened from the Code list; the shared rules moved into the module (`ReportPeriod`, `CompanyClock`,
        `CompanyRecords`, `SupplierOffers`, `QuotedPrices`, `StockBook.SetRecipes` / `Receive` with lots, one open run in
        `ProductionLogBook`, `OrderFlow`, `StillInUse`); one "today" on every page - the company's clock (`ReportPeriod.Bounds`,
        `CompanyClock.TodayOf`). `db/package-inventory.sql` runs any number of times: on a new database it installs the
        package, on one that has it it brings the package's rows to its designs, a second run changes nothing; the steps after
        running it (restart the API, save and use a new version of each other package process) are in the file's header. The
        package's processes still open when the package is updated are not carried over: finish or cancel them first (the
        release note says what would fail).
        **Open:** question 10; a production an administrator cancelled before
        2026-11-24 kept its parts set aside - since Reserved counts only open ones, they are in no number until a count
        corrects the shelf or a one-off module migration gives them back (proposed, not written).
        **Left for later, until a customer asks (owner's decision 2026-11-25: no more features for now):**
        - *Not yet tried by hand:* a recount (Send back for recount, count again, approve); adding and removing a warehouse and
          changing the default while a production is open; choosing an alternate part (the sample data has no item with one);
          typing an existing item or company code without choosing it from the list; approving as a second person (it needs a
          separate browser profile: signing in as someone else in the same browser signs the owner out); the Taxes and Price
          lists pages beyond a first look (on 2026-11-25 two taxes and one price list were added and listed as typed, the Item
          card offered the tax and the price list); the package file and the module migrations on PostgreSQL (so far run on SQL
          Server only). Buy's totals with their Tax row and clearing a line's Tax were not seen: in a scripted look on 2026-11-25
          the Tax cell filled from the item's default tax, but a typed Unit price (once the Quantity too) was emptied when the
          page was drawn again, Amount stayed empty and no totals showed - the values were set by script, so check it by hand
          before calling it a fault. Whether the Item card kept its chosen tax after Save, and the Company form's price list,
          were not checked.
        - *Decisions waiting for the owner:* who approves when there is one administrator (today the person who starts a Buy,
          Sale or Count is left out of its Approve step and nobody else is on it, so an administrator must delegate the step to
          himself; proposed: the starter's manager, else the Administrator position); what Done puts on the shelf and what
          happens to the parts when fewer were made than ordered (today the logged good quantity, and the parts of the whole
          order are used up); a finished sub-assembly on the shelf is not used by a production (the owner's earlier decision;
          customers may expect otherwise); running the package file again resets step and action names, field labels and their
          order to the package's (acceptable for test data; to decide before a customer has the package).
        - *Left out on purpose, with the path if it is wanted:* two taxes shown separately on one line (a "parts of a tax" table
          under `TaxRate`; the lines do not change); hiding a table column (a product feature; today an empty Tax column shows
          for a company with no taxes, and the lines' Tax Id column is hidden by page CSS by its position); the lines' tax
          carried in two text columns, Tax (shown) and Tax Id (hidden by page CSS by its position), which is fragile and wrong for
          rows pasted from a spreadsheet - the owner's chosen fix, a table cell that holds a record reference, is in the product
          since 2026-12-04 (a grid's **Dropdown column**, `FieldDataTypes.ColumnTypes` + the table editor; BackEnd/CLAUDE.md
          "Table lines"); moving the package's Tax + Tax Id to one Dropdown column is the package's own change, not done (its
          lines code reads Tax Id, and installed package code is the customer's); tax-inclusive prices, tax by customer or delivery place,
          withholding; purchase requisition, returns, invoices, leads and opportunities, repair, stock transfer between
          warehouses (the tables exist for the last four).
16. [x] **Process groups (menu breakdown)** (2026-10-08, migration 0032) — in the menu Processes → group (Products,
        Production, Buying, Sales…) → the processes and the processes' lists. One level; a group is visible to anyone who can open
        at least one item in it (no new permission). `TemplateWorkflowGroups` (the name in one place) + `TemplateWorkflows.GroupId`;
        the admin manages the groups: Design → **Menu groups** (add, rename, reorder, delete if empty), the process's Settings →
        **Menu group**. Not part of the version; recorded in the audit log. Package processes are installed with their groups.
17. [x] **Images (the first step of files)** (2026-10-08, migration 0033) — the `Files` table holds only the information (hash,
        size, type, name, uploader); the content is in a server folder (`IFileStore` = `LocalFileStore`, `Files:Path`; if empty,
        `App_Data/Files`), named by its SHA-256, the same content once. Only JPEG/PNG/WebP/GIF (from the first bytes; no SVG),
        size limit `Files:MaxBytes`. A file can't be reached by its Id: the screen that shows it (which checks the permission) gives a time-limited signed
        link (`FileLinks`, ASP.NET Data Protection, `Files:LinkMinutes`); a new file on a form must be either the sender's
        own upload or one shown to them (`FileGate`). New field type **Files** ("Images" in the page
        designer), SDK `FileRef` + `Tables.UploadedFile`. Item images: `ItemFile` in the module (the old `ItemImage`; `Kind` image / document, order; the first image is the main image),
        "Images" on the Item card, a small image in Stock report. The test images are from Wikimedia Commons
        (`db/dev/sample-image-sources.md`). Backup: the database + the files folder together.
        **Later (files):** general file types (PDF, Office) and step attachments; cleaning up uploads not tied to an owner
        (the customer's setting); a virus scanning hook; search inside files (extracted text; like search, only the records
        the person can read — `ArchiveQuery.Readers`); shrinking a large photo in the browser before uploading.

18. [x] **Reports** (2026-10-09, migration 0034) — a report is a process (`TemplateWorkflows.IsReport`, chosen only
        at creation): its page, fields (parameters) and code (`[Command]`, `<bpm-list>`, `<bpm-tree>`)
        are written the same way as a process; it has a single step (only Start; no actions, paths or scheduled start), isn't started,
        leaves no record; it opens directly from the menu, **Refresh** fills the lists with the entered parameters. Who opens it =
        the start list. The rules are in one place, `Features/Reports/ReportRules`. **Download** is open to extension:
        `IReportExporter` (first format CSV; a new format = a new class + registration), a single table model `ReportTable`, the service
        `ReportExportService` (takes the rows from where the screen takes them: the same permission); the endpoints are `POST api/Processes/{id}/Export`,
        `GET api/DataLists/{id}/Export`. Later: Excel/PDF formats, charts.
19. [x] **Background processes** (2026-10-09, migration 0035) — `TemplateWorkflows.IsBackground`: when a process is created,
        Design → New process → **Kind** (Process / Report / Background) is chosen, and doesn't change later; since 2026-11-25 (migration
        `ReportsOpenedFromARow`, the CHECK dropped) a report may be one too: opened only from a row button, not in the menu.
        It doesn't show up in the menu or in "Start new process" on the home page (`MeService`); it starts with a scheduled start or through the
        API; a "Background" label in the Design list. Later: starting another process from process code (not in the SDK).
20. [~] **Work tracking (like Jira)** (2026-10-13, migration 0041–0043) — part of the core product; separate from the process engine, with its own
        status and flow tables. **A project has tickets:** the tables that belong to a project are `Project…` (`Projects`, `ProjectTickets`,
        `ProjectTicketTypes`, `ProjectTicketComments`, `ProjectTicketFiles`, `ProjectTicketChanges`, `ProjectTicketChangeItems`),
        the shared definitions are `Ticket…` (`TicketTypes`, `TicketPriorities`, `TicketStatuses`, `TicketWorkflows`,
        `TicketWorkflowTransitions`); person, permission (`Permissions.ProjectId`), "who" list, actor and file come from the existing structure.
        **Done:** the three stages of the database (24 tables, empty): the ticket record and its flow (0041), board and sprint (0042 —
        `ProjectBoardColumns`, `ProjectBoardColumnStatuses`, `ProjectSprints`), link / label / time / custom field /
        watchers (0043 — `TicketLinkTypes`, `ProjectTicketLinks`, `ProjectLabels`, `ProjectTicketLabels`,
        `ProjectTicketWorklogs`, `TicketFields`, `TicketFieldOptions`, `ProjectTicketTypeFields`, `ProjectTicketFieldValues`,
        `ProjectTickets.WatchAssignmentId`, `WorkflowInstances.ProjectTicketId`); seed data and permission codes (0044).
        **Screens, Phase 1 (2026-10-13):** the Projects group in the menu; `projects.html` (list, New project), `board.html`
        (columns, dragging a card = a transition of the flow, ordering within a column, filters), `ticket.html` (in-place editing,
        status button, comments, image attachments, sub-tickets, history), the Create ticket window. Backend `Features/Projects`: permission
        `ProjectAccess`, the single gate that writes a ticket `TicketBook`, flow `TicketFlow`.
        **Screens, Phase 2 (2026-10-13):** `backlog.html` (the open sprints + backlog sections; ordering and moving into a sprint
        by dragging a row; Create sprint, the Edit / Start sprint window, Remove sprint, the Complete sprint
        window — the open tickets go to the backlog, a new sprint or the next sprint); while there is an active sprint the board shows only
        its tickets and a sprint strip appears above it; Sprint and Points on the ticket page; Sprint in Create
        ticket. Backend: `BacklogService`, rules `SprintRules`, bulk removal from a sprint `TicketBook.LeaveSprintAsync`.
        The schema didn't change. **Phases 3–5 written (2026-10-30, migration 0054; user decisions, Jira examined with REA,
        Sally):** the Tickets list and the project's Settings (each project edits its **own copy** of a workflow —
        `TicketWorkflows.ProjectId`; a changeable project code — old codes in `ProjectFormerCodes` keep old keys working),
        Administration → Work tracking (types, priorities, statuses, workflow templates, link types, custom fields), project
        access on the Permissions page (project administrators manage their own projects there; "Everyone" in permission
        lists; a department "and its sub-departments", `AssigneeType` `DepartmentTree`), on the ticket labels, links,
        watchers (people only), time tracking, custom fields, changing its type, Copy, starting a process from it; "My
        tickets" on Home. Left on purpose: JQL, saved filters, bulk change, automation, a drawn workflow editor, reports.
        Built clean and tried on a temporary API (the copy's insert order was fixed after it; tried again 2026-10-30). Search
        finds a ticket by its key (ERP-12; web and phone, 2026-10-30). The whole schema: `db/README.md` "Work tracking".
        **Full parity with Jira (user decisions 2026-11-06):** the plan is `tamam-eksikleri-tamamlamak-i-in-shimmying-sundae.md`
        (16 phases P0-P15; everything left on purpose above comes back in it; the layout close to Jira's, the look and the names ours;
        Jira's behaviour only from its public documentation - never a signed-in Jira or its code - and the sources in
        `_bmad-output/planning-artifacts/work-tracking-parity/SOURCES.md`). **P0 done (2026-11-06, migration `TicketSearch`):** any file on a
        ticket, words find tickets (search), the board, backlog, list and ticket follow each other live (web and phone), and a unique index
        counts empty values as equal on PostgreSQL as on SQL Server (a database rule that had not held there). **P1a done (2026-11-06,
        migration `ProjectTemplates`):** project templates (Scrum, Kanban, Bug tracking, Task tracking, Project management; edited in
        Administration), features (Backlog, Sprints, Estimation: Scrum or Kanban follows from them), a project's description, category
        and colour, archive and trash. **P1b done (2026-11-06, migration `TicketSetups`):** the two project kinds - a shared-setup project
        uses a company setup (Administration → Work tracking → Setups), an independent one its own (every earlier project). **P1c done
        (2026-11-06):** detailed project permissions (21 of them; each follows Work / Admin until a rule is written, per project or as the
        company default). Left for P1c-2: named access schemes shared by several projects, custom roles; a project's own types/statuses/fields.
        **P2 done (2026-11-06, no schema change):** rich text in descriptions and comments (headings, lists, check lists, tables, code,
        panels, links, mentions, pictures) - our own document format (`RichText`), plain texts read as before. **P3a backend done (2026-11-06,
        migration `TicketDetails`):** resolutions, versions and their release, components, votes, web links, comment reactions, flag,
        start day, time remaining, environment; moving a ticket to another project (migration `TicketFormerKeys`, its old key still opens it).
        **Scope narrowed (user, 2026-11-06: "the core was already there"):** the last four - bulk changes, saved filters, board swimlanes /
        quick filters / WIP limits, burndown and velocity - written the same day (migration `BoardFilters`). Dropped (not to be suggested again): import from Jira, e-mail notifications,
        Plans, automation, code-host integration, AI, incoming mail, timeline / calendar / forms / approvals, security levels, field
        layouts, formula and new custom field types, .docx export, workflow conditions, several boards, parallel sprints.
        **Notifications written (2026-10-27, migration 0049; user decisions, Sally):** on being assigned, on being mentioned (an `@` picker in the description and
        comments, the same as in chat), when a comment arrives on their ticket; live (a note in the corner if the page is in front, otherwise a browser
        notification) and a panel opened from the person's picture at the top right (it carries the count; it was the
        left menu's Notifications button until 2026-10-31) — no separate page (user). A notification isn't stored,
        it is derived; only the mentions (`ProjectTicketMentions`) and the moment of reading (`NotificationReads`) are. Detail: `db/README.md` "Ticket
        notifications". The build is clean; applied to live `BPM` (version 49); not tried by running it.
        **Chat sidebar and status (2026-10-28, migration 0051; user decisions, Sally):** a single search box (channel,
        conversation, everyone in the company), the unread count in Mentions, the last message and its time in conversations, collapsing sections;
        the People list stayed (the "Your team" tried in its place was rejected), online people first. A person picks their own status
        (`Users.Availability`: Busy, Away; NULL = Available), Away after 10 min of inactivity; Busy is only shown. Detail:
        `db/README.md` "Chat".
21. [ ] **Chat and meetings (like Slack and Google Meet)** (2026-10-13 / 14, analysis only) — report
        `_bmad-output/planning-artifacts/chat-and-meetings-analysis.html` (merged topic by topic on 2026-10-14: a summary table
        at the start, each topic in a single section, how the proposal changed along the way in section 16). **Result:** a module of the same platform
        that can be switched on and off, the same database. Sign-in (#13 must be moved up), the real-time channel (plain WebSocket; writing always through the
        API), chat, notifications, the meeting screen and the meeting rules are our own code (the chat side is a bit bigger than all of work
        tracking). The only ready-made part is the open-source media server that distributes audio and video: candidate LiveKit,
        Galène if ~40 people per meeting is enough; a trial before choosing. Prerequisites: sign-in, an HTTPS setup path, general file
        types (#17).
        **Decisions made (user):**
        (1) *The sales requirement* (2026-10-13; section 5): the product will be sold for money; every component must be either our own code or one whose source
        we hold, that can be changed and kept closed; no fee is paid to anyone, anything that charges per user
        doesn't fit. Those that don't fit are marked in the report (AGPL / GPL / LGPL and paid editions: Mattermost, Rocket.Chat, Matrix,
        Nextcloud Talk, Janus, BigBlueButton, Redis; signed installation; SQL Server to the letter).
        (2) *Database* (2026-10-13; section 9): "let it fit two databases; we will switch later, we won't switch
        now." The product stays on SQL Server, new code fits both engines (rule `CLAUDE.md` "Two-database compatibility": no raw
        SQL; search, locking, cross-server messaging and the schema script are behind an interface). SQL Server has no ban specific to this kind of
        application; its constraints are the Express limits and, in the paid edition, indirect access also being counted. The switch
        isn't free: 13 C# files, 52 scripts under `db/`, the module migrations and the customer's own T-SQL migration scripts.
        (3) *Meetings* (2026-10-13; section 8): like Google Meet, directly in the browser and able to be crowded. The path that is entirely
        ours (direct connections between browsers) stops at ~4 people with video; writing our own media server isn't
        feasible; hence a ready-made media server. Target: the first proposal (100 people in one meeting, 300 in a presentation,
        16 tiles on screen) was too much for the user (2026-10-14); decision (2026-10-15): the product sets no limit on people, the limit is
        set by the customer's server, if it isn't enough the server is scaled up (K21); 9 videos on screen is the design suggestion. A 50-person meeting ≈ 135 Mbit/s from the server and 1–2 cores; when the target shrinks, the architecture, the candidate
        (LiveKit) and our work don't change; what shrinks is the customer's server and line. No license
        and no per-user fee; the cost is effort + one server of the customer's (2–4 cores for the 50-person target) and its line. The figures are calculations,
        not measurements.
        (4) *Mobile* (2026-10-14; section 10): the Google and Apple developer accounts count as existing (the store fee isn't an extra
        fee); "if the customer wants their own mobile app too, they should publish it as well; we will have our own product too". The model as understood
        (waiting for approval, K22): the mobile project comes as source in the product package; we publish our own app, a customer who wants one publishes their own
        app with their own account; the notification key belongs to the publisher, the server sends directly to Apple / Google —
        there is no relay service for us to run. Suggestion: a thin native shell + the same web UI; its turn comes after chat and
        meetings.
        **Decisions before the plan (user, 2026-10-15; section 15 in the report):** the same platform; the backend and the database are definitely
        the same; the user will release the desktop and mobile apps later, they aren't written now but the design supports them (every operation
        is an API endpoint, identity from a single point, sending notifications behind a single interface). Chat and meetings come in the same version; the plan
        is phased: chat first, then meetings. Sign-in counts as done (today's `ICurrentUser`); the WebSocket opens with a short-lived
        ticket taken from the API; real sign-in later. The media server is LiveKit; its client library goes into the meeting page (the only
        exception to decision 7, written there when it is implemented). Tried on this computer (2026-10-15): it runs on Windows, needs no Redis
        on a single server, ~1 core and 136–186 Mbit/s with 50 people (the calculations held); load protection is off on Windows, for a large customer the media
        server runs on Linux. Chat is our own code, the channel is plain WebSocket. A side conversation
        is a reply thread like Slack. A message can be edited and deleted, the old version is kept; the retention period is a setting, without it nothing is deleted. A manager
        can't access other people's conversations. Later: guests (not in the plan), meeting recording, export, real sign-in,
        desktop and mobile. Where the tables go and the UI words are in the plan's database step; no table before the schema is drawn and approved.
        **Plan approved (2026-10-15; `peaceful-whistling-bumblebee.md`):** Phase 1 the real-time
        channel + channels and messages, Phase 2 reply thread / reaction / mention / file / search, Phase 3 notifications and status, Phase 4
        meetings (LiveKit), Phase 5 the link with processes and work tracking (a separate decision). The tables are in `dbo` (K2), "Chat" in the menu (K8).
        **Phase 1 written (2026-10-15, migration 0045):** `Channels`, `ChannelMembers`, `ChannelMessages`,
        `ChannelMessageVersions`; the real-time hub (`IRealtime` / `RealtimeHub`, ticket `POST api/Realtime/Ticket`, endpoint
        `/api/Realtime/Socket`); `ChannelAccess`, `ChannelBook`, `ChatService`, `api/Chat`; `chat.html`, `<bpm-message-list>`,
        `<bpm-composer>`, Chat in the menu. The build and `tsc` are clean; not tried by running it.
        **Phase 2 written (2026-10-15, migration 0046):** decisions — mentions are stored (`ChannelMessageMentions`), "also send
        to the channel" not for now, search takes the same road as process search (normalized `SearchText` + full text, otherwise the screen says so),
        an attachment can be any kind of file (except programs and scripts; an image shows in the message, the others are downloaded). On `ChannelMessages`
        `ParentMessageId`, `PinnedAt`, `SearchText`; new `ChannelMessageReactions` (emoji binary comparison), `ChannelMessageFiles`,
        `ChannelMessageMentions`. In the side panel the reply thread, pinned messages, Mentions, message search; reactions (a palette of 8), the @ person
        picker, attaching with 📎 / paste / drop, the channel's @N badge, opening at the message's place from search / from a mention. The build and `tsc`
        are clean; applied to live `BPM` (version 46); not tried by running it. The full-text component isn't installed on this server: message
        search says "not installed".
        **Phase 3 written (2026-10-15, migration 0047):** decisions — the menu badge and notifications like Slack, the retention period deletes the attachments
        too. `ChannelMembers.MutedAt` (muting); the Chat badge in the menu (`GET api/Chat/Badge`: direct messages that aren't muted
        + messages that mention you, a dot if there are other unread ones); a browser notification (the backend picks the recipient: a direct message, a mention,
        a reply in a thread you started or replied to; muted ones excluded; `ts/chat-alerts.ts` on every page, `ts/alerts.ts` since 2026-10-27); the online dot
        (from the live connection, in memory, a bulk `presence` message); `Chat:RetentionDays` (`TimerRunner` once an hour, a thread is deleted
        whole, with its attachment files that aren't used elsewhere). The build and `tsc` are clean; applied to live `BPM` (version 47);
        not tried by running it.
        **Phase 4 written (2026-10-15, migration 0048):** decisions — the tables as drawn (`Meetings`, `MeetingParticipants`,
        `UpdatedAt` in both), every employee who gets the link joins (also to a private channel's meeting), the API starts and
        stops LiveKit, LiveKit's official file is used (1.13.10, SHA-256 checked, `release/download-livekit.ps1`; its source is in the product
        owner's GitHub forks: `utkuberberoglu/livekit` tag v1.13.10, `utkuberberoglu/client-sdk-js` tag v2.22.3,
        both the same commit as the original — checked on 2026-10-15). 📹 Meeting in the channel and direct-message header; a live card in the channel (who is inside, Join;
        when it ends, the duration and the number of people); `meeting.html` (camera preview and device choice before joining; the speaker or the shared
        screen large, 8 small, the rest paged; Mute, Camera, Share screen, Leave). The browser's connection setup is relayed
        through the API (no extra certificate), who comes in and goes out is written from these connections; an empty meeting ends after `Meetings:EmptyMinutes`.
        The build and `tsc` are clean; applied to live `BPM` (version 48); not tried by running it. Phase 5 (the link with processes and work
        tracking) needs a separate decision.
        **Meeting extensions written (2026-10-27; user decisions, Sally; the schema didn't change):** chosen from the Google Meet
        comparison — in-meeting chat (the card's reply thread; someone in the meeting can write even if they can't see the channel), raising a hand and reactions,
        a people panel, host (the starter + those who can manage the channel): mute everyone / one person, lower a hand, remove, lock = waiting
        room (while locked a person knocks, the host lets them in; when the last host leaves, the lock opens), changing devices during
        the call, a connection indicator, an attendance report (for the host, CSV). Background blur wasn't done (it would have been a second exception
        to decision 7). The build is clean; not tried by running it.

22. [ ] **Mobile app (Flutter)** (2026-10-28; written, not yet tried on a phone) — for using the product, not developing it: sign-in,
        Home, the processes (seeing them, opening and acting on tasks, starting one), chat and the notifications; no designer and
        no administration. Decisions: **each company publishes the app under its own name in its own Apple / Google accounts** —
        they take the provider's ready app and upload it (no shared app of the provider in the stores, so no push relay); **push
        notifications are a must** (chat) — content-free ("You have a new message"), sent by the company's own server with its
        own Apple (APNs) and Google (FCM) keys, the details fetched from the server; **process forms in a WebView** (the same page
        renderer and `page.js`; the action goes to the backend as today), **everything else native Flutter** (Home, lists, chat,
        notifications, the user menu). The licence was changed the same day (`LICENSE`): the customer may change the
        code as it wishes, but may not sell or pass it on, the mobile app included. To decide later: the fees.
        **Plan approved (2026-10-28)** — more decisions: task push too; private distribution (Apple Business Manager Custom App,
        Managed Google Play); the code in this repo under `Mobile/`, test builds (APK) on GitHub Releases until the stores; a Mac is
        available (Android and iOS together); the provider builds each company's app by default, a company may build it itself
        with the same script; push text is fetched on the phone from the company's server (Apple / Google carry only a
        content-free wake-up), iPhones straight to Apple (the company's APNs key), Android through FCM (Google Play services are
        closed source — accepted, like Apple's own service); the WebView only for process pages (forms, reports, process data
        lists) — notifications, tickets, the process flow (drawn natively) and everything else native; meetings native
        (LiveKit Flutter client). Design reference for fonts, colours and layout: the user's "NexusFlow" sample (Plus Jakarta
        Sans, cobalt actions, the user top right, four tabs). Phases (the user approved all of them at once): M0 design (Sally),
        M0.5 a spike on real phones, M1a web bugs found on the way (`api/Dashboard/{userId}` did not check the caller, dates
        without `Z`, the versioned `page.css` needed a token, forwarded headers, the two-step `otpauth://` link and issuer name,
        `Frontend:Path` in production), M1b the mobile backend (`api/Info`, task news, device table, APNs + FCM senders,
        triggers, the flow's history), M2 the app's base, M3 Home and processes, M4 chat, M5 notifications, tickets and Me,
        M6 meetings, M7 finishing (stores, legal, guides).
        **Written (2026-10-28):** the API additions (push to Apple and Google with no content, the device table 0052, task news,
        `api/Info`, `api/Me/Badge`, `api/Me/PushText`, the flow's history, the meeting relay for phones, the TURN relay setting),
        the web's in-app mode (`FrontEnd/ts/app-bridge.ts`) and the Flutter app in `Mobile/` (`Mobile/CLAUDE.md`; every area:
        sign-in and two-step, Home, processes and the drawn flow, the process pages in a web view, chat, notifications,
        work tracking — a Projects tab with each project's tickets, a simple board and New ticket, the whole ticket page,
        My tickets on Home (2026-10-30) —, Me, meetings), the build scripts (`release/build-mobile.ps1`, `.sh`) and the company and provider guide
        (`Mobile/README.md`). It analyzes clean and an Android debug build compiles; **nothing has run on a phone yet** — the
        first check is the list at the end of `Mobile/README.md` (M0.5), the iPhone build and its notification extension need
        the Mac (`release/build-mobile.sh`), the store accounts and keys are each company's. **Later, by decision:** two panes
        from 600 dp, the "Return to meeting" bar, CallKit / ConnectionService, iPhone picture-in-picture and screen sharing.
        **To discuss** (found while building): a "reject" flag on actions (the app does not guess from names), live news when
        a ticket changes (the phone fetches it again on a notification about it, on pull to refresh and when coming back), the people who replied in a thread (avatars), a channel's member list,
        opening a thread at an old reply, e-mail and department on the person card, a "started by me" filter for Home's See all,
        the dated delegation starting telling the delegates (today only Home refreshes).

23. [x] **SQL Server or PostgreSQL, the customer's choice** (user decision 2026-11-02: "the customer installs whichever
        they want; no errors; as simple as possible; another database can be added later"; simple code). Decision 11.
        The plan, approved with all four recommendations: (1) the schema's single source is the EF model, one generated
        migration set per database; (2) the API creates and upgrades its database itself at start; (3) PostgreSQL 18 or
        later; (4) the first administrator is made by the API at its first start from a setting.
        0. [x] *Proof* (2026-11-03) — the SQL Server schema EF makes is the one `schema.sql` made but for the two changes
           made on purpose (`SchemaVersions` gone, the 25 UNIQUE constraints are unique indexes of the same name):
           every type, length, named default, check, index, filter, key, delete rule, trigger, the sequence and the rows.
        1. [x] *The engine seam* (2026-11-02) — `Database:Engine` + `ConnectionStrings:Database`; `App.Persistence/Engines/`.
        2. [x] *One schema source* (2026-11-03) — `AppDbContextSchema.cs`; `Baseline` migrations; `DatabaseSetup` at start
           (`SqlServerTakeOver` for a version-55 database: tried on a copy of the live `BPM`, twice; a new database: made,
           first administrator placed, twice); `db/schema.sql`, `db/migrations` frozen in `db/legacy/`;
           `setup-first-admin.sql` replaced by `FirstAdministrator`; `update.ps1` and the guides without sqlcmd.
        3. [x] *The PostgreSQL engine* (2026-11-03) — `Engines/PostgreSql/`: Npgsql 10, its `Baseline`, search over
           `tsvector` (unaccent, GIN), `pg_advisory_xact_lock`, the `ci` collation, legacy timestamps. Run on PostgreSQL
           18.6: the API makes a missing database itself (on each engine, without a failed connection in the log),
           checks 18+ and UTF8, refuses a database with tables that is not its own; the schema it makes is the SQL
           Server one table by table (116 tables, 795 columns with types, lengths and NULL, 468 keys and checks, 248
           foreign keys with their delete rules, 225 indexes, the triggers, the sequence) but for the search indexes.
           Equality, LIKE and substring search ignore case as on SQL Server (I = i, accents count).
        4. [x] *Data scripts and the inventory package* (2026-11-03) — the samples and `package-inventory.sql` run with
           psql as with sqlcmd and make the same rows (organization, 205 people, permissions, 13 designs, versions,
           ticket data, 53 package tables, 286 rows the package starts with); the package's 29 migrations are SQL
           Server's (`*.sqlserver.sql`, the record keeps the plain name), its PostgreSQL file
           `0001_rules.postgresql.sql` is their end state (56 checks, 19 keys, 24 unique indexes, the rows).
        5. [x] *Check* (2026-11-03) — the same tour of the API on both databases, no failure in either log: sign-in, the
           screens' reads, chat (post, edit, react, pin, search), work tracking (project, tickets, the list's search,
           board, backlog, comments, labels, key search), a process designed, versioned, made live, started and
           approved to Completed, the package's lookups and reports and a page command writing a process table, the
           archive search (Turkish letters, word starts). `RenumberAsync` became a MERGE (one ordering, both databases).
           Not done: a look at the screens in a browser on PostgreSQL.
        6. [x] *Documents* — CLAUDE.md, BackEnd/CLAUDE.md, db/README.md, decision 11, `update.ps1`, the release note.
24. [~] **The product's tests** (user decision 2026-11-03; decision 12) — one command, `release/test.ps1`, for us and for
        the customer; the plan was approved in phases.
        0.–3. [x] *The rig and the system tests* (2026-11-03) — `App.Testing`, `App.Tests`, `release/test.ps1`; the rule
           tests and the system tests (sign-in, organization and permissions, designer and engine, chat, meetings, work
           tracking, page design, forms, process data), green on both engines. The first full run found 7 product bugs,
           all fixed (the release note). 2026-11-05: the memory tests (`Features/Memory/`).
        4. [~] *Screens* — [x] the pages' own rules with Node's runner (`FrontEnd/tests/`); [ ] screen tests in a real
           browser (Playwright, user decision 2026-11-03; Chromium is downloaded once, about 150 MB - ask first).
        5. [ ] *Proof that the tests catch bugs* (documented rules broken in the code one by one, each one breaking a
           test) — *Stopped by the user; not suggested again.*
        6. [ ] *The standard for the customer's own process tests* — `App.Processes.Tests` (a customer path, it comes
           once with the setup); the design is exported as a version file into the process's folder
           (`TemplateWorkflowVersions.Content`) and loaded into the scratch database; the tests drive the process by its
           step and action names: start, act, check the path taken, the form values, the tables (`Query<T>`) and who
           sees the next step; one sample test and the writing rule.
        7. [~] *Documents* — [x] CLAUDE.md "Commands", decision 12, the release note, `FrontEnd/CLAUDE.md`,
           `.claude/commands/test-plan.md` (2026-11-15); [ ] a tests section in `BackEnd/CLAUDE.md`, `release/package.ps1`
           running the rule and system tests before it packages.

25. [~] **Knowing who uses the product (licence)** (user, 2026-11-15: the licence matters most) — code in the product that
        tells us the company using it. **Written 2026-11-19 (user decisions that day; built, types refreshed, the full test
        suite green - 505 + 22, the report's own 13 rule tests in it):** a monthly **installation report** from the server to
        `https://arvord.com/api/installations`; no signed licence file (not needed for now). Sent: an id derived one way from
        the installation's own secret key (the sign-in pepper; nothing new stored), `Server:Address`, the company name only if
        `Auth:IssuerName` is set (the core has no company name or address and none is added: the address tells the company),
        the version, the database, the number of people and how many of them have set a password; nothing else (not "signed in
        during the last 30 days": a person kept signed in makes no sign-in event, so it would count too few). The answer
        carries the latest version: an administrator reads "Arvord X is available." in the user menu (`MeDto.NewVersion`; no
        new request). **How often (user: no repeated requests):** at most once a calendar month, on a day 1-28 derived from
        the id, or the first round after it; one try, no retry (a failure is one log line); the month tried and the latest
        version are one small file, `App_Data/installation-report.json`, written **and read back** before the call - nothing
        is sent when it cannot be kept - so no restart sends twice; no table; the timer's round only compares a date in
        memory; never in Development (`sends: false`) or the tests (no timer, a stand-in link); browsers and phones never call
        arvord.com. Each report is written to the log. Rule tests for each (`App.Tests/Rules/InstallationReportTests`).
        **No setting turns it off** and the licence forbids blocking it (6(g); a server with no internet at all need not be
        given access), 8(a) "except the installation report", 8(e) what is sent; the lawyer reads it. The site and
        `.github/README.md` say "Your records never leave your servers" now, the latter with the monthly report. **Still to do:**
        the receiving side at arvord.com - ours, not the customer's - with a database (user, 2026-11-19: later; until then each
        try is one log line a month), answering with the newest version. Detail: `BackEnd/CLAUDE.md` "The installation report".

## Open items

Suggested order:

1. [ ] Close the 6 decisions above and apply them to the schema
2. [ ] The process engine, following decisions 2 and 8, in stages:
       (a) the `SchemaVersions` + `db/migrations/` setup;
       (b) `App.Sdk` v1 + `App.Processes` + the leave process canary;
       (c) schema: `TemplateWorkflowFields`, `TemplateWorkflowStepFields`,
       `WorkflowSteps.TemplateWorkflowTransitionId`, `TemplateWorkflowSteps.EndStatus`;
       `ConditionExpression` and `Priority` are removed (the `RuleKey` rename is
       cancelled: the rule key is the transition's GUID);
       (d) `ProcessCatalog` + `WorkflowEngine` + the `Processes`/`Tasks` endpoints;
       (e) frontend: "Start new process", `task.html`, the flow page;
       (f) form class generation, "Add rule" in the designer, `/dev/open-rule`.
3. [~] The decision on the template's real source: **pages are in files** (2026-09-30); the process design
       (steps, paths, fields) is still in the database — the decision on moving it between environments is open
4. [ ] The designer (Design menu); node coordinates later if needed (decision 7)
5. [x] Drag-and-drop page design (2026-09-30; the "Page design" paragraph of decision 7)
6. [x] Timer (Timer, 2026-10-07): the table structure is ready in migration 0025 (`TimerMinutes`/`TimerActionId`, `TimerProblem`,
       "Time limit" and Overdue removed; who took the action has been `Actors` since 0029 (`WorkflowStepActions.ActorId`, a single Timer actor); 2026-10-07: the screens show the timer instead of "Due"/"Overdue" —
       "⏱ Approve at …" or the reason in red, in one place, `dom.ts` → `showTimer`; the Overdue card on the home page and the Overdue filter in Process
       monitor were removed). A setting in the designer (hours + minutes) and the ⏱ card tab; the background
       runner `TimerRunner` (on every server, `Timers:IntervalSeconds`, default 60) takes the expired one through the engine
       (`IWorkflowEngine.TimerActAsync`, the Timer actor), if it can't, the reason goes to `TimerProblem`; the same task is taken once
       (`WorkflowSteps.WorkflowStepActionId` is the concurrency token).
7. [ ] Form data validation per process (`FormData` JSON, against the field definition)
8. [x] `FrontEnd/` is served from the backend on the same origin
       (`FrontendExtensions`), CORS was removed. Remaining: bringing `DESIGN.md` into the
       repo, adding the font files (`woff2`).
9. [x] The home page (`GET /api/Dashboard/{userId}`) and the read-only flow view of a running
       process (`instance.html?id=…`, `GET /api/WorkflowInstances/{id}/Flow`,
       hand-written SVG `<bpm-flow>`; the node status and the paths taken are calculated
       in the backend). Remaining: "Start new process"; the canvas layout is automatic
       for now (layer = the longest path from Start); when the designer coordinates (#4)
       arrive, they will be used.
13. [x] Authentication — written on 2026-10-27 (To do #13, migration 0050): `HeaderCurrentUser` and
        `X-User-Id` removed; who the person is comes from the access token (`ClaimsCurrentUser`), on screen `ts/session.ts`. The permission check is
        the same (`PermissionResolver`, `[RequirePage]`, `GET api/Me`, the menu by permission). The first stage of Administration was done (2026-10-04): Organization,
        Delegations, Design, Requests (an expandable group in the menu); `Delegations.IsActive` stays ("not deleted"; named `IsDeleted` since 2026-10-12, migration 0039), ending early =
        `EndDate` set to now; cancelling a request is with the admin; giving a waiting step to someone at that moment
        (migration 0019; renamed in 0022: not an assignment but a step-level delegation; a list since 0028). Permissions (2026-10-04, migration 0020): rules per process (whoever is on the list;
        the everyone/no-one choice was removed in 0023), Administration → Permissions, the Processes group in the menu and the process page. Migration 0021
        (2026-10-04): who starts = the Start step's assignment list (Everyone, excluding with "–"); seeing = participants
        + the management chain + admin; `workflow.start`, `workflow.view`, `page.*` removed, the admin pages are `admin`.
        Migration 0023: admin = the person in the Administrator position (can't be deleted, doesn't leave the chart, the last person
        can't leave); `Permissions.IsOpenByDefault` removed. Migration 0027 (2026-10-07): who holds the permission is
        the rule's assignment (`Permissions.AssignmentId`); the three permission tables were removed, an excluded row always wins.
        Migration 0028 (2026-10-07): both delegations are on a list too (person/position/department, "–" excluded).
14. [ ] Adding `[ProducesResponseType]` to the existing 15 controllers; the response DTOs of the actions without it
        don't get into Swagger, no TS type can be generated
15. [ ] What remains on the Organization screen: measuring the scale limit on the real screen (target 1000 people, `EXPERIENCE.md`); moving with the keyboard and
        touch (right now only HTML5 drag and drop with the mouse)
10. [ ] Flow canvas spike: draw the same `TemplateGraph` model with both candidates (AntV X6,
        LogicFlow); save/load, delete a connection, undo, properties panel
11. [x] Page format: per folder `page.html` + `page.css` + `page.js` + `page.config.json`
        (2026-09-30; the first version `*.page.json` was removed). Process data models (the `process` schema,
        migration 0008) and `page.command` on the same day (`page.query` was merged into commands on 2026-10-01).
12. [ ] `uv` slowness (see "Known snag")
16. [x] Language support (i18n), 2026-12-06: Administration → Company settings chooses the language (English, Turkish);
        the screens (`ts/i18n`), the server's sentences (`App.Application/Texts`), dates and numbers (`locale()`) and the
        Arvord AI app follow it. Open: the phone app's own words (Next #1 "The screens in Turkish").
17. [ ] A separate database for the customer's tables (the user's idea, 2026-10-03; "no need for now"):
        the product's DB (`dbo`) and the processes' own tables (the `process` schema) can be split into two separate
        databases. Today, being in the same DB keeps the process's writes in one transaction with the engine
        and lets FKs to product tables be created; if they are split, both must be rethought.
18. [~] Finished processes — request number, version, step values, quick search (plan approved 2026-10-03;
        analysis `_bmad-output/planning-artifacts/archive-and-search-analysis.html`):
        Stage 0 security [x] (the read rule `RequestAccess`, the runtime scaffold CRUD removed);
        Stage 1 request number [x] (migration 0011); Stages 2–3 version + step values [x] (0012, then
        by user decision 0014–0015: version = the whole design, created on Publish, a single active version
        `TemplateWorkflowVersions.IsActive` (0014's `TemplateWorkflows.ActiveVersionId` pointer was removed in 0015),
        the admin selects it, a request finishes on the version it started on; 0017: Publish was split in two — the designer does Save version, the admin
        selects; `TemplateWorkflows.Status` = OnDesign / Active / Passive; `ContentHash` and the version column on the step row removed; ordering is by
        `WorkflowSteps.CreatedAt`, `ActedAt` wasn't added); Stage 4 search [~] (migration 0013,
        `search.html`, `db/dev/search-benchmark.sql`) — full text isn't installed on the development server
        (`IsFullTextInstalled = 0`): the `CONTAINSTABLE` query and the 1 M measurement will be verified on a server with full text
        (Express with Advanced Services). Open: the home page `Dashboard/{userId}` can be called with another
        user's id (closes with sign-in #13; no names/step list, no form data);
        search doesn't cover "the current assignee of an open task" (only the initiator + those who acted + admin);
        old steps (without a version) aren't searched; KVKK "forget", attachments, a PostgreSQL provider later.
