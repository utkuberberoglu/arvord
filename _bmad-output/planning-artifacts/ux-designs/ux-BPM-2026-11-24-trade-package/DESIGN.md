---
name: Trade package pages
description: The look of the inventory and trade package's pages (Products, Production, Buying, Sales) inside the product. The package follows the product's standard - every part the product already has is used as the product draws it; the package adds only the few things listed in "What comes from the product, what the package adds".
status: draft
updated: 2026-11-24
author: Sally (UX)
sources:
  - FrontEnd/css/tokens.css
  - FrontEnd/css/components.css
  - FrontEnd/css/layout.css
  - FrontEnd/css/flow.css
  - FrontEnd/css/projects.css
  - FrontEnd/ts/dom.ts (showMenu)
  - FrontEnd/ts/screens/backlog.ts (a row's "⋯" menu)
  - _bmad-output/planning-artifacts/ux-designs/ux-BPM-2026-10-29-redesign/DESIGN.md
mockups: mockups.html
colors:
  # Menu groups: only as --row-action on the row buttons that start that group's work (the product's mechanism)
  group-products: '#00797A'      # --org-tone-6 teal
  group-production: '#6A3DE8'    # --org-tone-3 violet
  group-buying: '#3949AB'        # --org-tone-7 indigo
  group-sales: '#B4247A'         # --org-tone-5 magenta
  # States: the product's <bpm-status> tones; the package adds one (draft)
  state-draft: '#0B6E99'         # --org-tone-8 sky - a quote (the one tone the package adds)
  state-draft-bg: '#DFF0F7'
  # every other state is a product tone: pending, running, completed, cancelled (--status-*); no package pill is red (overdue)
  # Surfaces the package uses
  row-attention: 'color-mix(--status-pending-bg 55%, white)'   # the one line tint: "Short" and "Differs" are amber
typography:
  grand-total: { fontFamily: Montserrat, fontSize: 18px, fontWeight: 700, lineHeight: 26px }   # the one size the package sets
spacing:
  totals-width: 340px
components:
  state-pill: '<bpm-status data-status> (components.css), + data-status="draft"'
  where-it-is: "the product's page header (process, step, Process No., View flow →) + '.bpm-note.is-warning' (the step's sentence); the flow only on View flow"
  row-menu: '.btn-link[aria-haspopup=menu] "⋯" opening the page''s .context-menu (dom.ts showMenu)'
  closed-section: '.bpm-section.is-collapsible.is-folded + .trade-fold-summary'
  lines: '.table-field > table.table.table-editor.trade-lines'
  totals: { width: '{spacing.totals-width}', background: '--color-tint', grand: '{typography.grand-total}' }
  row-button-start: { background: 'group colour (--row-action)', ink: white }
  row-button-open: { background: white, ink: navy, border: '#C4CFDF' }
---

# Trade package pages — how they look

The mock-ups are in [mockups.html](mockups.html) (open it from this folder; it uses the product's fonts from `FrontEnd/fonts`). This
file and EXPERIENCE.md win where they differ from the mock-ups.

**The rule (owner, 2026-11-24): the package follows the product's standard and adds no second design for anything that exists.**
Steps, status pills, buttons, fields and their labels, sections, tables, lists and their opened rows, dialogs, notes, empty and error
texts, search rows, closed sections, chips, bars: wherever the product already draws something, a package page uses that same piece,
with its classes and its look, unchanged. A package rule (`.trade-*`) exists only for what the product truly has no design for, and
those are few — the table below lists every one and why nothing existing fits.

**Out of scope (owner, 2026-11-24): the product's existing searches and filters** — the quick search, the search and filter rows of the
Administration pages and of every other product screen — stay exactly as they are; this design asks for no change to any of them. The
package's own reports use the product's section and fields for their "Find" rows, as they are.

**A process's flow is drawn only on the product's View flow page** (the decision of 2026-11-15, confirmed by the owner on 2026-11-24): no
package page carries a flow drawing, a step strip or a step list.

## What comes from the product, what the package adds

| Part | The product's design (file · class) | What the package adds, and why |
|---|---|---|
| Where the process is, on its page | the task page as the product draws it: the header (process name, step, Process No., "View flow →") and the step's sentence in `.bpm-note.is-warning`; the flow drawing and the step history only on the View flow page (`instance.html`) | Nothing. The package draws no flow, no step strip and no step list. |
| Where an order is, in a list | a cell with `<bpm-status>` and the `.history-note` under it (the current step, whom it waits for); the process number links to the process's page (`tree.ts`) | Nothing (N2: the tree draws such a cell). |
| A report row opened | `<bpm-tree>` child rows in the list's own columns: an order's lines, as the reports open them today | Nothing. A warehouse's counts, another kind of row, need N13. |
| State pill | `components.css` `bpm-status[data-status]`: a dot and the word on its tint; tones running, pending, overdue, completed, cancelled | One tone, `bpm-status[data-status="draft"]` (sky): a quote — prices given, nothing ordered — is none of the product's states. |
| A quieter second line in a cell (whom it waits for; a code under a name) | `components.css` `.history-note` | Nothing. |
| Page header, step, Process No., View flow, the meta row | `layout.css` `.page-header`; `components.css` `.eyebrow`, `.process-group`; `flow.css` `.meta` | Nothing. |
| Facts that help fill a form (Ready now, reorder level) | `flow.css` `.meta` (label over value) | Nothing. |
| Fields, labels, required mark, yes/no box | `components.css` `.field`, `.field-required`, `.field.is-check`; `<bpm-field>` | Nothing. |
| Sections, grid, text, divider | `components.css` `.bpm-section`, `.bpm-section-title`, `.bpm-grid[data-columns]`, `.bpm-text`, `.bpm-divider` | Nothing. |
| A closed section | `components.css` `.bpm-section.is-collapsible.is-folded` (▸ before the title) | `.trade-fold-summary`: the title reads the section's values back, so a closed section still shows its state; the product's title has no place for it. |
| A picture | the Files field: `.files-list`, `.files-item`, "+ Add files" | Nothing. |
| A document's lines (order, receive, deliver, count, recipe parts, contacts) | the Table field: `.table-field` › `table.table.table-editor`, `.table-editor-remove`, "+ Add row" | `.trade-lines`: numbers right-aligned (N4c); a worked-out cell with the product's computed-field look (`.trade-calc`: canvas, semibold); a line that needs a look on this page tinted amber (`is-attention`) or muted when finished (`is-finished`); `.trade-unit`, a quantity's unit after its number. The table field has none of these yet (N4). |
| Totals under the lines | — | `.trade-totals`: the product has no block of worked-out sums under a table. |
| Buttons | `components.css` `.btn-primary`, `.btn-secondary`, `.btn-danger`, `.btn-link` | Nothing. |
| Row buttons | `components.css` `.tree-link`, its colour set by the page's CSS through `--row-action` (the product's own way, README "Row buttons") | The values only: the four group colours on the buttons that start work (`.tree-link[data-action]`); white with a navy word on the ones that open. |
| More actions of a row (Stock report: Count, Make, Order, Sell) | the product's "⋯" menu: a `.btn-link` "⋯" with `aria-haspopup="menu"` that opens the page's `.context-menu` under it (`components.css`; `dom.ts` → `showMenu`), as Backlog's sprint "⋯" and Chat's channel "⋯" | Nothing; its entries are the menu's plain rows (no group colour). `<bpm-tree>` does not put row buttons in it yet (N14). |
| A page's start button ("New purchase") | the right of the page header, as Home's "Start new process" (`.page-header`, `.btn-secondary`) | Nothing (N6: the product declares it). |
| The search row of a report | a report's "Find" section as reports have it today (`.bpm-section[data-columns="4"]` + fields; e.g. `PurchaseReport/Pages/Default/page.html`) | Nothing. |
| Lists, opened rows, downloads, row buttons that stay at the right | `<bpm-tree>`: `.tree-table`, `.tree-toggle`, `.tree-leaf`, `.tree-num`, `.tree-links`, `.bpm-downloads` | Nothing. |
| Small tables (received before, notes so far) | `components.css` `.table` | Nothing. |
| The step's sentence, "can't be sent" | `components.css` `.bpm-note.is-warning`, `.is-error` | Nothing. |
| Remove from use, asking first | `.bpm-divider`, `.field.is-check`, `.confirm-bar` | Nothing. |
| A dialog (a warehouse) | `components.css` `.dialog` › `.form` with its `h3` | Nothing. |
| Empty, loading, error | `.empty`, `.bpm-note.is-error` | Nothing (N5: each list's own words). |
| Serial numbers on a delivery line | `projects.css` `.ticket-chips`, `.ticket-label.is-part` (a chip with its ×) | Nothing. |
| Progress of an order made in runs | `projects.css` `.release-progress` + `.ticket-time-bar` | Nothing. |
| A person's picture, a "Default" mark | `components.css` `.avatar[data-tone]`, `.report-chip` | Nothing. |

So the package's own stylesheet (EXPERIENCE.md N1) holds only: the draft tone, the closed section's summary, the lines' additions
(`.trade-lines`, `.trade-calc`, `.trade-unit`), the totals and the row buttons' colour values. Gone, because the product has them: the
package's step strip, its state pill with glyphs, the group-colour band, the identity panel, the facts row, the log, the find panel,
the remove block, the progress bar, the serial chips.

## Brand & Style

Plain, quiet and coloured only where colour carries meaning. The package is part of the product, not a second product: it uses the
product's shell, its type, its buttons, its fields and its tokens as they are — the calm, plain look of the product's 2026-10-29
redesign: one orange for the main action, white surfaces on a pale canvas, quiet tables with small headings, colour only where it
tells something. On top of that the package adds only a small vocabulary:

- **A state is the product's pill**, with the package's words (below).
- **Where it is**, on an order page, is what the product's task page already says — its header names the process, the step and the
  number, with "View flow →" for the drawing — plus one sentence of whose step it is and what it asks. In a list it is one column: the
  pill, then the step and whom it waits for.
- **Three page shapes**: the order (Buy, Sale; Produce and Count use parts of it), the record (Item, Company, the Warehouse dialog),
  the list (every report).
- **Quiet when normal.** Nothing is coloured when things are as they should be. A pill always means "look here".

No filler: no greeting, no decorative date, no eyebrow of our own (the eyebrow on the task page is the product's — the process's
name), no ornamental title. Every line on a page either asks for something or answers a question the person has there.

## Colors

### The states (one set for the whole package, on the product's pill)

| State | Tone | Contrast | Means | Words used |
|---|---|---|---|---|
| draft | sky `#0B6E99` on `#DFF0F7` (`--org-tone-8`) — the one tone the package adds | 4.84:1 | Prices asked or given; nothing ordered yet | Quote · Quote, valid until … |
| waiting | the product's `pending` | 5.40:1 | A person must decide before it goes on | Waiting for approval · Sent back · Sent back for recount |
| open | the product's `running` | 5.61:1 | Under way, nothing of it done | Ordered · In production · Running · On order |
| part | the product's `running` | 5.61:1 | Under way, some of it done | Received in part · Delivered in part · Made in part · In part |
| done | the product's `completed` | 5.54:1 | Finished as wanted | Received · Delivered · Made · Closed · Approved · Default |
| stopped | the product's `cancelled` | 6.69:1 | Ended without effect | Rejected · Cancelled · Expired · Removed from use · Left |
| warning | the product's `pending` | 5.40:1 | Look at it: something is missing or about to be | Short 2 (a stock item, a part, a sale or delivery line) · Low · Ends in 4 days · Differs |

Rules:
- **Amber** asks a person to act or look; **blue** is under way; **green** is finished as wanted; **slate** ended without effect;
  **sky** only for a quote. **"Short" is always amber, never red** (owner, 2026-11-24) — on Stock report, Reorder suggestions, Produce's
  parts, sale and delivery lines. No package pill is red: the one red is the product's error note when Produce can't be sent.
- The pill is the product's: a dot and the word. States that share a tone (waiting and warning, open and part) differ by their words,
  as the product's own states do; the word is always there, so colour is never the only sign.
- **Whole-line tint** only where the line is work on this very page, always amber (`row-attention` + a 3 px amber edge): a count line
  that differs, a part that is short (Produce also can't be sent — the product's red note under the parts says so), a sale or delivery
  line that is short (it stops nothing). A finished line on a receive or deliver step is muted text. Report lists never tint rows: the
  pill says it.
- The product's process statuses (`bpm-status`, Process monitor, Home) are the same pill and mean the same things.

### Menu groups

| Group | Token | White on it | Used for |
|---|---|---|---|
| Products | teal `--org-tone-6` `#00797A` | 5.23:1 | Count button |
| Production | violet `--org-tone-3` `#6A3DE8` | 6.09:1 | Make button |
| Buying | indigo `--org-tone-7` `#3949AB` | 7.73:1 | Order button |
| Sales | magenta `--org-tone-5` `#B4247A` | 6.04:1 | Sell button |

A group colour is never a state and never fills a pill. It appears in one place only: the **row buttons that start that group's
work**, set the product's way (`--row-action` in the page's CSS) — so "Order" is the Buying indigo on every list (kept, owner
2026-11-24). Where a row's start buttons sit in the product's "⋯" menu (Stock report), they are the menu's plain entries and carry no
colour; Sell appears only there today, so the Sales magenta waits for a Sell button outside a menu. Buttons that only
open something (Edit, History, Add note, Sales, Purchases) are white with a navy word and the product's input line `#C4CFDF` (13.8:1).
The colours come from the product's organization tones and stay clear of the state hues.

### Everything else

The product's own: navy text `#0D2E4E`, body `#181818`, muted `#666666` (5.74:1 on white), lines `#E2E6EA` / `#C4CFDF`, canvas
`#F8FAFE`, surface white, the orange primary button `#FF4013` (the product's decision of 2026-10-29), cobalt links `#004FD6`. A
worked-out value in a line has the product's computed-field look (canvas, semibold); the totals sit on the navy's 4% tint
(`--color-tint`).

## Typography

The product's two families and sizes, nothing new. Montserrat for the page title, section titles, column heads, buttons and the grand
total (18/26 bold, the one size the package sets); Open Sans for everything else. All numbers use tabular figures.

## Layout & Spacing

The product's 8-point steps (4, 8, 16, 24, 40). A package page sits inside the task page's card (24 px padding) as the product's
`.bpm-page-root` column with 24 px between blocks. Grids are the product's `data-columns` 2–4; at 720 px and under they stack (the
product's rule; the phone app's web view gets the same).

### The order (Buy, Sale; Produce and Count use A, B and D)

1. **A · Whose step it is** — the product's warning note with one sentence of whose step it is and what it asks, first in the card. The
   product's header above it already names the process, the step and its number; "View flow →" there opens the drawing. No flow on
   the page.
2. **B · This step's work** — only where the step has work of its own (receive, deliver, count, the runs): the lines to fill.
3. **C · The order** — the party (Supplier or Customer, 2 columns wide) and the currency; one closed "More details" / "Delivery and
   terms" section; the lines; the totals right-aligned under them (340 px). On receive and deliver the lines and prices fold into
   "Order lines and prices".
4. **D · Your decision** — the reason box, last, right above the product's action buttons: on an approval (required to send back or
   reject) and on receive and deliver steps (required to close with something still to come).

### The record (Item, Company; the Warehouse dialog)

1. **What it is** — a section of the fields typed every time (Item: code, name, unit, for sale, then its picture as the product's
   Files field; Company: code, name, owner, phone, e-mail, customer, supplier).
2. **Closed sections** — the product's collapsible sections, closed, each title followed by its summary: the section's own values read
   back in one muted line, so a closed section still shows its state.
3. **Remove from use** — last, under the product's divider, with the product's confirm bar when ticked.

### The list (every report)

1. **Find** — the report's own "Find" section, in the product's section and fields: what to look for first, at most four fields (a
   "Period" choice — Last 30 days, Last 3 months, This year, All time, Custom — instead of two date boxes; Custom shows From and To
   under it). The page's start button ("New …", secondary) sits at the right of the page header.
2. **The list** — the product's `<bpm-tree>`: dense rows, quiet heads, the downloads above it, the row buttons in a column that sticks
   to the right edge (on Stock report Edit and History stay, Count, Make, Order and Sell go behind the product's "⋯" menu). An order's list has
   one **Where it is** column, as text: the state pill and, under it, the product's `history-note` with the current step and whom it
   waits for; the process number links to the process's page. ▸ opens one kind of row per list: an order's lines in the list's own
   columns, as the reports do today (never its steps); a warehouse's counts, another kind of row, open one row across the columns
   holding a small table with its own headings (N13).

## Elevation & Depth

Flat, as the product: borders, not shadows. Cards keep the product's `--shadow-1`; dialogs `--shadow-modal` over the navy scrim.
The package adds no shadow.

## Shapes

The product's: pills for buttons and states (9999 px), 8 px inputs, 6 px small controls, row buttons and the pop-up menu, 12 px
cards, 16 px dialogs.

## Components

- **State pill**: the product's `<bpm-status data-status>` with the package's words; `data-status="draft"` for a quote. In a list cell
  it may carry the product's `history-note` under it — "Approve · waits for Priya Nair".
- **Where it is**: on a process's page, the product's header (process name, step, Process No., "View flow →") and the step's sentence
  in the product's warning note; in a list, the pill with the step and whom it waits for under it. The flow drawing and the step
  history are the View flow page's alone.
- **Lines**: the product's Table field with the package's `.trade-lines` additions (see the table above). The item cell is the name
  over the code in the product's `history-note`.
- **Totals** (`.trade-totals`): on the navy's 4% tint, label left muted, value right; Lines, Discount (signed), Net, Tax (left out
  when the company has no tax in use and no line has one), then Total in
  Montserrat 18 bold with the currency code before it, over a line.
- **Closed section**: the product's collapsible section + `.trade-fold-summary` after its title.
- **Row buttons**: the product's `.tree-link`, coloured by the page CSS (`--row-action`): filled in the group's colour to start work
  (Count, Order, Make, Sell), white with a navy word to open (Edit, History, Add note, Sales, Purchases). Stock report keeps Edit and
  History on the row and puts Count, Make, Order and Sell (whichever apply) behind the product's "⋯" menu, as its plain entries.
- Product pieces used as they are: everything else in the table above.

## Do's and Don'ts

Do:
- Use the product's piece wherever one exists — its classes, its look, its words — and add a `.trade-*` rule only for what has none.
- Put the word in every state pill, every time.
- Keep a page's first view to what is typed every time; fold the rest with a summary in the title.
- Right-align numbers with tabular figures; show units and currency codes.
- Keep the group colour to the start buttons.

Don't:
- Draw a second version of a product piece: a step strip, a pill, a panel, a badge, a menu or a bar of the package's own.
- Put a flow drawing, a step strip or a step list on a package page or in a list row: the flow is the View flow page's.
- Ask the product to change its existing searches or filters.
- Colour a normal state, a group header or a whole list row in a report.
- Use the group colours for states, or a state colour for decoration.
- Draw an in-page tab bar, group headers in lists, dashed lines for paths, or a full-height handle strip (all rejected earlier).
- Restyle a product component for the package: the package's few rules are its own classes (`.trade-*`), scoped under `.bpm-page-root`.
- Use a dark background or a dark-mode block: light only, `color-scheme: light`.
- Show another company's or product's name or mark anywhere, or a hand-drawn figure.
