# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## Core rules (before anything else)

Think like a computer engineer and a software architect. The priority in every decision: **SSOT**, **SOLID**, **OOP**;
the goal is the simplest solution that is the easiest to extend.

- **SSOT:** Every piece of information, rule and value lives in one place; other places derive from it or refer to it.
  No duplicate columns, duplicate calculations, duplicate constants, duplicate menus/templates. Before adding something,
  ask "does this already exist somewhere else?"
- **SOLID:** Every class/module carries a single responsibility; new behaviour can be added without changing existing
  code (open for extension); dependencies are set up through interfaces (DI); interfaces are small and purpose-specific.
- **OOP:** Data and the behaviour that works on it live together; encapsulation hides the internals. Composition is
  preferred over inheritance.
- **Simplicity:** No abstraction, layer or generalisation that isn't needed today; but the structure must be able to take
  tomorrow's feature without a rewrite. If two solutions are equally correct, pick the one with fewer parts.

## Project

A business process management (BPM) product; its customer is the developer team that installs the product in its own
company. **Enterprise product:** it is installed at companies, and users don't use their personal data in it — name,
work e-mail and user name are company data; no personal-data masking in logs or on screens (user decision 2026-10-07).
Legal protection: records are immutable, admin-only access, a retention period set by the customer. The repo holds the
database schema (`db/`), the .NET 10 API (`BackEnd/CleanWebAPI.sln` — App.Domain / App.Application / App.Persistence /
WebApp.API layers, EF Core + FluentValidation, mapping written by hand — no AutoMapper; process code lives in two
separate projects: `App.Sdk`, the dependency-free contract, and `App.Processes`, the customer's code, which sees only
`App.Sdk`) and a **framework-free** frontend (`FrontEnd/`: HTML + CSS + TypeScript, ES modules; screens are the root
`*.html` files + the `screens` table in `ts/main.ts`, e.g. home `index.html`, process flow `instance.html`, task
`task.html`, organization `organization.html`, process list `design.html`, flow designer `designer.html`, page designer
`page-designer.html`, sign-in `login.html`; ticket tracking, chat, meetings, the process monitor and Administration have
their own pages), and the mobile app (`Mobile/`, Flutter: each company's own app on the same API, built with
`release/build-mobile.*`; `Mobile/CLAUDE.md`). Don't suggest React/Tailwind/CDN/diagram libraries — the dev dependencies
are only `typescript` + `openapi-typescript` (rationale: `README.md` decision 7); the single exception is the meeting
page's `livekit-client` (a dev dependency for the types, the running copy in `FrontEnd/vendor/livekit-client/`, used
only by `meeting.html` + `ts/components/meeting-room.ts`; user decision 2026-10-15). Architecture decisions and their
rationale are in `README.md`, schema mechanisms and ready-made queries in `db/README.md` — read them before repeating
anything. At the start of a session look at the **"To do"** section of `README.md`: the work ordered with the user and
the topics that need a decision first ("To discuss") are there.

Talk to the user in Turkish. **Everything in the repo is English** (user decision 2026-10-28): code, comments, SQL
comments and messages, sample data (department and position names, `@example.com` e-mails; people's names are names and
stay), file names, Markdown documents and release notes. `db/*.sql` files are **entirely** ASCII.

The repo is under git (https://github.com/utkuberberoglu/arvord, private, `main`; renamed from `BPM` on 2026-11-02 -
the local folder and the internal names such as the `BPM` database stay). Commit/push only when the user asks. `*.bak`
backups and `FrontEnd/js/` don't go into the repo.

## Commands

Development database: `.\SQLEXPRESS` (this computer's SQL Server Express), DB name `BPM`. LocalDB isn't used (removed at the user's request —
don't install anything there).

```powershell
# Fresh install: an empty database (or none - the API makes it) and appsettings.json: Database:Engine (SqlServer or
# PostgreSql) and ConnectionStrings:Database. At start the API applies its migrations
# (BackEnd\App.Persistence\Engines\<Engine>\Migrations). While nobody is an administrator the sign-in page opens the setup
# page (setup.html): the first administrator - name, e-mail, password - is made there with the setup code the API writes
# at each start to the log and to BackEnd\WebApp.API\App_Data\setup-code.txt (owner's decision 2026-12-10: in the
# database, never in appsettings.json). Others get a link from an administrator (api/SignIns/People/{id}/Link). App_Data
# (not in git) also holds auth.key + the token keys; it is backed up apart from the database.
# Optional data, after the first start. The files are written once for both databases. sqlcmd always takes -I
# (QUOTED_IDENTIFIER ON: without it, it neither reads "Name" as a name nor writes to a table with a filtered index),
# psql ON_ERROR_STOP. The admin's e-mail must not be a sample person's.
sqlcmd -S ".\SQLEXPRESS" -d BPM -I -b -i db\sample-organization.sql         # sample organization
sqlcmd -S ".\SQLEXPRESS" -d BPM -I -b -i db\sample-large-organization.sql   # +200 people (loaded in live BPM)
sqlcmd -S ".\SQLEXPRESS" -d BPM -I -b -i db\package-inventory.sql           # inventory & trade designs (again: updates them)
# PostgreSQL 18 (development: localhost:5432, user postgres; the password comes from %APPDATA%\postgresql\pgpass.conf,
# never from a file in the repo), e.g.:
& "C:\Program Files\PostgreSQL\18\bin\psql.exe" -h localhost -U postgres -d bpm -v ON_ERROR_STOP=1 -f db/sample-organization.sql

# Upgrade an existing database: build and start the API - it applies the new migrations itself. A SQL Server database
# older than schema version 55 (made before 2026-11-02) first takes the frozen db\legacy\migrations in order; at 55 the
# API takes it over once (SqlServerTakeOver: its UNIQUE constraints become indexes, SchemaVersions goes).
Get-ChildItem db\legacy\migrations\*.sql | Sort-Object Name | ForEach-Object { sqlcmd -S ".\SQLEXPRESS" -d BPM -I -b -i $_.FullName }

# A schema change (see "When changing the schema"): the model first, then one migration per database:
powershell -ExecutionPolicy Bypass -File db\dev\add-migration.ps1 -Name TicketDueDates
# ...and a fresh install on a scratch database of each engine (EF makes the database; dropped afterwards):
dotnet ef database update --project BackEnd\App.Persistence --startup-project BackEnd\App.Persistence --context SqlServerContext --connection "Data Source=.\SQLEXPRESS;Initial Catalog=BPM_Test;Integrated Security=True;Encrypt=True;Trust Server Certificate=True"
dotnet ef database update --project BackEnd\App.Persistence --startup-project BackEnd\App.Persistence --context PostgreSqlContext --connection "Host=localhost;Database=bpm_test;Username=postgres"

# Development (SQL Server only): delete a process (template + its requests + versions) from the database; its code in
# App.Processes/<Process>/ is deleted by hand. For a name with spaces from Git Bash: Process="Process name" sqlcmd ...
sqlcmd -S ".\SQLEXPRESS" -d BPM -I -b -i db\dev\delete-process.sql -v Process="Process name"

# Live table/column check (sysdiagrams is SSMS's diagram table, not part of the schema)
sqlcmd -S ".\SQLEXPRESS" -d BPM -Q "SELECT name FROM sys.tables WHERE name <> 'sysdiagrams' ORDER BY name" -W
```

`sample-organization.sql` and `sample-large-organization.sql` run once: a second run trips a unique key
(`UQ_Departments_ActiveName`) and the transaction is rolled back. `package-inventory.sql` runs any number of times: each
row by its fixed Id is added when missing and given the package's values when there; what is the installation's (a
process's name, menu group and state, who does a step, rows added in Design) stays; what the package dropped is listed in
its own section and goes as the designer removes it. On a database that already had the package the run is followed by an
API restart and Save version → "Save and use for new requests" for each changed process (the file's header has the
steps). They are plain rows in the SQL both databases run: names in double quotes, yes/no as `'0'` / `'1'`, fixed GUIDs, no
T-SQL or psql variables (who else may start the package's processes is one line at the end of `package-inventory.sql`).

The database lives in one place: `BackEnd/WebApp.API/appsettings.json` → `Database:Engine` (which product: `SqlServer`
or `PostgreSql`, the customer's choice, user decision 2026-11-02) and `ConnectionStrings:Database`. Backslashes are
escaped inside JSON (`\\`); a PostgreSQL one is `Host=localhost;Port=5432;Database=bpm;Username=postgres` (its password
from `pgpass.conf`):

```
Data Source=.\\SQLEXPRESS;Initial Catalog=BPM;Integrated Security=True;Connect Timeout=30;Encrypt=True;Trust Server Certificate=True;Application Intent=ReadWrite;Multi Subnet Failover=False
```

`App.Persistence/Extensions/RepositoryExtensions.AddRepositories` reads them (without `Engine` it is SqlServer, and
the older key `ConnectionStrings:SqlServer` is still read, so settings from before keep working) and hands them to the
engine (`App.Persistence/Engines/`: one class per database, everything that differs between them);
`AppDbContext` has no embedded connection string (`OnConfiguring` isn't overridden). One file is enough to change the DB.

```powershell
# The meetings' media server (LiveKit 1.13.10, SHA-256 checked) goes under BackEnd\WebApp.API\livekit\; once (not in git,
# package.ps1 calls it itself). The API starts it itself; to keep a temporary API from starting it: $env:Meetings__Run = "false"
powershell -ExecutionPolicy Bypass -File release\download-livekit.ps1

# Run the API (Swagger: https://localhost:7288/swagger). The profile is required: the default
# first profile "http" only opens 5264, and 7288 (the frontend) is never listened on.
dotnet run --project BackEnd\WebApp.API --launch-profile https

# The assistant's model runs on a computer connected to the server (Administration -> Assistant: the app and a code). Build
# the Windows app (AssistantPC -> FrontEnd\downloads\ArvordAI.exe, once), then try it here without installing anything:
# "FrontEnd\downloads\ArvordAI.exe --dev" (the work in its window, as you; it downloads Ollama, about 1.6 GB, and the model).
powershell -ExecutionPolicy Bypass -File release\build-assistant-app.ps1

# Frontend: compile ts/ -> js/ (no bundler; dependencies: see "Project" above)
cd FrontEnd; npm install; npm run build      # or npm run watch
npm start        # opens https://localhost:7288/ in the browser + tsc --watch (Windows 'start' command)
npm run types    # while the API is running: generates ts/api/schema.d.ts (DTO types) from Swagger

# Mobile check (inside Mobile\; Flutter is not on PATH)
C:\flutter\bin\flutter.bat analyze

# Claude's build check: to a temporary output, never into bin\Debug (Visual Studio's; see "Once approved" below), and
# the folder deleted afterwards. One project (-o is meant for a project; on a .sln it gives NETSDK1194): WebApp.API
# brings App.Application, App.Persistence, App.Processes and what they reference.
dotnet build BackEnd\WebApp.API -o $env:TEMP\arvord-build --disable-build-servers -nodeReuse:false

# If dotnet build takes more than 5 minutes, old MSBuild/dotnet build servers are hanging. The user's recovery: the first
# line also stops Visual Studio's build processes, so Claude stops only the ones it started.
Get-Process dotnet,MSBuild,VBCSCompiler | Stop-Process -Force; dotnet build-server shutdown
dotnet build BackEnd\CleanWebAPI.sln --disable-build-servers
```

The frontend is served from the **same origin** as the API: `appsettings.Development.json` →
`Frontend:Path = ../../FrontEnd`; `FrontendExtensions.UseFrontend()` serves that folder statically (`/ts`,
`/node_modules`, `package*.json`, `tsconfig.json`, `CLAUDE.md` return 404). The server has **one address** (user decision
2026-11-05, README "Addresses"): the server's side is `appsettings.json` → `Server:Address` (here
`appsettings.Development.json`: `https://localhost:7288`), the pages call the server they came from (no address), and the
phone app's one place is its own `Mobile/assets/settings.json` → `serverUrl` (every build reads it; the scripts don't
touch it). App: `https://localhost:7288/`
(https profile; `http://localhost:5264` redirects there, only `/swagger` stays on http, which is why `npm run types`
works).

**Ask before anything long (user rule, 2026-10-29):** before every command that can take more than a few seconds —
`dotnet build`, a temporary API (type generation included), a fresh install on a scratch database (`BPM_Test` /
`bpm_test`), an APK build or the emulator, `flutter pub get` — say what it is and roughly how long, and wait for a yes.
Looking at our own pages on localhost in Chrome needs no question (user, 2026-10-29 and again 2026-11-15), but it is
used sparingly (user, 2026-12-10: "test from the code, no need to open the pages one by one", and the same day "don't
open the browser so much": every call makes the user allow it): verify from the code (reading it, the callers and users,
`tsc`, the tests); Chrome only when the user asks for it; if the tab isn't signed in, the user signs in there once. Seconds-long checks
(`npx tsc -p .`, `flutter analyze`) are free; one compile check after writing code is enough. No wait/poll loops
(sleep, netstat, repeated curl); when the user says the API was restarted, take it as done.

**Once approved, Claude may build and restart the API (user permission, 2026-10-01), but leaves no processes running** — leftover
hanging MSBuild processes and API processes locking the port dragged things out badly. Build to a temporary output:
`dotnet build <project> -o <temp> --disable-build-servers -nodeReuse:false`, then delete the folder and check that no
`dotnet`/`MSBuild`/`VBCSCompiler` leftovers remain (don't touch Visual Studio's own processes). Before restarting the API,
check whose instance is running; start your own in the background with `--launch-profile https` and **close it as soon as
the test is done**: the user runs the API from Visual Studio, a running API locks the `bin\Debug` DLLs and VS can't build
("Unable to copy file"). The user keeps `npm run watch` open; Claude uses a one-off `npx tsc -p .`. Frontend changes show
up immediately thanks to watch + static serving. When the backend (`.cs`) changes, the API is restarted, then the types are
refreshed with `npm run types` (an HTTP request only). Process code is the exception: in Development the API compiles
`App.Processes` itself on save (`appsettings.Development.json` → `ProcessCode:Path`, `LiveProcessCode`; `BackEnd/CLAUDE.md`),
no restart. `tsconfig` has `noEmitOnError` on: until the types are refreshed, watch emits no files and the old `js/`
keeps being served.

**Updates (README decision 9):** every path belongs either to the product or to the customer; the list is
`release/product-paths.txt`. Product code doesn't write to the customer's paths (`BackEnd/App.Processes/**`,
`WebApp.API/appsettings.json`); the process project's build rules are in `BackEnd/Processes.targets` (the customer's
csproj only imports it). Package: `release/package.ps1 -Version x` (`-Setup` for a first install; it also brings the
skeleton, basic settings and samples listed in `release/setup-paths.txt`), the customer runs
`update.ps1 -Target <folder>`. `App.Sdk` is protected by `PublicApiAnalyzers`: a new public member doesn't compile until
it is written to `PublicAPI.Unshipped.txt` (the IDE fix writes it), removing/changing an existing one never compiles; on
release Unshipped → Shipped. Our own IIS server (test.arvord.com) gets a bundle, not a package:
`release/publish-server.ps1` → `release/out/server/` (Release publish + compiled pages + LiveKit; never `appsettings*.json`
or `App_Data`), then `deploy.ps1` from the bundle on the server (its header lists the switches).

**Tests (user decision 2026-11-03, README decision 12; what is still open: README "To do" #24):**

```powershell
powershell -ExecutionPolicy Bypass -File release\test.ps1                              # everything, both engines
powershell -ExecutionPolicy Bypass -File release\test.ps1 -Engines PostgreSql          # one engine
powershell -ExecutionPolicy Bypass -File release\test.ps1 -Area Chat                   # Features/Chat/ + Rules/
powershell -ExecutionPolicy Bypass -File release\test.ps1 -Area FrontEnd               # only FrontEnd/tests/*.test.mjs
powershell -ExecutionPolicy Bypass -File release\test.ps1 -Filter "*.SignInTests.*"    # one class or one test
```

`-Filter` picks tests by their full name, `*` at the start and/or end (with `-Area FrontEnd` by the web test's title);
the web tests run on Node's built-in runner over the compiled `js/`, and a run without `-Area` includes them. The script
builds `BackEnd/App.Tests` outside the repo and runs it: `Rules/` (the rule classes, no database), `Code/` (the tests'
own process code on `App.Sdk`, apart from the customer's `App.Processes`; `CodedDesigns` makes its designs once per test
API) and `Features/<Area>/` (the real API in the test's process via `BackEnd/App.Testing` →
`ApiHost`, on a scratch database `arvord_test_*` of each engine, dropped at the end; servers from `appsettings.json` →
`Tests:SqlServer` / `Tests:PostgreSql`, else the product's own server). `Features/Memory/` (user request 2026-11-05: no
RAM bloat) measures the process - the heap after a full collection, the large object heap through the runtime's GC
events (`App.Testing/LargeAllocations`) - and runs alone, after the others. Report: `release/out/tests/<time>.html`.
Tests are written **from the documented rules, not from the code**; a failing one is a product bug until shown
otherwise - report it to the user, don't loosen the test or fix the product without asking. No linter. Verification
beyond the tests: for endpoints Swagger / `WebApp.API/WebApp.API.http`, for screens a manual check with sample data
(`sample-organization.sql`); for a plan `/test-plan`, for a rule check `/review <path>` (both in `.claude/commands/`).

## Code map

Details are in the subfolders' `CLAUDE.md` files; Claude Code loads them only when a file in that folder is read. Before
touching a feature, read its section there — screen work usually needs the feature record in `BackEnd/CLAUDE.md` too.

- `BackEnd/CLAUDE.md` — **Backend structure** (enums, the process code standard and live compilation, timers, DI
  registrations, pitfalls, two-database compatibility, `ServiceResult`, audit log); **Process data and product tables
  (SDK)** (SDK, shared data modules, row buttons, the inventory and trade package); **Architecture (detail)** (versions,
  search, action takers, scheduled starts, the business calendar, sub-processes and the process family, a step's life
  cycle, path conditions, assignments, step delegation and watchers, permissions, reports, background processes, files,
  menu groups, the request read rule, ticket tracking (templates, project kinds, detailed permissions, rich text, details,
  moving, saved filters) and its notifications, chat, meetings and their hosts, sign-in, profile and pictures, the
  assistant and its computers, the installation report).
- `FrontEnd/CLAUDE.md` — folder structure, sidebar, backend access, one request per screen, the pages' tests, DTO types,
  adding a screen and side panels, `<bpm-flow>`, Administration (incl. Business calendar, Assistant, Files), the Organization
  screen, the page designer and Data panel, the work tracking screens and rich text, alerts and the notifications panel,
  identity (sign-in, the user menu), a process's page and "View flow", home, pages inside the mobile app, tokens,
  dependencies.
- `AssistantPC/` — the **Arvord AI** Windows app (WinForms, one self-contained file): runs the assistant's model (Ollama) on a
  customer's PC and connects it out to their server; its conversation with the server is the API's `AssistantMessages.cs`
  (linked). Not in `CleanWebAPI.sln`; built by `release/build-assistant-app.ps1`. The backend's side: `BackEnd/CLAUDE.md` →
  "The assistant's computers".
- `Mobile/CLAUDE.md` — the mobile app (Flutter): the company folder and the build scripts, the services container, the API
  client and generated models, session, live connection, push (iPhone straight to Apple + the notification extension,
  Android through FCM), navigation, the web bridge, the shared widgets and the rules for screens.
- `README.md`: architecture decisions (1–12) and "To do"; `db/README.md`: schema mechanisms and ready-made queries.
- `docs/processes/`: the guide for the customer's developers and their AI tools on building a process (designers + process
  code, written from `App.Sdk` and the generated code; a product path); its entry point for AI tools is
  `BackEnd/App.Processes/AGENTS.md` (+ a `CLAUDE.md` that imports it; the customer's, first install only).
- `Website/`: the public site (arvord.com, on our own server's IIS): one static page `index.html` + `img/` (licences in
  `img/CREDITS.md`). It reads the product's fonts and tab icon from `FrontEnd/` (no copies); `Website/publish.ps1`
  builds `Website/dist/` (not in git) with them and `web.config` (IIS settings), and `-Target <folder>` copies it into
  the IIS site. Not in the customer's package (`release/product-paths.txt` lists only product paths). Its design records
  are in `_bmad-output/planning-artifacts/ux-designs/ux-BPM-2026-11-02-website/`.
- `.github/README.md`: the repository's front page on GitHub (GitHub shows it before the root `README.md`, which stays
  these notes). Its words follow the site, its prices the sales plan. The pictures in `.github/readme/` are made from
  `src/*.svg` and the site's tour by `python .github/readme/make.py [--tour]` (fonts and photos are put inside them from
  `FrontEnd/fonts/` and `Website/img/`); `--share` also makes the site's share picture `Website/img/share.jpg` from
  `src/site/share.svg` (bump `?v=` in its `og:image` when it changes); not in the customer's package. **No other company's
  logo, maker's name, print or sign in any picture** (user, 2026-11-03): a photo is checked closely before use
  (`Website/img/CREDITS.md`).
- `_bmad-output/planning-artifacts/`: design records (`ux-designs/`) and research. "Sally" in the decisions is the BMAD UX
  designer agent (`.claude/skills/bmad-*`; their entry point is `docs/README.md`).

Big picture (details in `BackEnd/CLAUDE.md` → Architecture):

- **Layers:** `App.Domain` (entities, enums), `App.Application` (services, rules), `App.Persistence` (EF Core,
  repositories), `WebApp.API` (controllers, filters, background jobs); process code is in `App.Processes` and sees only
  the `App.Sdk` contract.
- There are two kinds of services: scaffold CRUD services per table (`App.Application/Features/<Table>/` — `Create/`,
  `Update/`, `DTO/`, `<Entity>Mapping.cs` — hand-written mapping, AutoMapper was removed on 2026-10-30: its license
  became paid and its old versions have a known vulnerability) and **per-screen** services (e.g. `Dashboard`,
  `InstanceFlow`, `Organization`, `ProcessStart`, `Tasks`, `ProcessMonitor`, `Search`, `Chat`, `Projects`, `Auth`). The
  logic screens use is of the second kind; a new screen needs a new screen service. Single-place rule classes:
  `Assignments/AssigneeResolver` (who: does, starts, watches, is authorized), `Access/PermissionResolver` (permissions),
  `Organization/OrgChart` (placement), `Engine/WorkflowEngine` (advancing a process; one `SaveChanges`),
  `Engine/WorkflowVocabulary.cs` (no class of that name: `WorkflowStepTypes` — the step types and the definition of an
  "open task", `IsOpenTask` / `OpenTask` —, `FieldDataTypes`, `FieldModes`, `SubProcessWait`),
  `Processes/ProcessCatalog` (process code).
- **Design / runtime:** `Template*` tables are the design, `Workflow*` tables the runs; a design is versioned, a run
  finishes with the version it started on (`IDesignVersions`).
- **A step:** a person takes an action → one row in `WorkflowStepActions` → every matching transition opens a new task
  (parallel branch, no join; a transition may lead back to the step it leaves, which opens again); an action with no
  transition, or none matching, ends its branch; there is no end step, when no open task remains the process is Completed
  (`Engine/WorkflowEngine`, one `SaveChanges`). Step types are only Start and Task (the Condition step went 2026-12-01).
- **Who and permissions:** every "who" list is `Assignments` + `Assignees`; an assignment isn't stored at runtime,
  `AssigneeResolver` resolves it on every query (delegation included). No roles: a permission = a `Permissions` rule
  (`admin`, `workflow.design`, `project.*` in ticket tracking), resolved by `PermissionResolver`; admin = the person in
  the Administrator position; denial always wins. Who starts = the Start step's list; who sees = participants + the
  management chain + admin (`RequestAccess`).
- **Sign-in (user decision 2026-10-27):** e-mail + password, our own code (`Features/Auth`); every endpoint needs a
  signed-in person unless `[AllowAnonymous]`; who is calling is `ICurrentUser` (`ClaimsCurrentUser`, from the access token).

## UI language and words

- **Words (user decision 2026-10-04):** a started run is also a **process** (a hiring process is not a request) — the UI
  never says "request": "Process No.", "Cancel process", "new processes start on v2", **Process monitor** in the menu; the
  person who started it is the **Initiator** / "Started by" (not "Requester"). Definition and run are told apart like
  this: the definition is designed and versioned in Design, a run has a number and a status. The code/DB names
  (`WorkflowInstances`, `RequestNumber`, `api/Requests/{no}`) didn't change. The process id component is
  `ts/components/process-id.ts` → `<bpm-process-id>` (a single control `.process-group` with "View flow" in the header).
- **The UI language is English (decision 2026-09-28).** Code, comments and identifiers, and every text the user sees
  (HTML content, labels, empty-state texts, warnings) are English. Messages the backend returns to be shown to the user are
  visible text too → English (FluentValidation `WithMessage`, service `Fail(...)`); `errorText()` shows a 4xx message as
  is. **The screens can be shown in another language (i18n, 2026-12-06; owner: an administrator chooses it in
  Administration → Company settings, everybody uses it; Turkish first, more languages later; every language its own file,
  English too - owner, "easier for the developers after us"):** a visible text is a key, `t("home.startProcess")` /
  `data-i18n="home.title"`, whose words are in `FrontEnd/ts/i18n/en.ts` and in every other language's file (`tr.ts`)
  (`FrontEnd/CLAUDE.md` "Language"); a language is its file and its line in `App.Domain/Entities/CompanySetting.cs` →
  `Languages`. A new visible text gets its key in `en.ts` and its words in every language's file at once - the compiler
  refuses a key that is missing, misspelt or extra, and the web test `tests/i18n.test.mjs` checks the keys pages and data
  name. **The server's sentences** follow the same language (2026-12-06): a refusal or message for a person is
  `Text.Of("<area>.<name>", new { place })` (`App.Application/Texts/Text.cs`; English and Turkish in `Texts/En/*.cs`,
  `Texts/Tr/*.cs`, one file per area; the API sets `Text.Language` per request from the company's; `Rules/TextTests` checks
  the keys); a validator's `.WithMessage(_ => Text.Of(...))`. Never translated: what is written into files or code (the
  designers' generated C#, its `NotSaved("... must be filled.")`), logs, exceptions process code reads. A background job sets
  the language itself, names the server makes (a start step, Save, Edit) are made in it, and the Arvord AI app has its own
  words (`AssistantPC/Texts.cs`) in the language the server tells it (`BackEnd/CLAUDE.md` "The server's sentences"). The
  phone app's own words are not translated yet. Only the chat with the
  user is Turkish; the documents and the sample data are English too (see "Project").

## When changing the schema

The schema's single source is the EF model (user decision 2026-11-02): `BackEnd/App.Persistence/AppDbContext.cs` (the
relationships) and `AppDbContextSchema.cs` (every length, precision, named default, check, index and filter). Each
database's migrations are generated from it; the API applies them at start. A schema change updates these places at once;
if one is missed, the code, the customer's database and the live DB drift apart (stability, README decision 8):

1. The entity (`App.Domain/Entities`) and its configuration. The SQL in a check, a filter or a default is written once
   through the engine (`e`): `e.Sql("[Kind] IN ('A', 'B')")`, `e.Sql("[IsDeleted] = {false}")`, `e.UtcNow`, `e.NewId`,
   `.HasDefault(sql, "DF_...")`; an index by its name, `t.HasIndex(x => x.Code, "UQ_...")`.
2. **The migrations:** `db\dev\add-migration.ps1 -Name <Name>` - one per database (`Engines/<Engine>/Migrations`), from
   the same model; then read them. SQL by hand goes in only for what the model cannot say (a trigger, a row the database
   starts with, a key over two columns), written for each database. **Never an ad-hoc `ALTER` on a database**, and never
   an edit to an applied migration: a fix is a new migration.
3. The model and the migrations agree (`dotnet ef migrations has-pending-model-changes`; the script checks it); the API
   refuses to start otherwise.
4. Sample data (`db/sample-*.sql`, `db/package-inventory.sql`) - uses the changed columns/tables, in the SQL both
   databases run.
5. `db/README.md` - mechanism descriptions and sample queries.
6. `README.md` - closed decisions/open items drop off; if it isn't updated, the next session reads a stale list.
7. Live `BPM` - **restart the API: it applies the migration.** Don't drop and recreate: the user keeps a diagram in SSMS;
   DROP DATABASE deletes the diagram too. Then a fresh install on a scratch database of each engine (Commands).
8. **If it touches customer data** (design, organization, records): a `Customer data impact:` line in the migration's
   comment; the behaviour is preserved and goes into the release note (`release/notes/<version>.md`, README decision 9).

**After every schema change, draw it for the user in the chat (user rule, 2026-09-30):** not into a file — a text (ASCII)
diagram inside the answer. The affected tables as boxes, with column name + SQL type + NULL-ness; markers `[+]` added,
`[-]` removed, `[~]` changed (type / CHECK / default); FK arrows between tables. Below it the changed CHECK values and the
C# entity / DTO counterparts (property name → column) in a short table. If data was moved, one line on what happened.

The schema before the model was the source (schema version 55, 2026-11-02) is frozen in `db/legacy/` (`schema.sql`, still
the best description of each table and column in its comments, and the 55 migrations for an older SQL Server database).

The schema's writing rules (follow them when adding tables/columns):

- Constraint and index names start with `PK_` / `FK_` / `DF_` / `CK_` / `UQ_` / `IX_`; long table names are
  abbreviated: `DF_TplWfSteps_Id`, `IX_TplWfTransitions_FromStep`, `FK_WfStepActions_User`.
- Every default is named (`.HasDefault(sql, "DF_...")`; SQL Server keeps the name, PostgreSQL's defaults have none). A
  default is for SQL written by hand: EF still writes every value itself and makes the ids in the application
  (`KeepRuntimeBehaviour`).
- Times are UTC, without a time zone: `.HasPrecision(0)` + `e.UtcNow` (SQL Server `DATETIME2(0)`, PostgreSQL
  `timestamp(0) without time zone`); `.HasPrecision(3)` only where rows are ordered by the time and two can share a second
  (`AuditLogs`, `WorkflowSteps`, `SignInEvents`; `db/README.md`).
- Enum-like columns are text + a check (neither a lookup table nor INT): `StepType`, `AssigneeType`, `Status` -
  `.HasMaxLength(n)` and `e.Sql("[Status] IN (...)")`. Adding a value changes the check in the model; the migration
  drops and makes it again.
- Text compares without regard to case on both databases (SQL Server's default collation, PostgreSQL's `ci`);
  `e.CaseSensitiveCollation` where case must count (the chat's emoji).
- Uniqueness that must free the name of a deleted row: a filtered unique index,
  `t.HasIndex(x => x.Name, "UQ_<Table>_ActiveName").IsUnique().HasFilter(e.Sql("[IsDeleted] = {false}"))`; an unfiltered
  unique index says `.HasFilter(null)` (EF would add `IS NOT NULL` on SQL Server). A unique index counts empty values as
  equal on both databases (the PostgreSQL engine makes it `NULLS NOT DISTINCT`, 2026-11-06); several empty values need a
  filter `[X] IS NOT NULL`.
- Names stay within 63 characters (PostgreSQL); circular keys (Departments ↔ Users) are relationships like any other -
  the migration orders them.
- **The soft-delete column is `IsDeleted` in every table** (user decision 2026-10-12, migration 0039 + module migration
  0011; `BIT NOT NULL`, default 0, 1 = deleted). The name `IsActive` isn't used for deletion (it got confused with the
  process status Active / Passive); the only `IsActive` column stays in `TemplateWorkflowVersions` and means the selected
  version, not deletion. The entity property is `Isdeleted`, in DTOs `IsDeleted`; in SDK tables `IsDeleted` (1.16) + the
  old `IsActive` (kept, computed from `IsDeleted` via `ProductTables.SoftDeleted`). If a new table needs deletion, same
  name and direction; code asking whether a row isn't deleted writes `!x.Isdeleted`.
- **A row's own timestamps** (user decision 2026-10-12, migration 0040 + module migration 0012): every table whose rows
  change — or **can** change — in place has `UpdatedAt DATETIME2(0) NULL` (NULL = never changed; "think as if there were
  no logs" — the audit log doesn't replace it); a table whose creation time can't be read from anywhere else has
  `CreatedAt`. A table written once and never changed gets no `UpdatedAt`. **Never filled by hand:** in the core
  `TimestampInterceptor` (a changed entity's `Updatedat`, the `Createdat` of a new row that didn't set it), in process
  tables the `ProcessDataStore` data set (if the model has a property named `CreatedAt` / `UpdatedAt`; SDK 1.16). When
  adding a new table: if its rows can be updated, `UpdatedAt` + `Updatedat` in the entity (the loop at the end of
  `AppDbContext` gives the column name). List in `db/README.md`.

## The user's naming and simplicity preferences

- Design tables start with the `Template` **prefix** (`TemplateWorkflowSteps`); the point is that they sit together in
  SSMS's alphabetical list. Names like "Definitions", "Task", "TaskHistory" were rejected; the "industry standard"
  argument doesn't convince the user — start from their terminology.
- **The name tells ownership (2026-10-13):** the owner comes first — `Projects` → `ProjectTickets` →
  `ProjectTicketComments` (like `TemplateWorkflows` → `TemplateWorkflowSteps`). `TicketProjects` was rejected because it
  reads as "the ticket's projects".
- All Ids are `UNIQUEIDENTIFIER` (default `NEWSEQUENTIALID()`); INT Ids are forbidden.
- The user removes columns they find unnecessary and doesn't want them suggested again: template versions (came back on
  2026-10-03 at the user's request as `TemplateWorkflowVersions`: Publish = version, one active), `AssignedUserId`,
  `Old/NewAssignedUserId`, `ActedByUserId`/`ActedAt`, `GrantedByUserId`, `Description`, `Users.DepartmentId` (the
  department is derived from the position), `TemplateWorkflows.CreatedByUserId`, `ApprovalRule`, `WorkflowSteps.Status`
  (waiting = `WorkflowStepActionId IS NULL`). Before adding a column, first ask "is this information already somewhere
  else?" (SSOT).
- The name of the "who" lists is `Assignments` (Audience, PeopleLists, Principal were rejected).

## Rejected — don't suggest again

Tried or discussed, and the user didn't want it (names: the section above; libraries: "Project"):

- Building ticket tracking on top of the process engine: the user saw both and chose a separate flow (2026-10-13).
- Process- or step-scoped dated delegation.
- Keeping the page layout in JSON; a page is `page.html`.
- Putting a row button's colour in code (`[RowAction] Color` was tried and reverted, 2026-10-09); the colour is in the
  page's CSS.
- A separate "Processes" page under Administration (it was the same as the Design list) and an in-page tab bar (the same
  navigation would be in two places; the menu is the only way) (2026-10-04).
- A corner lightning bolt or a top-edge pill as the step card's code button (Sally, 2026-10-04).
- A full-height handle strip for collapsing a side panel (Sally, 2026-10-04).
- Drawing a conditional path's line dashed.
- A tab row as the step picker in the page designer (2026-10-02).
- Group headers in the Organization lists (coloured rows were preferred); a connector line entering a child from the side
  in the chart.
- Replacing the chat sidebar's whole-company People list with a "Your team" section (2026-10-28): the list stays.
- Rewriting the backend in Rust or another language (README decision 10, 2026-11-01): the customer's process code is C#; a
  measured bottleneck becomes a separate component, not a rewrite.
