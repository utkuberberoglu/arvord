# FrontEnd/CLAUDE.md

Continuation of the root `CLAUDE.md`; Claude Code loads this only when a file under `FrontEnd/` is read. The UI language
and words are in the root; a screen's backend and the feature records (versions, assignments, permissions,
sub-processes, ticket tracking, chat, meetings) are in `BackEnd/CLAUDE.md`.

## FrontEnd rules

- **Flat structure, no silly folder nesting:** `index.html` (and later one html per page) at the root; `css/`, `ts/`
  (source), `js/` (tsc output, never edited by hand). Only three folders under `ts/`: `api/` (backend access), `screens/`
  (one file per page), `components/` (Web Components). A new folder is opened only when there is a file to put in it
  (`fonts/`, `icons/` and the like).
- **The sidebar is fixed full height (user decision 2026-10-08):** `layout.css` → `.sidebar`
  `position: sticky; height: 100vh`, `.shell`'s first row `minmax(100vh, auto)`; dialog containers that are direct
  children of `body.shell` (e.g. `<bpm-process-settings>`) stay in their own empty row and don't shorten the menu (there
  used to be empty space at the bottom when the Design list was short). On mobile (≤768 px) the menu is the top row: its items scroll sideways inside `.nav`, which ends before the user menu (the row itself is no scroll box, 2026-10-31).
- **Every screen works on a phone (owner's design rule, 2026-12-24):** a new screen, or a change to one, is done when it works at
  360px as well as on a computer, without being asked. The page itself never scrolls sideways (a wide table or drawing scrolls
  in its own box); side by side becomes one column; what is pressed is at least 40px high on a touch screen; nothing is
  only a hover. The widths in use: 768px the menu becomes the top row, 720px a process page's grid becomes one column, 1024px a
  screen's second column goes - take one of these before adding another. The rule for processes' pages, for the customer's
  developers and their AI tools: `docs/processes/pages.md` "Every page works on a phone".
- **Backend access from a single layer:** screens don't call `fetch`; they use the `ts/api/<resource>.ts` functions
  through `ts/api/http.ts` (the single transport, unwraps the `ServiceResult` envelope, shares an identical GET while it is
  in flight). **The API's address (user decision 2026-11-05):** none in the web - the API serves the pages, so they call the
  server they came from; the server's one address is its `appsettings.json` → `Server:Address` (root README "Addresses";
  2026-11-03's `FrontEnd/settings.json` → `apiAddress` is gone). When that address is missing or is not where the page is
  open, `ts/address-notice.ts` shows a strip with what to fill in (from `GET api/Info`) - on the sign-in page and, through
  `main.ts`, to administrators. **Every path the server gives** (a file's or picture's link, a
  page's `page.css` / `page.js`, a custom component, the live connection's and a meeting's socket) goes through
  `http.ts` → `apiUrl(path)`; never put such a path into `src`, `href` or `import()` as it came.
- **One request per screen (SSOT):** the numbers, flags and lists a screen shows are computed in the backend and come from
  a single endpoint (like `Dashboard/{userId}`). The frontend doesn't fetch lists and count them, doesn't derive delays or
  status, doesn't resolve assignments.
- **While a page is drawn (2026-12-10, user: one for every page, SSOT):** a turning ring in the middle of the window from the
  page's first moment (`components.css` → `body:not(.is-drawn)::after`, the compiling strip's `.spinner` ring, larger:
  `--spinner-page`) until `main.ts` → `boot` marks `<body>` `is-drawn` - the screen's `render…()` finished, or failed. A screen
  adds nothing; what it waits for in `render…()` is what the ring stands for, so a wait on the person (the meeting's camera
  permission) is not waited for there.
- **Tests of the pages' own rules (2026-11-03):** `FrontEnd/tests/*.test.mjs`, Node's built-in runner on the compiled `js/`
  (no package; `tests/setup.mjs` gives the modules a `window` and a `location`), run by `release/test.ps1` (`-Area FrontEnd`
  alone); `/tests` is not served. Only pure modules (`page-style.ts`, `dom.ts`'s wording); a module must not reach for the
  browser while it loads.
- **DTO types aren't written by hand:** `npm run types` generates `ts/api/schema.d.ts` from Swagger; `ts/api/types.ts`
  picks from there. For this to work, every new controller action must declare
  `[ProducesResponseType(typeof(ServiceResult<T>), 200)]` — otherwise the response DTO doesn't get into Swagger and no type
  is generated.
- **Adding a screen:** `<name>.html` at the root (`<body data-screen="<name>">`, the same skeleton — two
  `<link rel="icon">` lines in `<head>` (`favicon.ico?v=2` + `favicon.svg?v=2`; the tab icon is `FrontEnd/favicon.svg`,
  the `.ico` was generated from the same drawing; bump `?v=` when the icon changes: a navy square, a right-angled flow
  line, an orange end point; the colours are copied from the tokens by hand because an image can't read CSS variables),
  menu `<bpm-sidebar class="sidebar" active="<menu key>">`), `render<Name>()` in `ts/screens/<name>.ts`, and a
  registration in the `screens` table in `ts/main.ts` — a loader, `async () => (await import("./screens/<name>.js")).render<Name>`:
  a page loads only its own screen's code (performance review, 2026-10-29), asked for at once while the session starts. Menu items live only in the `ITEMS` list in
  `ts/components/app-sidebar.ts`; menu markup isn't repeated in HTML. Switching between the two views of a process (flow
  `designer.html`, pages `page-designer.html`) is only via `ts/components/design-tabs.ts` →
  `<bpm-design-tabs active step>` (in the same place in both toolbars; Pages always opens on All steps — user decision
  2026-10-03 —, `step` only brings the step being edited on the page selected into the flow). The two designers' side
  panels (page: Add / Fields / Tables - and the Commands when there are any - on the left, its fold button "Hide Add · Fields
  · Tables" since 2026-12-01, Form data having moved to Open file ▾; Settings on the right; flow: help/Problems/the
  selected item on the right)
  sit inside `ts/components/side-panel.ts` → `<bpm-side-panel side label>`: they collapse in place with a navy round
  arrow button (28 px, white ring, cobalt on hover) that sits at the very top, over the inward-facing edge line (Sally,
  2026-10-04; when collapsed only the edge line and the same button remain, and the arrow flips), the page opens expanded
  every time (user request 2026-10-04); the panel's content is the component's children, and screens fill it as before;
  the grid column is `auto`. A screen gets its data from a single endpoint; the shared DOM helpers (`element`,
  `textElement`, `cell`, `cloneRow`, `formatDate`, `showError`, `openRowLink` — clicking anywhere on a row opens its link)
  are in `ts/dom.ts` and aren't duplicated. A click anywhere on a date or time box opens its calendar (Chrome opens it
  only from the icon): one listener for every page, `dom.ts` → `openPickersOnClick` (started by `main.ts`; user decision
  2026-11-15) - a screen adds nothing. Row templates are in HTML with `<template>` + `data-cell`; text isn't printed
  with `innerHTML` (`textContent`).
- **`<bpm-flow>`:** draws the flow graph with library-free SVG; it only lays out and draws, and makes no status
  decisions. A step = a status-toned card + a badge; actions (Approve/Reject) aren't labels on the arrow but rows inside
  the card, and the arrow leaves from that row's port on the right edge (no overlap). Start is a normal card too; there is
  no end step (an action without a path ends its branch; in the design its tab's dot is filled). Arrows are right-angled
  and don't overlap: each arrow gets its own entry point on the target, its own channel in each gap, and its own lane
  under the cards if it skips columns (`routeAll`); a path's first turn comes after its port's "If" button
  (`IF_CLEAR`, 2026-12-01, owner: the vertical stretches ran through the buttons of the ports above and below). **A path back to its own step** (2026-12-01; the step opens again)
  is a loop over its card, in the same line, arrow, "If" and selection as every path: out of its port, up the gap after
  the column, across just above the card (half the gap between cards), down the gap before it and into the card's left
  side, entering it highest; several on one card nest. In design mode (`mode="design"`) actions are tabs sticking out of the
  card's right side; a left click selects (right panel: step / action / path), a right click opens a menu; dragging an
  action tab onto a card - its own too, but not the tab itself - makes a new path (`port-drop`), dragging a path's end
  handle onto a card - the one it leaves too - moves the path (`path-drop` → `PUT Design/Paths/{id}`; the GUID and the C#
  condition stay with the path, a path the processes use can't be moved); an action's menu and panel offer "Back to this
  step (again)" with the other steps. The renderer only emits events; `designer.ts` gives them meaning. `mode="pick"`: drawn like design, but only
  a click on a card (`step-select`) is announced — no path selection, dragging or menu (the page designer's step picker).
  A path with a C# condition has an "if" pill at its start (Sally, 2026-09-30; a lightning bolt was rejected because it
  gets confused with "automatic path"): solid cobalt = a compiled condition, hollow = the file is written but not
  compiled; the path's line stays solid; shown on the flow page too, and always shown on every path in the designer; since
  2026-10-04 it isn't a pill but the same button as the step's code row (a single style `.code-button`: solid =
  running, dashed = written/not compiled, grey = none), a click selects the path and, after the confirmation dialog,
  writes/opens the condition; the button on the path is semi-transparent (`path-code` event; `--flow-condition`). **Since
  2026-12-02 it says only "If"** (no ⚡, `IF_W` 28; hover "Only decides whether this path is followed." + the state): the
  owner opened Accept's If to set IsAccepted, taking it for Accept's code. **An action's own code is on its tab** (owner's
  decision 2026-12-02, Sally: a bolt-only `.code-button.is-action` pill, `ACT_W` × `ACT_H` 24 × 16, inside the tab at its right
  end before the dot - inside the tab it is the action's, the If outside on the line is the path's; `TAB_W` 144 so the
  label keeps its 15 characters, `GAP_X` 134 as the If shrank): the same three looks from `FlowActionDto.HasCode` /
  `CodeFile`, hover "Code of "Accept": what taking it does (it runs before the step's Post-work)" + the state; a click is the
  `action-code` event (no drag starts on it), `designer.ts` → `openTheActionCode` - the same `#code-dialog` and
  `POST Design/Actions/{id}/Code[/Open]` as the action panel's Code link and the action menu's "Code…"; the step panel's
  actions list marks an action with code (`.design-code-mark`, dashed while not running). In `mode="pick"` it only shows (the
  page designer gives the running code's states); on the flow page tabs are not drawn and the card's small ⚡ (`runningCode`)
  counts an action's code too. The rule a developer remembers, the designer's help says it: what a button does goes in the
  button's code; what every button of a step shares goes in the step's Post-work; an If only says whether to go down that
  path. **The path panel** words a condition the same way ("Only decides: ...", the action's code named for what it does)
  and offers **Remove condition** while `FlowEdgeDto.CanRemoveCondition` (the file is the designer's untouched skeleton): it
  asks in place (`.confirm-bar` `#remove-condition-ask`), `DELETE Design/Paths/{id}/Condition`; a file changed by hand says
  "The condition was changed by hand - remove it in the editor." The designer reads the design again on `<bpm-code-state>`'s
  "code-ran" (`readAgain`; not while a panel field has the focus), so the buttons follow the code without a reload. The
  status colours are the `--flow-*` tokens (statuses come from the backend as `FlowNodeDto.State`, traversed paths as
  `FlowEdgeDto.Traversed`; completed green, pending amber, not reached grey dashed). **The look (redesign 2026-10-29):**
  every card has a strip on its left edge (`.kind-strip`) — in the designer by its kind (Start orange, a task
  blue) on a white card with a thin line, on the flow page by its state; the designer's canvas is plain
  (no dots, user 2026-10-29); action tabs and code buttons are pills; paths `--flow-path`, the chosen path / card / drop target orange
  (`--flow-path-selected`). **The step's code row says Pre-work (left: runs when a process arrives, before anyone acts) and
  Post-work (right: runs when the step is done, before the next step opens)** — user request 2026-10-29: what each one is,
  at a glance; the places and the three looks are unchanged, the code's names stay `On<Step>Enter` / `On<Step>Exit`. A step that
  starts sub-processes has a **⧉** tab under its card next to 👁 and ⏱ (the count, "!" with a problem; `step-setting`
  "subprocesses"), and on the flow page its card says how many of them have finished (`FlowNodeDto.SubProcessesStarted` /
  `SubProcessesFinished`; 2026-11-15, `BackEnd/CLAUDE.md` "Sub-processes"). When
  the designer coordinates arrive (README open item #4), they will be used instead of the automatic layering.
- **Administration (user decision + Sally, 2026-10-04):** a collapsible group in the menu — a `MenuGroup` in `ITEMS` in
  `app-sidebar.ts`; "Administration" isn't a page, a click opens/closes it in place (▸/▾), it comes open with the item
  selected when one of its subpages is open; the group is visible if the user can open at least one of its items. Items
  with their own permission, decided in the backend (`AppPages`; order people → processes): **Organization**
  (`organization.html`, `admin`), **Delegations** (`delegations.html?all=1`, `admin`), **Business calendar**
  (`business-calendar.html`, `admin`; 2026-11-15, below), **Design** (`design.html`,
  `workflow.design`; a designer who isn't an admin sees only that in the group; "Needs attention" in the list: an active
  process that can't start because of its code, `DesignSummaryDto.Problem`, a saved version not in use, `LatestVersion`),
  **Process monitor** (`admin`), **Permissions** (`admin`, and a project's administrators for their projects' access:
  `permissions.html?project=<id>`), **Work tracking** (`ticket-settings.html`, `admin`: the company's ticket types,
  priorities, statuses, workflow templates, link types and custom fields; 2026-10-30), **Assistant** (`assistant.html`, `admin`: the
  assistant's computers, 2026-11-07 - below), **Files** (`files.html`, `admin`, 2026-11-20: where files are kept and "Check
  files" - every file there and unchanged; `ts/screens/files.ts`, `BackEnd/CLAUDE.md` "Files"). Pages mark their own item with `active` (`organization`,
  `delegations`, `design`, `process-monitor`). Pages: **Process monitor** (Sally, 2026-10-04: the admin's tracking page;
  `process-monitor.html?view=All|Running|Stuck|Completed|Cancelled&take=100|500|1000` — newest first, the person chooses
  how many to show (the allowed numbers `ProcessMonitorDto.Takes`, the page builds them from `TakeOptions`), "Showing N
  of M", a click on a row = the process's page (2026-11-15; its flow is "View flow"); filters `&process=<id>&person=<name>` (both together too): person = the
  initiator or, while running, someone it waits for (name match `SearchText.Normalize`, in the backend;
  `ProcessMonitorQuery`), the counts follow the filter too; Stuck is computed over all running ones (Overdue was removed
  in 0025; instead there is timer info on every waiting step, in one place `dom.ts` → `showTimer`/`timerPhrase`), the
  others via `GetLatestAsync(status, take)`; "repeat the step" will be decided later; the requests, who can do it or, in
  red, why nobody can — from `AssigneeResolver`, not stored; "Cancel…" → `WorkflowEngine.CancelAsync`: `Cancelled` +
  `CompletedAt`, open tasks drop off the lists because an open task only counts on a running request, irreversible, no
  reason; `ProcessMonitorService`, `ProcessMonitorController` `[RequirePage(AppPages.ProcessMonitor)]`). A stuck step:
  the admin sees the reason; fixes the organization or the delegation, or hands the step to a list from Settings
  (`WorkflowSteps.DelegationAssignmentId`). **Delegation:** a personal page `delegations.html` ("My delegations" in the
  user menu, top right; running delegations as a strip on the home page: `DashboardDto.Delegations`), the
  admin tab is the same page with `?all=1`. The rules in one place `Features/Delegations/DelegationsService.cs` (the
  scaffold CRUD was removed): a person delegates their own work (an admin anyone's); the delegates are a list
  (`Delegations.AssignmentId`, migration 0028, user decision 2026-10-07: person/position/department, "–" excluded;
  `<bpm-assignee-picker>` `forDelegates` in the dialog; `DelegationDto.ToName`/`Delegates`/`IsDelegate`), a person isn't
  their own delegate even if they are on the list (rejected if the list reaches nobody else), the same person's periods
  don't overlap, no chains; the status is derived (Upcoming/Running/Ended); a started delegation isn't deleted — "End now"
  pulls `EndDate` to now (the record of who was whose delegate and when stays), a not-started one is "Remove" =
  `IsDeleted = 1` (the column stayed by user decision; named `IsDeleted` since 0039); days are turned into local
  start/end-of-day instants in the browser, `EndDate` exclusive. Endpoints `api/Delegations[?all=true]`, `POST`,
  `POST {id}/End`, `DELETE {id}`. **The dialog (Sally, 2026-11-15):** Tasks of (an admin) → First day / Last day → a line
  reading the period back (`periodText`: "Sun, 15 Nov 2026 – Fri, 20 Nov 2026 · 6 days"; the boxes show the browser's own
  format) → Delegates (nobody chosen yet shows no "No delegate." line - it read as a problem; the step's "Who can act"
  card the same) → the rule sentence. Last day's `min` follows First day; on opening the first empty field takes the
  focus (Last day, Tasks of for an admin), never the delegates' search - its list opened by itself, pushed the day boxes
  down and jumped back on the click (the calendar never came up). **The table (Sally, 2026-11-15):** Tasks of (picture +
  name) · Delegates (`assigneeChip` per target: badge + name, a denied one struck through; it was one comma-joined
  phrase) · When (one range, `formatRange`: "15–27 Nov 2026", its length under it) · State · the actions. **Two kinds on
  one page (user decision 2026-11-15, Sally):** **For a period** first (the dated ones above, its sentence in the card's head;
  the user put it on top), then **My tasks** - the tasks waiting for the person (Home's list, `DelegationsDto.Tasks`; not on
  everyone's page): Task ("Process · Step", its page; No. under it) · Started by · Opened · Delegated to (chips, "—") ·
  "Delegate" / "Change", which opens `#task-dialog` (its title takes the focus, so the picker's list stays shut; "Can act now"
  over `<bpm-step-delegations>`, saved as it changes; closing reads the page again) - a step delegation: the task stays with
  both; the header's button is "Delegate for a period", no eyebrow on the person's own page.
  The task page has no "Who can act" card any more (a task is given from here; Process monitor's Settings still can).
- **Organization screen (`organization.html`):** the page doesn't scroll; at the top a one-line toolbar (search, save
  status, zoom), below it on the left the Departments / Positions / People lists (`<details>`, opened by a click; "+ Add"
  inside the `<summary>`, its click doesn't open/close the section thanks to `preventDefault`), on the right
  `<bpm-org-chart>` inside `<bpm-zoom-view>`. The two columns scroll on their own. `<dialog>` forms come from a single
  `openForm` helper (the delete confirmation too). The Edit/Delete buttons in the list and the names in the chart run
  through the same `data-action` path (`runAction`); the names in the chart aren't `<button>`s (a button inside a
  draggable element breaks dragging), Enter/Space do the same from the keyboard.
  `<bpm-org-chart>` only draws and stays light (one `<li>` per person, no shadow): department boxes (the
  `ParentDepartmentId` tree), the department's positions in the box (the `ManagerPositionId` tree; a manager in another
  department is written on the card with "↑"), people on the card. The chart draws only those that are `InChart`; this
  flag is computed in the backend and not stored in the DB (a single root `Departments.IsRoot`; the placement rules in
  `App.Application/Features/Organization/OrgChart.cs`, see `db/README.md`). Order in the lists: not in the chart
  (slate background, italic "Not in chart") → in the chart → deleted (faded, struck through, Restore). A closed section
  header is one line, with the "N not in chart" badge on its own line below it (`.org-break`). A yellow chevron before
  admins' names (`adminMark()`, `--org-admin*`), in the chart and in the list; making someone admin = moving the person to
  the **Administrator** position (the right-click menu was removed, 2026-10-04). Colour code (tokens `--org-*`, the same in the chart and in the lists): a solid band = department, a tinted head = position, plain with their picture = person, slate tone + dashed border = not in the chart. **Colours (Sally, 2026-10-29):** a department takes its **division's** colour — the top department under the root it belongs to, `--org-tone-1…8` in the order the divisions come (warm and cool alternate), the root navy `--org-tone-0`; one place `org-chart.ts` → `departmentTones` (the chart's boxes and the lists' rows carry `data-division`) — in its band (white text), its edge, its positions' heads (tint) and names, and the lines between its positions; the lists' department and position rows have a strip in that colour, people rows their picture; the chart sits on a plain canvas (no dots) and its connector lines are 2 px
  (`--org-line-width`; user, 2026-10-29: 1 px was too thin). The connector line always enters a child from the top. Positions on the same
  level are always side by side (`.tree-children`). In the department tree, several siblings without sub-departments of
  their own sit in a single column under the parent box (`.tree-column`, the "mixed" layout of org chart tools; the line
  runs between them and enters each box from the top); chosen with the `forest(..., columnLeaves)` flag. Tree lines are
  CSS only, always with child selectors.
  `<bpm-zoom-view>` is general purpose (zooms its first child with CSS `zoom`, pans by dragging on empty space,
  Ctrl+wheel); it doesn't know its content, and `<bpm-flow>` can use it too. Search from a single box both filters the
  lists and highlights the names carrying `data-name` in the chart, and is reapplied after every render. Drag and drop is
  page-level native HTML5 DnD; the meaning of a drop is in a single function (`changeFor`). Every dragged item (in the
  chart and in the lists on the left) is marked by one helper: `org-chart.ts` → `draggable()`; the root department and
  deleted records aren't draggable. Nothing dropped on empty space happens: a person only onto a position (the department
  is derived from the position); a department (from its header in the chart) onto another department box = it becomes its
  sub-department (it can't be dropped under itself), onto the chart's empty area (`data-drop="chart"`) = under the root;
  the request is a normal department update. A position: onto another position = it reports to it (if the target is its
  own subordinate the two swap — `OrgChart.AssignManager`, the form goes the same way); onto another department box = its
  department changes; onto its own department box = it becomes the top position in that department. **Removing from the
  chart isn't deleting:** an item in the chart leaves it via right click → "Remove from chart" or by being dragged onto its
  own list (`removeFromChart`; something taken from a list and dropped on a list doesn't change). Deleting only from the
  list, soft (`IsDeleted = 1`); the root can't be deleted. Every change is a single request; the response is the whole
  current organization, and the screen redraws from it. Scale test data: `db/sample-large-organization.sql`. Design record:
  `_bmad-output/planning-artifacts/ux-designs/ux-BPM-2026-09-28/`.
- **Pages (form design, 2026-09-30):** a folder per page `App.Processes/<Process>/Pages/<Name>/`: `page.html` (a field
  `<bpm-field name="<FormData property name>">`, a section `<section data-bpm-section data-columns="N">` +
  `.bpm-section-title` + `.bpm-grid`, `data-span`, `data-collapsible`, `p.bpm-text`, `hr.bpm-divider`), `page.css` (rules
  under `.bpm-page-root`), `page.js` (`export default function (page)`, contract `App.Sdk/web/bpm-page.d.ts`),
  `page.config.json` (`{ process, step }`).
  **Rich layout (2026-10-02):** the designer has three columns (palette · page · **Settings** on the right); every
  element is selected by a click, its settings on the right (Content / Text / Box / Spacing / Layout; numeric settings are
  sliders starting at 0, bordered ones All sides / Each side, every setting has a ↺ reset; going to code via the top bar's
  Open file ▾ and right click on a field → Go to code). A page always opens with a section (the designer puts the first
  section on a page that has none); every element can be deleted, and the fields inside it stay on the page
  (`removeNode`: a row's go to its section, a section's to the section above/after it, and if it's the only section, to a
  new section). A piece dropped outside a section (on the empty canvas) goes into a new section at the end, one dropped on
  a section header goes into that section. Right click everywhere is the product's menu: field (Go to code at the top,
  modes, edit/delete), piece/row (Shown/Hidden, add to row, Remove), section header (the fields' mode, "Add to this
  section", Remove), tabs (Add a tab, Remove), a grid gap ("Add here"), the empty canvas (Add a section / tabs). New
  pieces are plain HTML: `h2|h3.bpm-heading`, `div.bpm-note.is-info|warning|success|error`, `img.bpm-image`,
  `a.bpm-link`, `div.bpm-spacer.is-s|m|l`, `div.bpm-row[data-columns]` (an inner grid inside a section), `div.bpm-tabs` >
  `section[data-tab]` (`<bpm-page>` builds the tabs); their look is in `components.css`. Style goes into `page.css`, in
  the designer's block (`/* bpm:designer begin … end */`, the rule `.bpm-page-root [data-bpm-id="x"]`); CSS outside the
  block is the author's and isn't touched; hand-written declarations in the block are kept. A single place
  `ts/screens/page-style.ts` (setting ↔ CSS, the product palette `var(--…)` + free colours); Save page writes `page.css`
  too; Preview draws with the real `<bpm-page>`. `javascript:` in addresses is rejected.
  **The canvas is the page (WYSIWYG, owner's request 2026-12-02: "the design screen must look like the preview"; Sally):**
  `renderCanvas` draws live copies of the draft's sections, grids, rows and tabs with their own tags, classes and attributes,
  so `components.css` and the whole `page.css` lay them out as on the page (`PageStyles.within(".page-canvas")`: every rule
  kept inside the canvas with `@scope`, a module's `@import` first; `#canvas-styles`); every field is the real `<bpm-field>`
  (`fillField`: its custom component too, the mode the scope shows - All steps Editable as Preview, a step its mode there;
  `pageField` is the one model the canvas and Preview give it), every piece a copy of its element, a list / tree / diagram
  drawn by `page-view.ts` → `drawWithoutRows` (its headings and empty sentence, no command run), tabs with its strip
  (`page-view.ts` → `makeTabs(tabs, first, shown)`: a click on a tab's name shows it and selects its section; the tab holding
  the selection is shown). Canvas and Preview show the page on one sheet, the task page's `.card > .form` (`.page-sheet`).
  A field or a piece sits inside the designer's box (`.page-item`: dragged, selected, its menu, `tabindex`), which copies its
  `data-span` (the page's own span rule matches it) and takes any other place the piece's CSS gives it (`takePlace`: a
  divider's full row); the piece inside is `inert` (nothing typed, no focus). Sections, rows and tabs are their own copies
  (`.page-block`, `.page-row`, `.page-tabs`). The designer's marks lie over the page and never take room: faint dashed guides
  round sections, rows, tabs and spacers; hover (the innermost box) a dashed outline, the selection a cobalt outline, the
  keyboard's focus `--focus-outline`; a handle tab above a section's / row's / tabs' top edge (on hover, selection, focus, or
  round the selection; a tab's at the right end) that drags, selects and opens their menu; on a step a field's marks (its
  mode there, ↺) and ✎ (hover / selection) in its top-right corner on its label line, lifted above its top edge where its own
  words would run under them (`placeMarks`, again on a resize); drop marks are a cobalt bar in the gap before an item or
  above a section, or a dashed line round the grid, row or tabs it goes into - nothing moves on hover, selection or
  `dragstart`. The draft (and so the saved `page.html` / `page.css`) never gets any of it: the canvas only reads the draft.
  **Where the old inline controls live:** a section's title is typed in place (double-click or Enter, `editInPlace`; Enter /
  leaving ends, Escape puts it back; an untitled section has no title line, as on the page - its title is given in
  Settings), and so are a text, heading, note and link (text was an inline box); Columns (with the span clamp, `setColumns`)
  and Collapsible are in Settings (a section that starts closed shows its ▸, its grid stays open on the canvas); an item's
  width (the "N col" select) is Settings → Layout → Width; × (remove) is the right-click menu's "Remove …", the Delete key
  and Settings' "Remove …" (a row holding fields got a menu of its own on its handle: "Add to this row", "Remove row");
  "+ Tab" is the tabs' menu "Add a tab" and Settings; ✎ (edit field) shows on hover / selection, as do double-click and
  Enter; a list's click selects it now - its code opens with double-click, Enter, its menu ("Open its code") or Settings;
  an image without an address shows "Image · no address yet"; a `<bpm-field>` no field has is a red "Unknown field" box
  (right click / Delete removes it). Right click: a field's menu on the field, a piece's on the piece, a section's on its
  title, handle or own gaps, a row's on its handle, the tabs' on their strip or handle, "Add here" in a grid's gaps, the
  Page menu around the sections; the keyboard's menu key opens the focused box's own menu. An item, input or text dropped
  on a section's title or handle goes into that section.
  The model is `Features/Pages/PageFiles.cs` (`PageConfig`, `PageSource`, `PageHtml`: filtering by regex,
  dependency-free); reading `IPageStore` = `PageFileStore`; writing only in Development
  `IProcessCodeWriter.WritePage/EnsurePageFile/DeletePage`; `page.css/js` served at
  `/processes/pages/<Process>/<Name>/page.(css|js)`. Without a file, automatic HTML; a field with no place in the HTML is
  appended at the end, the element of a field hidden on a step is removed on the server and its value is never sent. The
  designer edits `page.html` as an inert DOM and keeps HTML it doesn't know; it shows a field with no place at the end of
  the last section too (`placeMissingFields`) and the next save writes it there, but placing it is not a change
  (2026-12-01: Buy's shared page lacks "Receiving", which only Receive goods' own page has, and it opened "Layout not
  saved"): opening, switching All steps / a step and the re-read after "code-ran" leave the page saved; only the person's
  change marks it (`change()`, and a field they just made - `render(next, fresh, made)`). `page.js` gets data via
  `page.command(name, args)` → C# `[Command("name")]` (`PageRules.CallAsync`; reads and writes, returns data or
  `CommandResult.Fail`; there is no query/command split, by user decision — a single concept). Visibility layers: step
  modes (DB) → C# `[FieldStates]` (`PageRules`, only narrows) → visual JS. Values always go through `PageRules.TakeAsync`
  (the engine's too): the decision is made with the sent value, only a field that remains editable is written, the server
  writes computed fields, then `[Validate]`. Screens: `<bpm-page>` (section/grid), `<bpm-field>` (type input, lookup
  list, table editor, hosting a custom component), `page-designer.html` (`PageDesignController`/`PageDesignerService`:
  fields, columns, step modes, the page file, **the toolbar (Sally, 2026-12-01; owner: the product's normal sizes, one
  line)**: the flow designer's three zones (the flow: name, Rename, state | Flow / Pages | zoom, the message, "N warnings",
  Save version - the problem count sits beside the action its errors block since 2026-12-01: in the left zone, a third of
  the width, it cut the name; a name cut with "…" shows whole on hover in both designers) - name + state | Flow / Pages
  (where the flow designer has it) | **Open file ▾**,
  the message (`#save-status`: it takes the room between and adds no width, so nothing beside it moves; cut with "…", the
  whole text on hover), "Layout not saved", Save page, Save version. **Open file ▾** is one menu (`openFileMenu`, the
  page's `.context-menu`) for everything that opens in the editor - HTML / CSS / JS, then **Form data** and **Process
  class** (owner's request 2026-12-01: the same kind of thing, so together; "· not written yet" opens a starting file,
  "· not running yet"; the file on hover) - and, last, the other editors ("Use VS Code instead"; chosen once, remembered
  as `bpm.designer.editor`, which the flow designer's code dialog reads too): five normal buttons and the editor list did
  not fit one line beside the name and the saves. **Preview** is in the page bar, after All steps | Select step: it shows
  the page as people on that step see it), **Code panel**: only the `[Command]`
  list — an uncompiled one with a dashed border — only listed and opened (the row shows only what it is; the class name
  and file on hover; a field's `[Lookup]`/`[FieldDefault]` code isn't here but via right click on the field → Go to code;
  no commands: no section); "+ Command" was removed (Sally, 2026-10-02: a command is generated by the Data panel's "Show
  as list" or written by hand in the editor); **Data panel → "This process's tables" + "+ New table"**: in the dialog a
  name + columns (type Text/Number/Decimal/Date/YesNo/Reference, Reference's target, length, required) → `TableCode`
  writes the C# once to `Models/<Name>.cs` and opens it (after that it lives in code; its Points to lists this process's, the
  shared and the product tables - not another process's, which is pointed to in the class); a click, a right click or Enter /
  Space on a table row opens its menu (owner's request 2026-12-01: a click opened the class in the editor at once) -
  "Open class", "Edit table…" (2026-12-02; "Add column…" and "Add migration…" went into it), "Write a ready value…" - and
  nothing opens until an item is chosen; an uncompiled table has a dashed border
  ("made when its code compiles"); a table just added opens the Tables section on its row (`showTable`), and when its
  code runs `<bpm-code-state>` announces "code-ran" and the designer reads the design again (`readAfterCompile`: the row
  gets its columns, the Add dialogs can read and write it; an unsaved page stays). **The row's menu → "Edit table…"**
  (owner's request 2026-12-02: "we would do every operation from there; then a migration is not needed either"; until then
  "Add column…", user request 2026-11-27) opens the same dialog, `openTableDialog(existing)`, titled "Edit <Table>": every
  column the table has (its compiled `DataTableDto.Columns`, the Id left out as in the row's count) is a row like a new one
  (`addRow(column)`, `data-was` its name now) - the name, the type (`dialogType` from `DataColumnDto.type`: only Number may
  become Decimal, any other type is a disabled select with its one option - one the dialog does not offer by its own name,
  sent as null), Points to ("No table" or a table; `DataColumnDto.References`), the length (`Length`, "any" empty) and
  Required (`IsRequired`); × marks a column removed (`.is-removed`: struck through, its controls disabled) and ↺ keeps it;
  "+ Add column" adds empty rows, one under them at first; a long list scrolls inside the modal dialog. **Save** sends every
  row (`editedColumns` → `EditTableRequest`: `was`, the new ones without) to `POST PageDesign/{id}/Tables/{table}/Edit/Check`
  first (`checkTableEdit`, nothing written; nothing changed says so): when nothing is lost and no other code uses a renamed or
  removed column it saves at once (`applyEdit` → `POST .../Edit`, `editTable`), otherwise a `.confirm-bar`
  (`.table-edit-plan`, above the buttons) lists `TableEditDto.Changes`, the values lost (`Confirm`, `.table-edit-loss`) and the
  lines to change after (`CodeToChange`) - "Delete the values and save" (`.btn-danger`, sends `confirmed`) or "Save" - and
  Cancel. Saved, the status names the files written (`TableEditDto.Files`: the class, the lines followed, the migration's
  two) and `codeToFix` kind "edited" keeps the lines still naming a renamed or removed column in `#code-to-fix` until the
  code runs again. The backend writes the class, the designer's lines and the migration that changes the table on every
  database (`BackEnd/CLAUDE.md` "Process data", docs `data-tables.md` "Edit table"). **What a table could
  not take as its class says** - a column whose type or NULL differs, one the class no longer has, a required one added as
  NULL, a key not made - is under its row as amber notes (`ProcessTableDto.Warnings`, the row `.has-warning` and "· N to
  fix"), a failed migration above the list (`PageDesignDto.DataWarnings`, `#data-warnings`); both from the last making of the
  tables (`IProcessDataWarnings`); `PageDesignDto.ProcessTables`, `POST PageDesign/{id}/Tables`,
  `IProcessCodeWriter.CodeFiles/EnsureProcessFile/EditTableCode`). The form class is **one file**,
  `<Process>FormData.cs` (user decision 2026-12-01: "two of the same thing cannot be"): the designer rewrites only its block
  between `// bpm:form-fields begin` and `// bpm:form-fields end` when the fields change (a table = a nested row class +
  `List<Row>?`), the rest of the file is the developer's; the toolbar's Open file ▾ → **Form data** opens it (the old
  `<Process>FormData.g.cs` part is gone - `BackEnd/CLAUDE.md` "Process code"). **Field code** (C# property name = the `name` attribute) is generated once from the label when the
  field is added and never changes afterwards (no code box in the form, shown read-only); the generator writes it as is —
  the DB, the form class and `page.html` carry the same name. A label is at most 200 characters however the field is made
  (`FieldLabelRule`); a long label's code is cut to its column (`TemplateWorkflowField.CodeMaxLength`, 100), the number
  that makes it unique kept whole. **Default step modes** (user decision 2026-10-01; when a new field
  is added and when a new step is added): Editable on Start, Read-only on Task (every step has a page) — the rule in one place
  `FieldModes.DefaultFor` (`PageDesignerService.NewFieldAsync`, `DesignerService` new step); changed later in the designer
  with a right click.
  **Step scope (2026-10-02, Sally):** two buttons above the canvas — `All steps` (the shared page, navy `--scope-all`)
  and `Select step ▾` (amber `--scope-step`; when selected, the step's name + markers); `Select step` opens a fixed-height
  area that pushes the page down (`--step-picker-height`), and in it the process's flow is drawn with
  `<bpm-flow mode="pick">` (data `PageDesignDto.FlowNodes/FlowEdges`, a single source with the Flow designer
  `Designer/DesignFlow.cs`); clicking a card selects the step; a single state `scope` (the old "page-step" and "Show as on
  step" pickers were removed), and the strip below says where the change goes. On All steps the canvas shows no per-step
  marks: right click applies a mode (or a piece's Shown / Hidden) **to every step** (owner's decision 2026-12-02: the dot per
  step under every field - ● editable, ◐ read-only, ! required, ○ hidden, a click opening that step - and the same dots in
  Settings → Steps were removed: "those settings are done by right click"; the backend's per-step data is unchanged). On a
  step: each field says its mode there in its corner (Read-only / Editable / Required / "Hidden here"), and Settings has its
  mode chips; a hidden element is faded + a dashed outline + "Hidden here" (left out with "Show hidden items" off, so the
  canvas is that step's page), and an amber **↺** sits next to one that differs from the step default (or next to a piece hidden on the step)
  — a click reverts the change specific to that step (a field to the step type's default mode, a piece visible as on the
  other steps; `revertButton`); the button and the picker's hint show `•N`, the number of differences, and `◆` its own
  layout. The single source of the differences is the backend: `PageDesignStepDto.ChangedFields`/`DefaultMode`/`HasOwnPage`;
  modes go through a single endpoint `PUT PageDesign/{templateId}/Modes` (a `FieldModeChange` list, one step or all of
  them). On a step that uses the shared page, a layout change asks first (`change()` the single gate, `askLayout`): **All
  steps** (the shared page is written) or **Only this step** (on save the step gets its own page); a step with its own page
  has "Use the shared page again". A section and a row aren't drawn on a step if **nothing** inside them is visible there
  (neither a field nor a piece) — a single rule `page-view.ts` → `pruneEmpty` (runtime; the designer's canvas and preview
  use the same function; a section whose field is hidden but whose text is visible stays); a piece (heading, note, image,
  link, spacer, text, line, list, a row without fields) is hidden on a step with `data-bpm-hide="<step-guid>,…"` (right
  click / Settings; this change asks no question) — `PageHtml.ForStep` turns it into `data-bpm-hidden` and doesn't send the
  list, and `<bpm-page>` removes it.
  **Data panel (data binding, 2026-10-01; Sally's simplification 2026-10-03):** the left palette is **a single "Add"
  list**, no groups, with a search box (user decision + Sally, 2026-10-03; mock-up
  `_bmad-output/.../page-designer-add-mockup.html`): Text box, Number, Decimal, Date, Date & time, Checkbox, Dropdown, Started by,
  Acting person, Grid, List, Text, Heading, Note, Image, Link, Section, Tabs, Row, Spacer, Divider (the search reads an item's
  text and its `data-search` words: "person" finds both person pieces). **The person pieces** (owner's request 2026-12-02; two
  items, not one "Person" asking which - Sally: a first-time developer sees what they drop, and the list stays one item per
  thing): `data-person="Initiator|Actor"`, the drag `{ kind: "person" }`, `openAddDialog("person", …, who)` - the same
  `#add-dialog` showing only the label (the item's name at first), one `.form-text` line on what it holds (`PERSON_PIECES`) and
  "Write to a table" as a tick of its own (`mountWrite` with `picksFrom` User, ticked at first Started by on the start, Acting
  person on none; `noColumnWhy` says "where a person's Id goes"); it sends `addInput` with `dataType` Reference and
  `read: { person, column: "Person" }` (`PERSON_ITSELF`). The field's `PageDesignFieldDto.person` (read from its code) draws it
  read-only on All steps too (`shownMode`) with the input's own placeholder "The person who started" / "The person acting"
  (`personPlaceholder`, canvas and Preview: no real person while designing); right click → Write to a table… ticks Started by's
  start at first, an Acting person nothing (`openWriteDialog`). Backend: `BackEnd/CLAUDE.md` "The person pieces"; docs
  `choices-and-values.md`. **On drop, a single dialog decides everything**
  (`openAddDialog`, `#add-dialog`): Label (the text for Text/Heading), Type and where the value lives — **a single
  choice** (radio group `store`, user decision 2026-10-03: two options can't both be ticked): **Only on this page** (plain
  HTML `<label class="field bpm-local"><input name>` — its value isn't sent, page.js reads it; "Plain text" for
  Text/Heading), **Backend field**, **Read from a table** (the process's tables first, People = Started by / Acting user,
  then the product tables; columns are filtered by type; the row: the first (own tables only) / an Id column = the
  initiator / the person doing the work / the record in a choice field; "on every step" = Refresh; the field is Read-only
  on every step, `[FieldDefault]` `DataCode.ColumnValue` / `PersonValue`), **Write to a table** (only the process's
  tables; column, and which row: **This process's row - on the steps ticked** (owner's decisions 2026-12-01, the default:
  the row whose Id is the process's, written in the Post-work of the steps ticked - what a step saves is decided in that
  step's Post-work, each step writing only the fields chosen for it; `WriteToRequest.Steps`, no action asked; a checkbox per
  step, `stepChecks`, ticked at first where a new field is typed, `newFieldTypedOn` - a step's `DefaultMode` Editable) or
  **A new row** on the action chosen (`[Action]`); the per-action "This process's row" of 2026-11-28 (by the table's
  reference to `WorkflowInstance`, `WriteToRequest.UpdateProcessRow`) is no longer offered - its contract and
  `DataTableDto.ProcessRowProblem` stay, as `UpdateReadRow` did; a single block `#write-template` + `mountWrite`, in the Add
  and Dropdown dialogs, the columns that fit the field from one place `writableColumns` - a Dropdown's only those that point
  to the table it picks from, 2026-12-01: the Dropdown dialog's **Records from** (`mountWrite`'s `picksFrom`, followed when it
  changes), a field on the form's `PageDesignFieldDto.picksFrom`; unknown, every Id column "(points to X)" -, and when none
  fits one plain sentence under the selects why, `noColumnWhy` ("A text box holds text, and Leave has no text column. To
  write an Id, use a Dropdown (a person: Started by or Acting person)."; `[data-write-why]`, the write dialog's `[data-why]`)). **A field already on the form** is
  bound from its right click → **Write to a table…** (`#write-dialog`, `openWriteDialog`: table, column and the steps -
  ticked at first the ones whose Post-work writes it to that column now, else where it is typed, `typedOn`; a step unticked
  loses its line, none ticked takes the field off the column; `POST PageDesign/Fields/{fieldId}/Write`,
  `PageDesignerService.WriteFieldAsync`, the same `PrepareWrite`; the Settings panel offers the same button, under "Written
  to"). **The record chosen in a Dropdown** (2026-12-05): the row choice - the write block's `[data-write-row]` and the write
  dialog's **Row** select, both filled by `rowOptions` - offers, beside "This process's row - on the steps ticked" (and "A new
  row" in the Add dialogs), `The record chosen in "<Dropdown>" - a new one when none is chosen` (value `opened:<field Id>`,
  `openedBy`) for each Dropdown of the form that picks from the table (`openers`: `picksFrom`, not a person piece, not the field
  itself); the Table select (`writeTables`) lists this process's tables and, in an "Other processes" group (2026-12-06) and a
  "Shared tables" group, the others a Dropdown of the form picks from (they offer only that row); the columns of either (`writeTable`); sent as
  `WriteToRequest.openedBy` with the steps. `writesText` says "LeaveType.Name of the record chosen in "Leave type" on Start"
  (`FieldWriteDto.openedBy`), and the write dialog opens on that row choice. **A grid** (SDK 1.18, plan "Many rows from one form" phase 2): its right click and its Settings → **Write to a table…**
  open `#grid-dialog` (`openGridDialog`, the write dialog's pieces): Table (this process's own), a select per grid column
  (`writableColumns` by the column's type and `picksFrom`, never a column pointing to WorkflowInstance; "(not written)"), the
  table's `processRowProblem` sentence when it does not hold whose rows they are, and the steps (`stepChecks`: the grid's
  steps now, else `typedOn`); `writeGrid` → `POST PageDesign/Fields/{gridId}/Rows` (`WriteGridRequest`), the status and
  `openedText` as a field's; `writesText` says a grid's "Leave, a row each, on Start" (its `writesTo` column is the table's
  `Id`), each column its table column (a column's `writesTo` too). The code (`BackEnd/CLAUDE.md` "Process code"): `Saves/<Table>Record.cs` once - `<Table>Record.Open` / `Save`, the
  shared part - and in each ticked step's `[StepExit]` (`Steps/On<Step>Exit.cs`, written when the step has none) a block per
  table, the next field above its `// bpm:fields <Table>`; a Post-work the designer cannot change safely is refused with the
  lines to add by hand (the dialogs' error line keeps its line breaks: `#add-dialog .error`, `#data-dialog .error`,
  `#write-dialog .error`, `#grid-dialog .error` in `page-designer.css`). **After it writes, the code opens** (2026-12-01, as "+ New table" opens its
  class): the three ways in send the editor chosen in Open file ▾ (`WriteToRequest.editor`, with `steps`; `mountWrite`,
  `openWriteDialog`), the backend opens the first ticked step's Post-work at the field's line when something was written, and
  the status line says so from `PageDesignDto.openedCode` - " · OnStartExit.cs opened in VS Code", the other ticked steps
  named where the status does not name them (`openedText`); nothing written, nothing opened, nothing said. **The binding is
  the code** (no column holds it):
  `PageDesignFieldDto.WritesTo` (`FieldWriteDto`: table, column, steps - "Leave.StartDate on Start", `writesText`: the
  Settings panel's "Written to", the field list's hover, the right-click item's hover) and `ProcessTableDto.WrittenBy` (the
  field labels, "N fields write to it" on the table's row, named on hover) are read from the steps' Post-work as it is now
  (`IProcessCodeWriter.PostWorkWrites`); on a step a column is written from one field; "Go to code…" lists each line (kind
  "Write"; another code file's line naming the field is "Code"). **A ready value** (owner's decision 2026-12-01: the person
  who started or now into a column, no field): the Tables list's own row → **Write a ready value…** (only once its code
  compiled) opens `#value-dialog` (`openValueDialog`, the write dialog's pieces: Column - the columns
  `DataColumnDto.readyValues` names -, Value - the values that column takes, `READY_VALUES` "The person who started" / "Now -
  the moment the step is done" -, the steps, `stepChecks`: the ones writing it now, else the start for the person who
  started (`startSteps`) and none for now; none ticked takes it off), `POST PageDesign/{id}/Tables/{table}/Values`
  (`writeValue`, with the editor: the first step's Post-work opens at the line, `openedText`); the row says "N ready values"
  and names them on hover (`readyText`, from `ProcessTableDto.readyValues`), and its menu's **Go to code…** lists their lines
  (`showReadyCode`, `openPlace` - the field's Go to code opens through it too); never "the person acting". **Deleting a field** takes out the lines the designer wrote
  for it - in the steps' Post-work and in `Saves/` - while they are as it wrote them (`DataCode.BindingOf`,
  `DataCode.IsFieldLine`, `IProcessCodeWriter.WritePostWork` / `SaveFiles` / `RemoveLines`); what still names it comes back
  as `PageDesignDto.CodeToFix` ("file:line"; C#, a button's Fill, page.js, the author's page.css - "When a field is deleted"
  below) and stays in `#code-to-fix` (a `.page-note.is-warning`) - its C# lines until the code runs again, a page's lines
  (`isCSharpLine` false: they never stop the code compiling, and a field added later with the same code would take them
  over) until another field is deleted; lines changed by hand left in a block a step was taken off come back the same way and
  stay until the next field is written or deleted (`codeToFix.kind` "unbound"). What is written to a business table, and
  when, is visible code the developer owns; the product never copies form data to a table by itself (user decisions
  2026-11-28 and 2026-12-01). Endpoint `POST PageDesign/{id}/Inputs` (`AddInputRequest` + `ReadFromRequest` +
  `WriteToRequest`; Dropdown `AddPickerRequest.Write`); the "People" endpoint and the separate "Make it a field" path were
  removed (Text/Heading/Note right click → "Make it a field…" opens the same dialog). **Write code on one action**
  `Saves/Save<Table>On<Action>.cs` (a new row; bound to the request with a `WorkflowInstance` reference, a reminder comment
  for a required column that isn't filled) / `Update<Table>On<Action>.cs` (the read row) /
  `Update<Table>OfProcessOn<Action>.cs` (this process's row: the row whose `WorkflowInstance` column is
  `request.Context.InstanceId`, nothing when it has none yet; `DataCode.SaveProcessRow`): a single file per table+action
  (the name in one place `DataCode.SaveFile`), and the next field adds a line above the `// bpm:fields` marker
  (`IProcessCodeWriter.WriteOrExtend` - a line holding "\n" is several, `DataCode.SaveLine`). Tests
  `Rules/WriteToTableTests`, `Rules/RecordCodeTests`, `Rules/StepCodeTests`, `Features/PageDesign/ProcessRowTests`,
  `Features/PageDesign/FieldToTableTests` (on `CodeWritingHosts`: an API whose designers write code into
  `ApiHost.ProcessCodeFolder`), `Features/Engine/PostWorkRowTests`. **SDK 1.8:** several `[Action]`
  handlers per action (in method name order, the first Reject stops, all in the action's transaction;
  `CompiledProcess.Actions` is a list). Field type → C# type in one place `FieldDataTypes.ClrType`. **Date & time** (`DateTime`, user request 2026-11-28:
  hourly leave) is a `datetime-local` box in the person's own clock; the page sends and gets it in UTC ("...Z") - one place
  for the turn, `dom.ts` → `toLocalInput` / `fromLocalInput` (`form-field.ts`: the field, a table's cells, a lookup's fills);
  a Date stays a day. A table's DateTime column (C# `DateTime`, read as "Date") fits a Date & time field too (`fitsField`). Below it a collapsed
  **Fields on this form (N)** (+ the Add dialog) and **Tables** (+ New table) - every table a page can read (user decision
  2026-11-09: everything but the chat's, no sign-in secret), in four folding groups: **This process** (open; a click or
  right click opens the row's menu: Open class, Edit table…, Write a ready value…, Go to code… (with ready values); its facts
  end with "Used by: Leave type, Leave types" - `ProcessTableDto.usedBy`, the other processes whose code uses it, 2026-12-06),
  **Other processes** (other processes' tables, "Leave request › LeaveType" - `tableLabel`; hidden when there are none),
  **Shared tables** (the shared modules', e.g.
  `Item`, `Stock`; hidden when there are none) and **Product tables** - a row says how many columns, hovering lists them (`page-designer.ts` → `readTableItem`). When
  Pick/List is dropped, the dialog first asks **Records from**: "This process" (the process's compiled tables, first) +
  "Other processes" (2026-12-06, as "<Process> › <Table>") + "Shared tables" + "Product tables" (all of them;
  `fillRecordsFrom`); "Read from a table" has the same groups around "A person"; the sources in one place
  `DataCatalog.For(process, modules, others)` (`DataTableDto.IsOwn` / `Process` / `IsShared`; `isProductTable` the rest), the
  code's read expression `DataTableInfo.Query` (`Context.Data.Query<T>()` - another process's or a shared table by its full
  name - or `Context.Query<T>()`); writing stays with the process's own tables - another process's or a shared table takes only
  the record chosen in a Dropdown (above) -, and such a table's or a product table's row is found by an Id column ("the first
  row" only in its own). **A grid's columns** (the field dialog of a Table field, `editField` → `renderColumns`: "Add · Grid" opens it once the
  grid is made, ✎ or a double-click later): a label and a type (`PageDesignDto.columnTypes`, named by `columnTypeLabel` -
  Reference is **Dropdown**, the Add list's word); a new Dropdown column (2026-12-04) asks the Dropdown dialog's **Records
  from** and **Shown by** (one place for both: `fillRecordsFrom`, `shownBy`; people are the product's User) and is sent with
  `addColumnPicker` (`POST PageDesign/Fields/{grid}/Pickers`, the Dropdown's `AddPickerRequest` without fills or a write) - the
  backend writes its choices, `Fields/<Grid><Column>.cs`; an existing column does not become or stop being a Dropdown there
  (its type select is locked on a Dropdown, the Dropdown choice off on another: delete it and add one), and a column's row says
  where its records come from on hover (`picksFrom`). The rest of the
  dialog: **Pick** → a `Reference` field (`{ id, text }`, migration 0009) + fields for the columns to fill +
  `Fields/<Code>.cs` `[Lookup]` (LINQ, `Fill`), **Show as list** → `Commands/<name>.cs` + on the page
  `<bpm-list command columns labels>` (`<bpm-page>` fills it with the command, a row `data-id`); **Edit list…** (2026-12-06,
  owner: a list added must change "as if adding it new"; a list's right click and Settings → Shows) opens the same dialog titled
  "Edit list" - its table and name fixed, the columns, order and filter as the command has them (`getListSettings`, `GET
  PageDesign/{id}/Lists/{command}`, `ListSettingsDto`) - and Save (`editList`, `PUT` the same path, `AddListRequest`) writes the
  command's body again; the page's lists of that command take the columns (`showColumns`: the kept ones keep their place and label,
  the new ones after them; save the page). Under an Id column that points to a table (`DataColumnDto.references`) the list dialog
  folds "Also show from LeaveTypes" (`.data-related`): that table's columns, each a related column named by `relatedName`
  ("LeaveTypesLeaveType"), sent as `related` and placed on the page after its Id column; in Edit list… the ticks are what the list's
  `columns` attribute shows. **Add New / Edit / Delete…** (2026-12-06; a list's right click and Settings → Its records) opens
  `#record-dialog` (`openRecordDialog`: what it makes in one sentence, the process's name - "<Table> record" at first) and
  `makeRecordProcess` → `POST PageDesign/{id}/Lists/{command}/RecordProcess`; the list becomes a `<bpm-tree>` for its Edit button (save
  the page). **The table dialog** ("+ New table", Edit table…) starts with the rows `EVERY_TABLE` - IsDeleted (Yes/No, required),
  CreatedAt (Date, required), UpdatedAt (Date) - made unless taken off with ×; Edit table… adds the ones the table lacks; the list
  dialog does not tick them at first. **Row and start buttons** (2026-12-05;
  `BackEnd/CLAUDE.md` "Row and start buttons from the designer"): a list's right click / Settings → **Add a row button…**, the page's
  right click / Settings (nothing selected) → **Add a start button…** open `#button-dialog` (`openButtonDialog`: Process - from
  `getButtonChoices` -, Label - "Edit" / "New <process>" -, a select per field of the started form: "The row's record" for a Dropdown,
  chosen at first where it picks from the list's table, the row's Id and columns, or this page's fields of the same type); a `<bpm-list>`
  given a row button becomes `<bpm-tree>` in the draft (`retag`; a list draws no buttons - save the page); "Remove button "X"" in the
  menus and Settings' Go to code / Remove (`buttonRow`, `takeOutButton`). Drawn as the pages draw them, from `PageDesignDto.buttons`:
  a tree's on one row with no values (`drawWithoutRows(list, labels)`; not on a Task step: task pages get no row buttons), the start
  buttons inert at the right above the page (`startButtonsBar`, `.page-start-buttons`); Preview the same (its trees drawn after
  `<bpm-page>`'s own fill, inert). `DataCode` generates the
  C# text, `IProcessCodeWriter.WriteProcessFile` writes it once (after that it is the developer's); the designer does the
  placement in `page.html` (with Save page). The Id always comes along. A read-only choice field isn't picked from a list:
  `Fields/<Code>.cs` also writes an SDK 1.5 `[FieldDefault("<field-guid>")]` (`FirstOrDefault`, Id + text, not a deleted row;
  a Dropdown of `User`: the person who started, 2026-12-01; the choices leave deleted rows out and take the first 50); when the
  core field is read-only on that step **and empty**, the core calls it and writes the value on the server
  (`PageRules.EvaluateAsync`), and after that it stays fixed. For a field created earlier: right click → "Write its
  read-only value code" (`Fields/<Code>Value.cs`). **Person values** (Add dialog → Read from a table → "A person"; user
  decision 2026-10-03: "whose" is always asked, the code doesn't write a query, it calls the core's ready person view):
  who = Started by / Acting user / Manager of who started / the person chosen in a choice field
  (`DataCatalog.People.Expression` → `Context.Initiator`, `Context.Actor`, `Organization.ManagersOf(...)`,
  `Organization.FindPerson(...)`), what = Name, Email, Position, Department (its name in Text, its record in Reference) or
  a User column (`DataCatalog.PersonColumns`); the generated code is
  `var person = request.Context.Initiator; return person?.PositionName;` (`DataCode.PersonValue`). Acting user and the
  chosen person are rewritten on every step. A product table's "first row" isn't read (which position?): the row is found
  by an Id column, otherwise read from a person; "first row" only in the process's own tables. Generated method names are
  derived from the file name (`Position2.cs` → `Position2Choices`; they don't clash in the same class, the binding is by
  GUID anyway). **When a field is deleted** (owner, 2026-12-02: "when a field is deleted, isn't the code behind it deleted
  too?") everything the designer wrote for it goes, while as written (`BackEnd/CLAUDE.md` "A field deleted"): it leaves the
  form class's block, the generated files bound to that field alone (`[Lookup]`/`[FieldDefault]` with no other binding) are
  deleted (`IProcessCodeWriter.DeleteFieldCode`; never the form class's file), another Dropdown's `.Fill(f => f.X, r.Col)`
  line goes, and the backend takes its `<bpm-field>` out of **every** page of the process - the shared one and each step's
  own - with its element's rule in each page.css designer block (`DeleteFieldFromPages`; before 2026-12-02 only the page
  being edited lost it, and only when saved: a step's own page kept a `<bpm-field name>` a new field of the same code would
  have filled, and the rule stayed). The delete dialog (`confirmDeleteField`) lists, from Go to code's places, the lines
  someone wrote that use it and stay ("Code", "Script"); after it: a page with no unsaved change is drawn again from its
  files (`render(next, true)`), an unsaved one loses the field's element and its rule in the draft (`dropStyles`) and keeps
  the rest unsaved. An element the designer removes (`removeNode`: the piece and the pieces in it) takes its rule out of
  `styles` too (`PageStyles.drop`), and a new style id is never one page.css still has a rule for (`styleIdOf`,
  `PageStyles.has`: a rule left from before, or by hand, never styles a new element). Soft delete in the DB, columns/tables
  aren't deleted. Right click on a field → **Go to code…**: the places the field appears
  (Choices / Value C#, its property in `<Process>FormData.cs`, the lines naming it - C#, a `[RowAction]`/`[StartButton]` Fill
  of any process -, and on the page being edited and every other page of the process where it shows up `page.html`,
  `page.js`, its rule in `page.css` and an author's page.css line naming it) are listed with their line, and the chosen
  one opens at that line in the editor chosen at the top (`IProcessCodeWriter.FieldLocations`,
  `ICodeEditors.Open(editor, file, line)`; opening only for files under `App.Processes`). Every call into customer code
  goes through `ProcessCodeGuard` (exception isolation; time and size limits will come later as settings, not hard-coded).
  A custom component: `/processes/components/<name>.js`.
- **What process pages get for the trade package (SDK 1.17, 2026-11-24; the backend's side: `BackEnd/CLAUDE.md` "What the
  inventory and trade package needed"). The wire shapes; drawing them is the screens' work:**
  - **Can the viewer act:** `TaskDto.canAct` (with `waitsFor`, as `task.ts` already reads it) - for `page.js` as
    `BpmPage.canAct` (`App.Sdk/web/bpm-page.d.ts`, the contract only grows). A start form's viewer may always start it.
  - **Read-only commands:** `POST api/Tasks/{stepId}/Commands/{name}` answers 200 for anyone who may see the process when
    the command is read-only (403 "Only the person who can act on this task can run its commands." otherwise, as before):
    a page's lists and strips fill for the initiator, managers and watchers too. Nothing new on the wire.
  - **Start buttons:** `StartFormDto.startButtons` and `TaskDto.startButtons`, each `{ label, processId, when: null,
    fills: [{ fieldId, columnId, from }] }` (`DataListActionDto`, the row buttons' shape) - only the ones the viewer may
    use. `from` is the Id of this page's field whose current value goes into `fieldId` (a table's: `columnId`, one row);
    the link is built as `tree.ts` → `rowLinks` builds a row's (`task.html?template=<processId>&fill=<json>`), from the
    page's values instead of a row.
  - **A state in a list cell:** a cell value `{ "text": "...", "tone": "draft|waiting|open|part|done|stopped|problem|warning",
    "detail": "..." | null }` (any list or tree row property); its colour is CSS by `tone`.
  - **Table columns:** `PageColumnDto.hasLookup` - each row's cell is chosen from `POST api/Tasks/{stepId}/Lookups/{columnId}`
    (or `api/Processes/{templateId}/Lookups/{columnId}`, `{ query, values }`), a choice's `fills` keyed by the row's other
    column Ids go into that row (a key that is a top-level field's goes into the form); `PageColumnDto.isComputed` - the code
    sets it in every row: read-only in an editable table, what is sent for it is ignored, the preview answers its value.
  - **A stylesheet a module's pages share:** `/processes/styles/<Folder>/<name>.css` (from
    `App.Processes/<Folder>/Styles/`), imported by a page's `page.css` with that root address; the page designer's canvas
    should keep such an `@import` working when it scopes `page.css`.
  - **Cancel can be refused:** Process monitor's "Cancel…" may answer 400 with the process code's sentence (or 409 when its
    code is unavailable); nothing was cancelled - show it as any refusal.
  - **How the pages draw them (2026-11-24; each is opt-in - by the data or by an attribute - so every page written before
    looks and works as it did).** The pure reading is `ts/page-data.ts` (tested in `tests/page-data.test.mjs`): `cellState`,
    `toneStatus`, `treeTable`, `startHref`, `listFailure`, `numberText`.
    - **A state in a cell** (`<bpm-tree>`, `<bpm-list>`, `data.html`'s tree): the product's pill, `<bpm-status tone="waiting">Waiting
      for approval</bpm-status>` (`status-badge.ts`: with `tone` the word is the element's own text and the tone picks one of the
      process statuses' pills - waiting / warning amber, open / part blue, done green, stopped slate, problem red; `draft` is the one
      new pill, sky `--status-draft`), its `detail` under it as `.history-note`. A page.html may write the same element itself.
      Every tree cell carries its column, `td[data-col="Total"]`, for the page's CSS.
    - **List states:** a `<bpm-tree>` / `<bpm-list>` with `empty="No purchases match. Change the supplier or Show above."` says
      that sentence when it has no row, `loading="Loading purchases…"` (default "Loading…") in a row once the command has taken
      300 ms (`tree.ts` → `LOADING_AFTER_MS`), and when the command fails, in the list's place, `.bpm-note.is-error` "The list
      could not be read: <its message>." with **Try again**. Without `empty` a list is as before ("Nothing to show" / "No
      records", "This list is not available here.").
    - **A row onto a table of its own** (a warehouse's counts): asked for the rows under a row (`{ parent }`), the command answers
      `{ columns: ["No", "Started"], labels: ["Count", "Started"], rows: [...], empty: "No counts yet." }` instead of rows; the
      tree draws one row across its columns (`tr.tree-own`, after an empty first cell) holding a `.table` with those headings,
      its cells drawn as the tree's (states, numbers, files, a `processNo` row's first cell a link) - or the `empty` words.
    - **Row buttons behind "⋯":** `<bpm-tree buttons-shown="2">` keeps each row's first two buttons (of the ones its `when`
      lets through, in the command's `[RowAction]` order) in sight and puts the rest behind one "⋯" (`.btn-link.tree-more`,
      `aria-haspopup="menu"`) that opens the product's `.context-menu` through `dom.ts` → `showMenu`, as the backlog's sprint
      menu does (one menu per page, `tree.ts` → `moreButton`). The buttons behind it stay in the row as hidden links: choosing
      one clicks its link, so the address and the mobile app's hand-off are the same. A row with no more than N has no "⋯";
      without the attribute every button shows, as before.
    - **Start buttons:** `task.ts` → `showStartButtons` draws `startButtons` as `.btn-secondary` links in `#start-buttons`, at the
      right of the header (`.page-header-side`, before the process's number); each link's address is built when it is followed,
      from the page's fields now (`startHref`, the one builder - `tree.ts` → `rowLinks` uses it too).
    - **Back to the list:** every address `startHref` builds carries `back=1`; a start form opened by one whose process ends at
      its start (`ProcessStartedDto.status` Completed: Item, Company) goes back in the tab's history to the page it came from
      (same origin; a tab without history opens it) and leaves "Saved." for it (`alerts.ts` → `leaveNote`; shown once by
      `<bpm-notices>`'s `say` in the screen's corner; a page the browser restored as it was is read again first). Any other
      start opens the process's page as before; inside the mobile app nothing changes (the app is told "started").
    - **Lines in a table field:** a column with `hasLookup` is a box whose choices come as a lookup field's (the cell
      announces "bpm-lookup" with the column's Id, `task.ts` asks `Lookups/{columnId}`); the list sits under the cell
      (`.field-choices.is-cell`, outside the table's sideways scroll); a choice puts its value in the cell, its `fills` whose
      keys are this table's columns into the same row, the rest into the form ("bpm-fill"), then "change". An `isComputed`
      column is a read-only box with the computed field's look (`td.is-computed`), skipped by Tab and by a paste; its values come
      with the page the preview draws again. In a table with such columns every cell is named `<field>/<row>/<column>`, so the
      focus comes back to the same cell after that redraw. `<bpm-field name="Lines" lines>` right-aligns the Number / Decimal
      columns and their headings with tabular figures (`.table-field.is-lines .is-number`) and writes read-only numbers as
      lists do ("1,622.4"). No unit and no "finished line" yet: `PageColumnDto` has neither. **A Dropdown column**
      (`dataType` Reference, 2026-12-04): its cells are the lookup cells above, and each keeps the record chosen for it
      (`TableEditor` `#chosen`, a `WeakMap` per input; `setRecord`): a choice's `{ id, text }` value - and a fill of one into the
      cell, the stored rows, `?fill=`, `[Defaults]`, a row button's Fill (all come as the field's rows) - set the record and show
      its text; typing drops it once the text is not the record's, and leaving the cell (`dropdown`, blur) shows what it holds -
      nothing when nothing was chosen - so text typed and not chosen is visibly no value and is not sent; a multi-cell paste
      empties a Dropdown cell it lands on. The rows sent hold `{ id, text }` for it; read-only (a done step's page too) the cell
      is the record's text. The one reading of a record is `page-data.ts` → `referenceOf` (the Dropdown field's too; tested in
      `tests/page-data.test.mjs`). The top-level Dropdown field is unchanged: it also sends nothing for text not chosen, but keeps
      the text in its box until the page is drawn again. A custom component gets the column with `dataType` "Reference"
      (`bpm-component.d.ts`). The canvas and Preview draw the column as such a cell with no list (no choices while designing).
      **A row's Id** (SDK 1.18, a grid written to a table - `BackEnd/CLAUDE.md` "A grid's rows to a table"): a row that comes with
      `id` (the stored rows, the page drawn again, a fill) keeps it on its `<tr data-id>` and `rows()` sends it back first under
      `ROW_ID` ("id"), never shown; a row added here, by Enter or by a paste has none (the backend gives one), a paste into a row
      keeps that row's, an emptied row is dropped with its Id; the backend replaces an Id its grid never had. A grid without
      `[RowId]` never gets one, so it sends exactly what it did. A custom component gets each row with its `id` and keeps it.
    - **Sections closed at first:** `<section data-bpm-section data-collapsible="closed">` starts folded; what the person opened
      stays open when the page is drawn again (by its `id`, else `data-bpm-id`, else its title as page.html wrote it). Every
      collapsible title says `aria-expanded`.
    - **`page.canAct`** (`bpm-page.d.ts`): the page's `canEdit` - on a task `TaskDto.canAct` and not held by `waitsFor`; true on a
      start form.
    - **A custom component on a Table field** (`component="trade-recipes"`) now stands for it (it was skipped for tables); it gets
      `field.columns` and may ask for a column's choices with the same "bpm-lookup" event (`bpm-component.d.ts`). A recipe and its
      parts (a table in a table) is such a component, the package's: the table field stays one level.
    - **`@import` of a module's stylesheet:** a page's `page.css` is linked as it is (and the designer's preview puts the whole text
      in a `<style>`, the author's part first), so an `@import` at its top works; the designer keeps it first when it saves.
- **A status's settings (2026-12-10):** Administration → Work tracking's Statuses list words each category by what it means
  (`STATUS_CATEGORIES` in `workflow-editor.ts`: to do · the start, in progress · in between, done · closes the ticket), and each row
  has a **Passive** `check-chip` and **Notify…** - its list as `assigneeChip`s, opened below the row with `<bpm-assignee-picker
  forMembers>` (the move "Who" cell's classes `workflow-who*`); saved with the list. The workflow editor marks a passive status
  ("· passive") and leaves it out of "Add status"; with `canAddStatus` (Administration always, a project's Settings for an
  administrator) "+ New status…" asks a name and a category in place (`.workflow-new-status`), the page makes it (`status-create` →
  `createStatus`) and gives it back (`addNewStatus`: it joins the workflow from any status, and Administration's Statuses list).
- **Each type its own workflow (2026-12-10):** a project's Settings open its workflows with "Workflow of each type"
  (`typeWorkflows()` in `project-settings.ts`): a row per type it uses with the project's workflows to choose from (saved at once,
  `setTypeWorkflow`), and for an independent project "+ Add workflow" (a name; `addProjectWorkflow`); each workflow's card is headed
  by its name, says which types follow it, and one none follows has "Remove workflow…" (clicked twice). A shared-setup project's are
  read only (the `setup-lock` fieldset).
- **A ticket workflow drawn and edited (owner, 2026-12-10, README "To do" 5 and 6 A):**
  `<bpm-workflow-editor>` (a project's Settings, Administration → Work tracking templates) draws the workflow above its lists
  from the same moves with `<bpm-status-flow>` (`ts/components/status-flow.ts`; its own drawing - a process's cards hold
  their buttons, here the names ride the arrows): a start circle and "Create" into the start status, each status a small
  rounded box in its category's colour (the start one ringed), each move an arrow with its name on a light ground (🔒 when
  only some may take it; a pair both ways bows apart), a move from any status an ALL tag into its status. The geometry is a
  pure module, `ts/status-flow-geometry.ts` (page test `tests/status-flow-geometry.test.mjs`): `placeBoxes` - the owner's
  places, the others by how many moves from the start, to the right of the placed ones -, `arrow`, `exit`, `startMark`,
  `allMark`. Edited there: a box dragged (or moved with the arrow keys) is placed (`status-moved`; the editor then keeps
  every box where it is drawn, and Save sends them all as `places`), its handle dragged onto another box makes a move
  (`move-add`), an arrow's end dropped on a box retargets it (`move-retarget`), an arrow or its words clicked chooses its row
  (`move-select`), right click: a move's "Change its button text", "Who may take it…", "Remove" (`move-menu`); a status's
  "New tickets start here", "Remove" (`status-menu`). A move is known by its place in the list. Styles `css/projects.css`.
  The lists stay for the keyboard. "Both ways" on a move: ticked while the way back exists (or comes from
  any status); ticking adds it, unticking removes it - two moves, nothing stored about the pair. "Who": each move's chips
  (`assigneeChip`) and "Change", which opens `<bpm-assignee-picker forMembers>` in a row under it (`WhoChoices`); sent with
  the workflow as `who` (`assigneeRequests`, the picker's one mapping).
- **Work tracking screens follow their project (2026-11-06):** `ts/live.ts` → `followProject(projectId, reload, busy)`:
  on "ticket.changed" of the project shown (and after the live connection reopened) the screen reads its data again - never
  while a field has the focus, a drag or a save is on its way (board, backlog, Tickets list, the ticket page). A file's size
  as text is `dom.ts` → `sizeText` (chat and tickets).
- **Saved filters, bulk change, board lanes, sprint reports (2026-11-06):** the Tickets list's field filters sit in one "Filter ▾"
  panel (`<details>`, its button counts the ones in use), the saved ones behind "Saved filters ▾"; the ticket page's actions are
  Watch, Vote, "+ Add" (attach, child ticket) and "⋯" (copy, move, remove) - two `<details>` menus that hide when they offer
  nothing. Tickets "Saved filters ▾" puts a saved filter's
  `query` (`TicketListQuery`, the address's own names) on the list, "Save filter…" saves it (shared, or the board's quick
  filter with `canAdmin`); ticked rows (100 at most) get a navy bar at the window's bottom - Edit fields / Change status /
  Delete, each only with `may()`, one `POST Tickets/Bulk`, the failed ones stay ticked. The board: "count · max limit" in a
  heading (amber `isOverLimit`), Group `&lanes=owner|epic|priority|parent|component` (one headings' row, a card moves only in
  its lane), quick filter pills (`quickFilters.cards`, ANDed); the list's Component filter (`&component=<id>|none`, shown while
  the project has components). `reports.html?project=&report=sprint|version|components|time|performance|flow` (2026-12-10): a
  Report select and each report's own controls in the toolbar (sprint, version, From / To, Group by, Person, a Download button
  per format the backend writes), everything chosen kept in the address; the sprint's burndown and velocity as before (no
  Sprints / Estimation: the backend's reason, the other reports still a choice away); the others drawn by `reports.ts` into
  `#report-other` as cards - a version's progress (the Releases page's `ticket-time-bar` + `release-progress`), burndown, what
  it shipped and its tickets; components open / done; the time by group; performance as a table; created against resolved,
  the cumulative flow (a band per status in its category's colour, shades for one category's several) and the cycle time
  (a dot per ticket done, the average a line) - our own SVG (`viewBox`, width 100%, `--chart-*`), the numbers in a table
  under each. The Releases page links a saved version to its report.
- **A project's features, colour and kind (2026-11-06):** `<bpm-tone-picker>` picks its colour (the backend's tones; New
  project, Settings); `projects.ts` → `hasFeature` is the one test - the screens show the backlog, sprints and points by the
  project's features. Two kinds (`isIndependent`): an independent project changes its types, workflows and fields in its
  Settings; a shared-setup project's are read only there (a strip names the setup), changed in Administration → Work
  tracking → **Setups** (saved whole); New project asks which, the list marks it "Shared setup".
- **Detailed permissions (2026-11-06):** one card body written once, `ts/components/detailed-permissions.ts` →
  `<bpm-detailed-permissions>`, given where its rules come from and go (`PermissionSource`: `own` + `read` / `write`,
  `ts/api/projectPermissions.ts`): a project's **Permissions** card in its Settings (`api/Projects/{code}/Permissions`)
  and **Default permissions** in Administration → Work tracking (`api/TicketSettings/Permissions`). Grouped rows: what it
  is, who has it (the base right in words, or the rule's targets as chips - `assignee-picker.ts` → `assigneeChip`, denied
  struck through), the source badge (Default / Company default / This project, `--perm-*`); "Change" opens
  `<bpm-assignee-picker forPermission>` in the row, "Use the default" drops the rule written at this level; each PUT
  answers the whole list. Elsewhere the screens follow `ProjectHeaderDto.allowed` (hidden, never a refusal on click):
  `<bpm-project-tabs>` and the board / backlog "+ Create ticket" `ticket.create`, the board's dragging and the Tickets
  list's status `ticket.transition`, its assignee `ticket.assign`, the backlog's dragging `ticket.schedule`, sprints
  `project.sprints` (each screen's local `may`, typed by `TicketPermission`). The shared test is `projects.ts` →
  `may(project, code)` (next to `hasFeature`): the ticket page and `<bpm-ticket-create>` ask it - edit title / description /
  fields / labels `ticket.edit`, due date `ticket.schedule`, Assignee `ticket.assign`, the status button `ticket.transition`,
  Copy and Add child `ticket.create`, Remove ticket `ticket.delete`, links `ticket.link`, watchers' list `ticket.watchers`,
  the comment box `comment.add`, Attach `file.add` (an attachment's × with `file.delete.all` or `.own` - the file carries no
  uploader), Log work `worklog.add`; a comment's and a work log's own flags (`canEdit`, `canDelete`, `canRemove`) stay.
- **Ticket details and releases (2026-11-06, P3a):** the ticket page shows its resolution while it is done (Details; "Resolved" under
  the times), start date, Flagged (⚑ in its head), fix / affects versions and components (chips + "+ Add", each list sent whole),
  Environment (rich text, the description's `drawText` / `wireText`), votes, web links under Linked tickets (a new tab,
  `noopener noreferrer`), comment reactions (`--chat-reaction-*`) and "Move…" (`MoveForm`; the answer's key goes in the address,
  as an old key's does); Remaining is set in Time tracking, and Log work opens a window (`#log-dialog`, 2026-12-10: the time,
  the day and time it was done, the remaining estimate after it - sent as the Remaining field when filled -, a note). **Releases** (`releases.html?project=`, a tab for every project):
  versions and components as cards, edited in place and saved whole by whoever administers the project (`canChange`);
  Release asks the day and where unfinished tickets go. Resolutions are a card in Administration → Work tracking.
- **Rich text (2026-11-06, the work tracking plan's P2; the backend's `RichText` is the reference):** a ticket's description and
  comments are stored in one of two forms - a document of our own, JSON `{"v":1,"blocks":[...]}` (paragraph, heading 1-3,
  bullet / number / check list, quote, code with its language, panel of a tone, divider, table ≤ 50 × 20, a picture of the
  ticket's own; inline marks b/i/s/u/code, http/https/mailto links, mentions, line breaks; 6 levels deep at most), or plain
  text (paragraphs apart by an empty line, `<@Id>` a mention: every text written before, and the backend keeps a document of
  plain paragraphs as plain text) - so every reader takes both. **`ts/rich-text.ts` is the one model:** the types, `parse`
  (with the plain fallback, the backend's `FromPlainText`), `serialize`, `isEmpty`, `mentionsOf`, `filesOf`, `plainOf`
  (words for one-line previews and the History, never the stored form), `render` (createElement + textContent only; the
  view's addresses are links; a picture the ticket no longer has is a quiet "Image removed") and `fromDom` (DOM → document
  keeping only what the format allows; pasted HTML goes through `DOMParser` first, `pasted: true` - white space collapses,
  a word processor's styles become marks). The DOM a document is drawn as (its tags and `data-mention`, `data-file`,
  `data-tone`, `data-list="check"` / `data-checked`, `data-lang`) is defined there and read by the editor. **`<bpm-rich-editor>`**
  (`ts/components/rich-editor.ts`): a contenteditable surface the browser types into (IME, every keyboard), read back with
  `fromDom`; our own toolbar (wraps on a phone) with the tools of what the caret is in (a table's rows and columns, a code
  block's language, a panel's tone, a check item's tick); Ctrl/Cmd+B/I/U/K, Markdown-like line starts, "@" with the chat's
  list (`composer.ts` → `peopleMatching` / `drawMentionMenu`); a picture pasted, dropped or picked goes through the page's
  `attach(file)` hook (the ticket page: `uploadAttachment` + `addTicketFiles`), none in Create ticket. `value` is the stored
  text in and the document out ("" when empty), "input" and "save" (Ctrl+Enter). Styles `css/rich-text.css` (`--rich-*`;
  the ticket page links it, the editor links it itself on the other pages that open Create ticket). Tests
  `tests/rich-text.test.mjs` (pure functions; `fromDom` on nodes of its own `DomNode` shape).
- **Alerts and notifications on every page (2026-10-27):** `ts/alerts.ts` (was `chat-alerts.ts`) is the one module for the
  badges (Chat's in the menu, the notifications' on the person's picture) and the browser's notifications. Notifications
  have **no page of their own** (user decision) and **live under the person's picture at the top right** (user decision
  2026-10-31, Sally; as on the phone — they left the left menu): `<bpm-user-menu>` carries the count at the picture's top
  right (`noticeBadge`, the menu's red `.nav-badge`, ringed in white; the status's dot stays bottom right), and its panel's
  first row — the amber bell (`--notice-bell`), "Notifications", the count or "All caught up" — is a button (`data-notices`,
  it announces "notices") that opens `ts/components/notice-panel.ts` → `<bpm-notices>` under the picture, over the page
  (made once by `alerts.ts`, appended to `body`): the latest first, the ones since the last look tinted, "Show older";
  opening it reads them. A new one ("notice" news) leaves a note in
  the screen's corner while the page is in front, a browser notification while it is not — never both. How a notification
  is worded (`noticeTitle`, `noticeText`, `noticeLink`) is in that component only (Moved and Changed since 2026-12-10: the text is
  the statuses or the fields). Styles in `components.css` (`.notice-*`),
  tokens `--notice-*`; its place follows the user menu's (`--topbar-height`, `--user-menu-size`). The mention styles (`.mention`, `.mention-menu`) moved from
  `chat.css` to `components.css` (the ticket page uses them too).
- **Identity and sign-in (2026-10-27; Sally):** `ts/session.ts` is the one place that knows who is signed in: the access
  token in the page's memory only (never in storage), the refresh token an HttpOnly cookie the page never sees. `main.ts`
  asks for a session before every screen (`startSession` → `POST api/Auth/Refresh`) and opens `login.html?return=` when
  there is none; the token is refreshed a minute before it expires; `http.ts` sends `Authorization: Bearer`, and on a 401
  refreshes once and sends again (never for `Auth/*`), otherwise opens the sign-in page; signing out tells the other tabs
  (`BroadcastChannel` "bpm.session"). Public screens (no session): `login.html` (`ts/screens/login.ts`: e-mail, password,
  "Keep me signed in", then the two-step or a recovery code) and `password.html?token=` (`ts/screens/password.ts`: an
  invitation or a reset; the e-mail goes to the sign-in form through `sessionStorage`, not the address) and `setup.html`
  (`ts/screens/setup.ts`, owner's decision 2026-12-10: a new installation's first administrator - name,
  e-mail and password -, then signed in and on to Home; the sign-in page opens it while `InfoDto.needsAdministrator`, its
  `GET api/Info` answer passed on to the address notice so the page asks once); styles `css/auth.css`. The user menu `ts/components/user-menu.ts` → `<bpm-user-menu>` (fixed top right on every signed-in page,
  drawn from the menu's own `MeDto`): name, e-mail, position · department, an Administrator badge — all one link to the
  **Profile** (`profile.html`, `ts/screens/profile.ts`; user decision 2026-10-29: the picture, who they are read only, Change
  password, Two-step sign-in) —; the person's status (Available / Busy / Away, `PUT api/Me/Availability`, its dot on the
  button — `dom.ts` → `withStatus`); My delegations, Sign out, Sign out everywhere. An administrator also reads "Arvord X is
  available." under who they are when the monthly installation report heard of a newer version (`MeDto.newVersion`,
  `.user-menu-update`; 2026-11-19, `BackEnd/CLAUDE.md` "The installation report") - from the menu's own answer, no request of
  its own. The account dialogs (password, two-step
  with its QR and recovery codes shown once, sign out everywhere) are one component, `ts/components/account-dialog.ts` →
  `accountDialog()`, the menu and the Profile open it. **Pictures:** `dom.ts` → `avatar(name, userId)` draws a person's
  picture over their initials when they have one (`.avatar.has-photo`); the list is `ts/api/people.ts` (one
  `GET api/People/Photos` per page, again on "person.photo"; `setMyPhoto` / `removeMyPhoto`), given to `dom.ts` by `main.ts`
  (`usePhotos`) so `dom.ts` imports no API. The Profile cuts the chosen picture to a square from its middle, 512 px at most,
  as a JPEG (a canvas: it also drops what a camera writes in a file). Pass the person's id to every avatar. Top bars leave it room (`--user-menu-reserve`; the chat and meeting
  pages start under it). Screens keep carrying `getCurrentUserId()`; the home page's user picker and `api/users.ts` are
  gone. The Organization person dialog shows their sign-in (state, "Copy sign-in link" / "Copy password reset link",
  Unlock); the Audit log's last chip is **Sign-ins**.
- **A process: its page, then "View flow" (user decision 2026-11-15):** opening a process anywhere shows its page -
  `task.html?no=<number>` or `?process=<id>` (`getProcessPage`; the backend picks the step: the caller's task, else the one it
  waits on, read only, else its last step done) - without the flow, the steps or the family; "View flow →" at the top right
  opens `instance.html`. There the drawing sits in `<bpm-zoom-view>` (− / % / + / Fit in the card's head) and is fitted on
  opening, so the whole process shows, the steps not reached too (up to `--flow-view-max-height`); the step history is the
  backend's `history` (every visit; the done ones in the order they were done, the waiting ones last), the node of a row's
  step adds who can act now, its timer and "Open task". After starting or acting the page goes to the process's page.
  **The step history's look (owner 2026-12-02: the old seven-column table took too much height - rows wrapped, "Completed"
  on every row, a Timer column of "—", two times a row, the whole assignment list after someone had acted -; the list rows
  tried that day were rejected: "The list must be in COLUMNS"; Sally):** the product's `.table` again (`table.history-table`
  in `div.history-scroll`, rows from `<template id="history-row">`), **one line a row**, only columns that say something:
  **Step** (its page `task.html?step=`, the link the keyboard reaches; a click anywhere on the row opens it, `openRowLink`) ·
  **Action** · **By** · **Timer** (only when a row has a timer: `#history-timer-head`, the cell removed otherwise; the timer
  chip `dom.ts` → `timerChip`, Home's) · **When** (right-aligned, the day and the time on every row - `dom.ts` → `listMoment`
  without a row above: "2 Dec 2026, 14:08"; the owner, 2026-12-02: a row with only "14:11" read as a missing date). Done: the action ("Started" for a start passed by itself), who took it (a
  person, the Timer, a schedule, the sub-processes), the time it was done - no "Completed" pill. Waiting: the Pending
  `<bpm-status>` + "Open task" (a link) when the viewer can act, "Waiting for <who can act now>" (delegates "(for X)",
  "(delegated)"; without anyone now the design's targets), "Since 14:11"; nobody can act: "Nobody can act" and, under it in
  red, why (`.history-note.is-error`) - the only row that takes a second line. Stopped: the Stopped pill, "The process was
  cancelled" (or "ended first"), the process's end. Nothing wraps: By takes the room the others leave and cuts with "…" (never
  narrower than `--history-by-min`, a phone `--history-by-min-phone`), the step's name and the timer stop at
  `--history-cell-max`. **The details** (who it is assigned to - the design's targets -, a waiting row's whole "Waiting for"
  list, when it opened and was done, what it waits for - `waitsFor`, sub-processes): the row's hover (`title`; a cut name or
  list shows whole above them) and **Show details** in the card's head, kept for the phone (no hover): it draws the rows again
  with a quiet line under each (`<template id="history-more">`, `tr.history-more` spanning the columns; no line between the
  pair, lit together, a click on it opens the row's step). Narrower than the columns (a phone) the table scrolls inside its
  card (the product's way for a wide table, as Tickets) - no sideways page scroll - and the details line stays in sight, as
  wide as the card (`position: sticky`, `100cqi` of the scroll box). Styles `flow.css`. Repeated visits of a step are not
  grouped.
- **Home (`index.html`, `ts/screens/home.ts`, `css/home.css`; Sally, 2026-11-15):** the header is only "Home" and Start
  new process (user: no greeting, no date, no eyebrow - nothing that is not needed); the delegations running now as one blue strip, a line each saying what it means ("You act for **X** until **Fri 27 Nov**:
  their tasks are in Waiting for me." / "**X** can act on your tasks until ...") and one "Manage delegations" link; the three
  tiles are links to their lists (`#waiting`, `#mine`); under them your work on the left (Waiting for me, My processes) and
  what you only follow on the right (You can watch, My tickets; the column goes when both are empty, `is-single`, and under
  1024 px). Every list is rows, not a table (`listRow`: the whole row opens its page, the title "**Process** · Step", the facts
  under it apart by " · ", at its end a waiting task's timer chip - amber, red when it could not act - or a process's
  `<bpm-status>`); a waiting task leads with the initiator's picture. Data unchanged (`DashboardDto`). The rows are shared
  pieces since 2026-12-02: `dom.ts` → `listRow` / `listFacts` / `timerChip` (the chip is the flow page's step history's Timer
  too), the styles `components.css` "List rows" (`ul.list-rows`, `.list-row`, `-body`, `-title`, `-meta`, `-timer`; they were
  `home.css`'s `.home-list` / `.home-row*`).
- **Administration → Business calendar (user decisions 2026-11-15, Sally):** `business-calendar.html` +
  `ts/screens/business-calendar.ts` (`ts/api/businessCalendar.ts`, `css/business-calendar.css`, tokens `--calendar-*`). Three cards:
  **Working week** - the time zone (a select of the backend's `TimeZones`), a row a day: its box (a working day or not; ticked it
  gets 09:00-18:00), its ranges as time pairs with × and "+ Add range" (several: a lunch break), its bar on the day's clock
  (`--from` / `--to` in hundredths of the day; an end of 00:00 is midnight); "Copy Monday to every working day", the week's hours
  (the backend's `WeekHours`, added up on the page only while it is being edited) and Save (the whole week, "Not saved" /
  "Saved"). **Holidays** - ‹ year ›, twelve small months (Monday first; a day's class is the backend's `CalendarDayDto.state`:
  `is-off`, `is-holiday`, `is-eve` the lower half; today ringed; a click on a day opens Add holiday on it), a legend, and the
  year's list (its days as one range, "off from" for an eve, Every year / Only these dates, Edit, Delete asking in the row with
  `.confirm-bar`); the dialog: name, first and last day (the last follows the first), "its first day is an eve: off from", repeat.
  Adding goes to the holiday's year. **Try it** - "A timer of [16] [working hours] starting [ - ] ends": the backend's
  `Try`, read on the calendar's own clock (`Intl` with its time zone); empty start = now. The week being edited stays while
  the year or the holidays change.
- **Administration → Assistant (user decisions 2026-11-07):** `assistant.html` + `ts/screens/assistant.ts` (`ts/api/assistant.ts`,
  `css/assistant.css`, tokens `--assistant-*`): a card per computer the assistant's model runs on - its state as a dot and a sentence (the
  state is the backend's, `AssistantMachineDto.state`), the on/off switch (`role="switch"`), its memory / graphics cards / disk / app and
  Ollama versions, its speed and Test, the model (the suggested ones with "Use" - greyed when they need more memory than it has -, "Another
  model from the Ollama library" by its name, the models on its disk with Remove - open, the one in use asks first and leaves the
  assistant without a model), a download's bar, "Remove computer…" (`.confirm-bar`);
  the connect card (the app's download `appUrl` through `apiUrl`, a code made on opening, Copy, New code); **a guide** (`#guide`, a folding
  card told with pictures - our own inline SVG drawings, `.fig-*` classes whose colours are tokens, the wide one scrolling in its box on a
  phone (`--assistant-figure-min`), the four setup steps as cards: what it does, what the computer needs, the setup steps, day to day, what each problem means, what is good to know - open until a
  computer is connected, user request 2026-11-07). It follows "assistant.changed" - never while a field in a card has the focus or a change is
  on its way. Sizes in GB are the page's own (`dom.ts` → `sizeText` stops at MB and serves chat and tickets).
- **The assistant (user decision 2026-10-31):** it lives **only in Chat**, nowhere else (a panel in the page's corner was built and
  removed at the user's request). `#chat-assistant` above the sections (`ChatDto.assistant`, `chat.ts` → `assistantItem`: looks
  like a direct message, a click is `POST Chat/Assistant`): listed whenever its conversation exists, on or off (owner's decision
  2026-12-04), and before that only while it is on; its dot is a person's (`ChatDto.presence` has it only while it is on). While it
  is off the conversation is read only: `#chat-unavailable` (a `.chat-bar`, the archived note's look) in the composer's place with the
  backend's sentence `ChatChannelDto.unavailable` - the composer is hidden, what was typed stays in it; a message refused because it
  went off meanwhile shows the same sentence as the page's error, the text kept. News "assistant.switched" (to everyone online when it
  goes on or off): the sidebar again, or the open assistant conversation again (`openChannel`). Its picture is our own drawing
  `FrontEnd/assistant.png` (a friendly robot of our own, user request 2026-11-07 - it replaced Sally's flow line with a spark; drawn
  from `_bmad-output/planning-artifacts/ux-designs/ux-BPM-2026-10-29-redesign/assistant-robot.svg` at 512 x 512, shown cut to a
  circle; a PNG, because the phone draws no SVG), through the people's picture list. `message-list.ts` →
  `isOneToOne` is the one test for "not a channel" (Direct or Assistant). Its answer fills in as it is written (user request
  2026-10-31): news `assistant.text` → `<bpm-message-list>.showDraft`, last in the list; the finished message replaces it
  (`clearDraft`, in `catchUp`).
- **Inside the mobile app (2026-10-28):** the app opens only the process pages (`task.html`, `data.html`) in a WebView. The one
  place for the contract is `ts/app-bridge.ts` (versioned, `BRIDGE_VERSION` = the server's `InfoService.Bridge` = the app's
  `bridge.dart`): a page is "in the app" when the app's JavaScript channel `BpmApp` exists (not by its address), and then
  `html.in-app` hides the menu, Back and the form's buttons (`layout.css`). `main.ts` draws only the screen (no user menu, alerts or
  second live connection) and tells the app the page's title; `session.ts` takes each access token from the app
  (`tokenFromApp`; never a refresh token) and hands sign-out to it; `http.ts` → `download` asks the app to download; every link
  goes to the app (`handLinksToApp`, `dom.ts` → `openRowLink` too); `task.ts` gives its action buttons to the app's bar
  (`offerActions`, "act" { id } back) and tells it "busy", "started", "acted", "failed" (409: someone else did it) instead of
  opening the flow page.
- **Language (i18n, 2026-12-06; owner: an administrator chooses it, everybody uses it; Turkish first, more later; every language
  its own file, English too):** one module, `ts/i18n.ts`, no library (README decision 7). A text is a key, `"<area>.<name>"`:
  `t("home.startProcess")`, with places `t("home.open", { count })`, and `tParts("home.actsForMe", { name: strongElement, day })`
  when a part is an element; its words are in `ts/i18n/en.ts` (the keys' one list, `TextKey`) and in every other language's file,
  `ts/i18n/tr.ts` (`Record<keyof typeof en, string>`: the compiler refuses a missing, misspelt or extra key). Each joins its parts,
  one per area - `en/core.ts` (the menu, the user menu, Home, the status pills, dom.ts' timer and error phrases, Company settings
  and the `common.*` words every screen uses), `en/run.ts` (running processes and the administration), `en/design.ts` (the
  designers), `en/work.ts` (work tracking, chat, meetings) - and `tr/` the same; a key lives in one part, and each `tr/` part is
  typed by its `en/` part. A page keeps its
  English text and marks it with its key, `data-i18n="home.title"` (an element holding only text) and `data-i18n-attr="aria-label:home.summary"`,
  which `translate()` changes. English is imported with the module; the file of the language kept in the browser (`bpm.language`)
  is loaded while `i18n.ts` itself loads (a top-level `await import()`, English for a key it would lack), so every module that uses
  `t()` - a component drawn as soon as it is defined too - runs after it; a text need not wait for anything. Dates and numbers use
  `locale()` (`LOCALES`: en-GB, tr-TR). `main.ts` → `boot()` translates the page's marked texts before anything is drawn; the menu's
  answer (`MeDto.language`) - or, without a session (sign-in, password, a page inside the phone app), `GET
  api/CompanySettings/Language` - says the company's; when it differs, it is kept and the page loads again in it (`switchTo`; a
  browser that keeps nothing stays English). Administration → **Company settings** (`company-settings.html`,
  `ts/screens/company-settings.ts`, `ts/api/companySettings.ts`; admin): the language list, Save; the page loads again in it.
  Its **Code host** card (2026-12-10): None / GitHub / GitLab / Azure DevOps, Save; chosen, the host's own steps (`HOSTS`), the
  hooks' address and the secret as read-only boxes with Copy (selected when the browser refuses), "Make a new secret" asked first in
  a `confirm-bar`, the server's problems (no address, a secret this server cannot read) under each. The ticket page's
  **Development** card (`#development-section`, hidden without any): requests with their state as a `ticket-status` chip (open
  blue, merged green, closed grey), branches, the latest commits and "And N older commits"; every link to the host in a new tab,
  `noopener noreferrer`, only `safeLink` addresses. A version's report says its development in one line.
  The menu's own items carry keys as labels and are translated (`OWN_KEYS`); a process's, a list's or a group's name is the
  company's. A person's and the company's data (names, a process's labels) are never translated. Every screen's own texts are keys
  (2026-12-06, about 2,400), the pages' `<title>` too (`<title data-i18n="title.<page>">`, the `title.*` keys of `core.ts`; a
  page's code sets the ones that change). Not keys: what the server sends (its sentences - the server says them in the company's
  language itself -, the names of processes, fields, ticket types and statuses), a new piece's "Heading" saved in page.html,
  code and names (C#, file names, "Arvord AI", Ollama, Scrum / Kanban), the duration format the backend reads ("1h 30m") and size
  units. A value the server sends as an identifier and the page shows is said through a map of keys (the Audit log's areas
  `AREAS`, its operations and sign-in kinds). A key held in data is typed `TextKey` (the menu's `key()`); a
  `<template>`'s copy is translated when cloned (`dom.ts` → `cloneRow`, the page designer's write block). Key areas keep clear
  of the code's dotted strings ("organization.html", "ticket.changed"): run's screens use `searchPage`, `organizationPage`,
  `signIn`..., work's `ticketPage`, `chatPage`... The test `tests/i18n.test.mjs`: every language has en.ts's keys with the same
  {places}, and every key a page names (`data-i18n`, `data-i18n-attr`) is one of en.ts's; the compiler checks the code's.
- **Design values live only in `css/tokens.css`** (the redesign of 2026-10-29, Sally:
  `_bmad-output/planning-artifacts/ux-designs/ux-BPM-2026-10-29-redesign/DESIGN.md`). No hard-coded colour/size in any other file, `var(--...)` is used (a script that needs a
  value reads the token, e.g. the page designer's colour input). Light theme only (`color-scheme: light`, no dark block). The
  accent orange `#FF4013` (`--color-accent`) marks the primary action (an orange pill), the chosen menu row (a light orange
  with an orange bar) and the chosen path in the designer; orange as text is `--color-accent-ink`. Process statuses are
  separate `--status-*` variables (ink on its tint, every pair ≥ 4.5:1; a pill's dot may be the brighter `-dot`). Shapes:
  buttons are pills (`.btn-primary` / `.btn-secondary` / `.btn-danger`, compact inside a `.table`), inputs 8 px, cards 12 px
  with an unfilled header and a line under it, dialogs 16 px; segmented switches (`.design-tabs`) are a rounded track with
  the chosen one a white pill. The menu (`layout.css`) is white with a line beside the page, drawn as a tree (Sally,
  2026-10-29: which item is under which must show): the single pages (Home, Chat, Projects — one page, its
  projects listed on it —, Search; Notifications moved under the person's picture on 2026-10-31), then the groups (Processes, Administration), each first-level row with its icon (`app-sidebar.ts` → `ICONS`, our own 16 px line drawings, no icon
  library) and a group's arrow at its end; a group's items inside a guide line that comes down from its icon; a group
  inside a group opens with an arrow before its name, single items beside it line up with the groups' names, its own items
  a step deeper inside their own guide line; the line drawings are `dom.ts` → `lineDrawing`. Each first-level icon has a
  colour of its own (`--nav-icon-<key>`: Home blue, Chat green, Projects violet, Search sky, Processes teal, Administration indigo; Sally 2026-10-29 —
  the menu's only colour besides the chosen row's light orange and bar). **Every page marks
  its item** (`active`): a process's own pages mark the process — `process.html`, `task.html` (its start form, its report
  by `?template=`, one of its tasks by `TaskDto.TemplateId`) and `instance.html` (`InstanceFlowDto.TemplateId`); the groups
  holding the page's item open by themselves once for it, even one closed by hand on an earlier page. A page without a top bar starts under the
  user menu's row (`--topbar-height`). A person's initials take one of six colours from their id (`dom.ts` → `avatar`,
  `--avatar-1…6`).
- **Zero runtime dependencies:** no framework, CSS library, CDN fonts/icons; the fonts are hosted in `fonts/` (`@font-face`
  in `tokens.css`): Montserrat (headings, buttons, the menu, numbers) and Open Sans (text), one variable woff2 per family
  and script (latin, latin-ext), OFL; the mobile app carries the same families as static TTF files. The canvas library
  decision was postponed;
  the home page doesn't need one. The single exception is the meeting's media library (`livekit-client`, a pinned
  version, `FrontEnd/vendor/livekit-client/`, README decision 7): only `meeting.html` loads it, through an import map, and
  only `meeting-room.ts` uses it; `main.ts` doesn't import it statically (the screen loads it with `import()`), no other
  page sees it.
- The frontend makes no decisions: routing, computation and rule logic are in the backend (`README.md` decisions 1 and
  6).
