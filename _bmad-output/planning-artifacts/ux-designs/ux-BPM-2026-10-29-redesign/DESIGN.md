# BPM web — redesign (Sally, 2026-10-29)

The user's brief: a radical change of the **look** — palette, type, shapes, styles — taken from creatio.com's home page
("its colour palette, its orange"), with one reference product per area. **No feature is removed and nothing moves**: the
flow designer's cards, their action tabs, the code row (On enter / On exit), the path's "If", the watcher and timer tabs
stay exactly where they are; only how they look changes. Web first, the phone after it.

## Where it comes from

| Area | Reference | What we take |
|---|---|---|
| Palette, type, buttons | **Creatio** (home page) | its orange-red, its deep navy, its vivid blue; Montserrat headings, Open Sans text; pill buttons |
| Shell: menu, top bar | **Linear** | a light, quiet sidebar; compact rows; the page's title and its actions in one bar; borders, not shadows |
| Flow designer | **Creatio** | a dotted canvas; white step cards with a colour strip by kind; paths in a soft blue-grey, the chosen one in orange |
| Flows and approvals (process flow, task page) | **Pipefy** | phases as coloured chips; one strong status per step; the form in a calm white card |
| Home, reports | **Monday** | big numbers on tiles with a colour bar; bold status cells in lists |
| Tasks, tickets, people (board, backlog, organization) | **Linear + ClickUp** | dense rows, priority and status as small coloured marks, avatars everywhere |
| Company and contact pages (process pages, lists) | **Attio** | clean record tables: a bold first column, quiet headers, chips for links |

Measured from creatio.com (its stylesheets): orange `#FF4013` (hover `#FF2A0B`), navy `#0D2E4E`, blue `#004FD6` (hover
`#0036C6`), text `#181818`, greys `#757575` / `#666666`, lines `#E2E6EA` / `#C4CFDF`, page `#F8FAFE`, tints `#FFE8E3`
(orange) and `#E0EAFA` (blue); Montserrat 500 on pill buttons (`border-radius: 1000px`), Open Sans 14 / 1.5 for text.

## Colours (tokens.css)

Light theme only. Every value lives in `css/tokens.css`; the names stay (screens keep working), the values change.

| Token | Now | New | Use |
|---|---|---|---|
| `--color-accent` | `#f37023` | **`#FF4013`** | the primary button, the chosen menu row's mark, the chosen path, focus |
| `--color-accent-hover` | `#e85d04` | `#E5340A` | |
| `--color-accent-press` | — | `#C42A05` | pressed |
| `--color-accent-soft` | `#ffdbcc` | `#FFE8E3` | drop targets, the chosen row's tint |
| `--color-accent-ink` | — | `#C42A05` | orange **text** (eyebrows, small labels): 5.7:1 on white |
| `--color-primary` | `#0e1f3d` | **`#0D2E4E`** | headings, the organization's departments, dark marks |
| `--color-cobalt` | `#1e3a8a` | **`#004FD6`** | links, "running", technical marks (the designer's paths and ports) |
| `--color-cobalt-soft` | — | `#E0EAFA` | its tint |
| `--color-canvas` | `#eff3f9` | `#F8FAFE` | the page |
| `--color-surface` | `#ffffff` | `#FFFFFF` | cards, tables, forms, the menu |
| `--color-border` | `#e2e8f0` | `#E2E6EA` | lines |
| `--color-border-hover` | `#cbd5e1` | `#C4CFDF` | stronger lines, a path not taken |
| `--color-text` | `#0e1f3d` | `#0D2E4E` | headings |
| `--color-text-body` | `#334155` | `#181818` | text |
| `--color-text-muted` | `#5a6b82` | `#666666` | secondary text (5.5:1 on the page) |
| `--color-error` | `#ba1a1a` | `#C41010` | |

Statuses — one meaning everywhere, ink on its tint, every pair at least 4.5:1:

| Status | Ink | Tint |
|---|---|---|
| Running / info | `#004FD6` | `#E0EAFA` |
| Pending / waiting | `#9A4F00` (dot `#FF8800`) | `#FFF1DC` |
| Overdue / stuck / error | `#C41010` | `#FDE4E4` |
| Completed / success | `#087000` (dot `#22AC14`) | `#E4F5E1` |
| Cancelled / neutral | `#475569` | `#EEF1F5` |
| Epic, "decided by the process" (violet) | `#5B2FD6` | `#EEE8FD` |

**The one open choice (decided 2026-10-29: A, `#FF4013`):** white on Creatio's `#FF4013` is 3.5:1 — the site's own button, but under the 4.5:1 a small label
should have. **A (Creatio exact):** `#FF4013` fills, labels 14 px semibold. **B (readable):** `#D92D06` fills (4.85:1), the
same family a little deeper. The mockup shows both side by side; A is drawn everywhere else.

## Type

Self-hosted (`fonts/`, OFL; latin + latin-ext — Turkish letters included), no CDN, one variable file per family:

- **Montserrat** (400–700) — headings, buttons, the menu, tabs, numbers on tiles. Page title 28 / 36 bold; section 18 / 26
  semibold; card title 15 / 22 semibold; eyebrow 11 / 16 bold, uppercase, 0.08 em, orange ink.
- **Open Sans** (400–700) — everything else. Body 14 / 22; small 13 / 20; label 12 / 16 semibold.
- Numbers in tables and tiles: tabular figures.

## Shapes and depth

- Buttons: **pills** (`9999px`), 36 high (compact 30), Montserrat 600 14 px, padding 0 20. Primary: orange fill, white
  text. Secondary: white, 1 px `#C4CFDF`, navy text; hover the line goes navy. Quiet: text only, blue. Danger: white with
  red line and red text; filled red only for the last confirmation.
- Inputs: 8 px corners, 1 px `#C4CFDF`, 40 high; focus: 2 px orange ring outside, line navy.
- Cards: 12 px corners, 1 px `#E2E6EA`, shadow `0 1px 2px rgba(13,46,78,.06)`; a card's header has no fill — a 1 px line
  under it (Linear), its title Montserrat 15 semibold.
- Chips and status pills: full round, 22 high, a 6 px dot + the word (sentence case, not capitals).
- Dialogs: 16 px corners, shadow `0 24px 64px -12px rgba(13,46,78,.28)`, scrim navy at 45 %.
- Avatars: round; a picture when there is one.

## The shell (Linear)

- **Menu:** white, 240 wide, a 1 px line on its right (no navy gradient). The product's mark on top. Rows 32 high, 13 px
  Montserrat medium, navy; hover a light grey; the chosen row: a very light orange fill and a 3 px orange bar on its left,
  navy bold text. Groups (Processes, Projects, Administration) as quiet uppercase headers with their arrow. Badges stay
  (red count).
- **Top bar:** white, 56 high, a 1 px line under it; "← Back" on the left in blue; the user menu on the right — the avatar
  with its picture and status dot.
- **Page:** the eyebrow (orange ink) over the page title; the page's main action on the right as the one orange pill.

## Screen by screen (what changes in the look; nothing in the features)

- **Home (Monday):** the three tiles with a 4 px colour bar on top (waiting amber, running blue, completed green), the
  number 32 px Montserrat bold; the lists as clean tables with status pills. **2026-11-15 (Sally, user request):** the
  header is only "Home" and its action (a greeting and the day were tried and removed: not needed), the delegations are one blue strip that says what they mean, the tiles
  link to their lists, the page is two columns - your work, what you follow - and every list is rows (title "Process · Step",
  facts under it, a timer chip or status pill at the end): a table was cramped in the narrower column
  (`FrontEnd/CLAUDE.md` "Home").
- **Flow designer (Creatio):** canvas `#F8FAFE` with a 16 px dot grid; step cards white, 12 px corners, a 4 px colour strip on
  the left by kind (Start orange, Task blue, Condition violet); action tabs as small pills on the right edge (where they
  are now); paths 2 px `#8095B3`, the selected one orange; "⚡ On enter / On exit" row and the 👁 / ⏱ tabs stay where they
  are, restyled as pills; the "If" button stays on the path.
- **Process flow and task page (Pipefy):** step states as strong chips (completed green, waiting amber, stuck red, not
  reached grey dashed); the taken path green-blue; the form in one white card with 8 px fields; the action bar's first
  action the orange pill.
- **Process monitor, search, audit (Linear):** dense tables, 44 px rows, quiet uppercase headers, hover tint, chips.
- **Board, backlog, ticket (Linear + ClickUp):** columns on a light grey, cards white with 10 px corners, the key in muted
  mono, priority as a small coloured mark, the assignee's picture; status category colours as today (to do grey, in
  progress blue, done green).
- **Organization:** departments navy `#0D2E4E` headers (as now, the new navy), positions blue-tinted, people plain; the
  administrator's mark unchanged.
- **Chat and meetings:** messages flat (as now), the sidebar white with the chosen conversation's light orange; the
  meeting stage stays light.
- **Process pages (forms, reports, lists — Attio):** fields 8 px, lists as record tables, row buttons as small pills.
- **Sign-in, password, profile:** the card centred on the page, the orange pill.

## How it is built

1. `tokens.css`: the new values (names unchanged; a few added: `--color-accent-press`, `--color-accent-ink`,
   `--color-cobalt-soft`), the two `@font-face` families.
2. `base.css`, `layout.css` (the menu, the top bar — the 7 white-on-navy values go), `components.css` (buttons, inputs, cards,
   tables, chips, dialogs) — the shared pieces every screen uses.
3. Each area's own sheet (`flow.css`, `designer.css`, `page-designer.css`, `projects.css`, `chat.css`, `meeting.css`,
   `organization.css`, `auth.css`) for what is particular to it.
4. Every page checked in the browser, light theme only, before the phone.

## Built on the web (2026-10-29)

What the user added while it was being built, and what changed on the way:

- **Pre-work / Post-work** (user: "what pre-work and post-work are should be clear at a glance"): the step's code buttons say
  **Pre-work** (left — runs when a process arrives at the step, before anyone acts) and **Post-work** (right — runs when the
  step is done, whatever the action, before the next step opens); their hover says the same with the state. Same places,
  same three looks (filled = runs, dashed = written, grey = none), now pills; the step panel's Code rows and the confirmation
  dialog use the same words. The code keeps `On<Step>Enter` / `On<Step>Exit`.
- **Ticket tracking in colour** (user: "colour the Jira part"): a board column has a top line, a dot and its name in its
  category's colour (to do grey-blue, in progress blue, done green), its count in a small white pill; a card keeps its edge
  in its status's colour; a ticket type has a coloured square (standard blue ✓, sub-task teal ↳, epic violet ⚡); the key in
  a monospace; status chips are pills with a dot; the priority is three bars and its name on a tint from red to grey by its
  place in the company's list (`PriorityLevel`, derived from `SortOrder` in the backend — three priorities give red, amber,
  grey); the project's code is an orange chip.
- **People in colour:** a person's initials take one of six colours, always the same for the same person (from their id).
- **The menu:** the single pages first (Home, Chat, Projects, Search — Notifications moved under the person's picture at
  the top right on 2026-10-31, the count on the picture and the first row of its menu, as on the phone; Projects became one page like Chat,
  its projects listed on it and no longer each in the menu: user decision), then the groups — Search between two group
  headers read as one of Projects' items. **Then a tree** (user: "who is whose sub-group does not show"): the uppercase
  group headers sat at the same edge as their items, and a group inside a group (Products) looked like a single process
  (Leave Request2). Now every first-level row has a 16 px line icon (home, bell, speech bubble, magnifier, two linked
  boxes, a board, a shield) and a group its arrow at the end; a group's items sit inside a thin guide line coming down from
  its icon; a group inside a group opens with an arrow before its name (bold), the single items beside it line up with the
  groups' names, and its own items go a step deeper inside their own guide line. The arrows turn down when open. Then
  colour, in the icons only (user: "still colourless; maybe colour only the icons"): each first-level icon in a colour of
  its own, the organization chart's palette — Home blue, Chat green (the amber bell went with Notifications to the user menu), Projects violet, Search sky,
  Processes teal, Administration indigo — the text stays navy, the chosen row keeps its light orange and bar.
- **The top of a page:** a page without a top bar starts under the user menu's row (56 px), so its header and main action
  never run into the avatar.
- **Tables:** a button in a row is the compact pill (30 px), rows stay dense.
- **The organization chart in colour** (user: "the vivid palettes there too"; Monday's coloured groups): every division —
  a top department under the root — has its own vivid colour (blue, amber, violet, green, magenta, teal, indigo, sky; warm
  and cool alternate; more than eight take them again), its sub-departments the same. A department box is white with an
  edge in a light shade of it and its band in the colour (white text); a position's head is the tint with its name in the
  colour; the lines inside a box are the colour too; people show with their picture or their coloured initials; the root
  stays navy. After a look (user): the connector lines 2 px and darker (1 px was too thin), the background plain — no
  dots; the flow designer's canvas plain too.
- **The Organization page's lists** (Departments, Positions, People; user: "it looks different, out of tune with the page"),
  behaviour unchanged: a section's head has the menu's turning arrow, its swatch, the title in Montserrat, the count in a
  pill and "+ Add" as a small blue pill, and an open section's head stays on top while its list scrolls; the rows are
  rounded items like the menu's, a mark first (a department's square in its division's colour, a position's lighter one,
  a person's picture), then the name over where it sits, Edit / Delete small and quiet until the row is under the pointer
  (Delete turns red there); a row outside the chart stays slate with a dashed edge. The lists: a strip in the division's colour on department and position rows,
  pictures on people rows. What a colour means is unchanged: a band = department, a tinted head = position, plain = person,
  slate dashed = not in the chart.
- The old web font (Plus Jakarta Sans) left `FrontEnd/fonts/`; the phone keeps its own copy until its redesign.
