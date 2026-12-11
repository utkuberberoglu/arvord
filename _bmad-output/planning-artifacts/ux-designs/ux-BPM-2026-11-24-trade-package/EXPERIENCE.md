---
name: Trade package pages
description: How the inventory and trade package's pages behave — which page is for what, which page opens which, what a person sees first, the one main action, the states — plus what the product would need, the owner's decisions and the one question still open.
status: draft
updated: 2026-11-24
author: Sally (UX)
design: DESIGN.md
mockups: mockups.html
sources:
  - FrontEnd/CLAUDE.md (pages, <bpm-tree>, <bpm-diagram>, a process's page, tokens)
  - BackEnd/CLAUDE.md (the inventory and trade package, row buttons, reports, background processes)
  - BackEnd/App.Processes/*/Pages/Default/page.html|css|js (the pages as they are today)
  - db/package-inventory.sql (the processes, steps, actions and fields today)
---

# Trade package pages — how they behave

## Foundation

- **Where it runs:** inside the product's task page (`task.html`): the product draws the header (process name, step, Process No.,
  View flow →), the meta row (Started by, Opened, Timer), the card and the action buttons; the package draws only the page inside
  (`page.html` + `page.css` + `page.js` per page, `<bpm-field>`, `<bpm-tree>`). Reports open the same way with Refresh instead of
  actions. The same pages open in the phone app's web view.
- **Visual identity:** DESIGN.md. The package follows the product's standard (owner, 2026-11-24): every part the product already
  has — steps, pills, buttons, fields, sections, tables, lists, dialogs, notes — is the product's, unchanged; the few `.trade-*`
  additions are listed in DESIGN.md's table "What comes from the product, what the package adds".
- **The aim (owner, 2026-11-24):** a customer understands what a page is and what state things are in by looking, and is never
  confused. Splitting a page is a means, not a rule: a page splits where two things compete for attention, and stays together where
  that is plainly simpler — then one part is clearly primary.
- **No decisions in the browser:** every number, state, "waits for" and suggestion is worked out by the process's C# code (commands,
  computed fields, lookups) or the product; `page.js` only draws, folds, refreshes and opens dialogs.
- **The flow is View flow's alone (owner, 2026-11-24, keeping the decision of 2026-11-15):** a process page keeps what the product gives
  it — the header with the process number and "View flow →", and one sentence of whose step it is and what it asks. No package page
  and no list row draws the flow or the steps.
- **Out of scope:** the product's existing searches and filters (the quick search, the search and filter rows of Administration and of
  every other product screen) stay exactly as they are; nothing here asks the product to change them. The package's own reports use
  the product's section and fields for their Find rows.

## Information Architecture

### The menu (stays at 12 items)

| Group | Today | After |
|---|---|---|
| Products | Item · Stock report | Item · Stock report · **Warehouses** (new) |
| Production | Produce · Production report | Produce · Production report |
| Buying | Quote · Add note to a quote · Buy · Prices · Purchase report | Buy · Purchase report · Prices · **Reorder suggestions** (new) |
| Sales | Sale · Sales report · Companies | Sale · Sales report · Companies |

Quote and Add note to a quote leave the menu: Prices opens them already filled (New price, Add note). Count stays out of the menu, as
today. Company (new, the form taken off Companies) and Item history (new) open only from a row. Accepted by the owner (Decided 3, 4, 5
and 15).

### Every page: what a person comes to do, and what opens it

| Page | Kind | Comes to | Opened from | Opens |
|---|---|---|---|---|
| Item | do | add an item or change one | menu (new); Stock report → New item, Edit | — |
| Stock report | see | find an item: how much is ready, where, low or short; ▸ what it is made of | menu | Item (New item, Edit), Item history (History); in the row's "⋯" menu: Count (Count), Produce (Make), Buy (Order), Sale (Sell) |
| Item history | see | every receipt, delivery, production and count of one item, with what was ready after each | Stock report → History | each movement's process (its No.) |
| Warehouses | see + edit | see the warehouses and their counts; change one in a dialog | menu | the dialog (New warehouse, Edit), Count (Count), a count's page (its No.) |
| Count | do | count shelves and send; approve or send back | Warehouses → Count (whole warehouse), Stock report → Count (one item) | — |
| Produce | do | order a product to be made; then record runs, Done or Cancel | menu; Production report → New order; Stock report / Reorder suggestions → Make | Buy (a short part's "Order …") |
| Production report | see | follow production orders: where each is, who it waits for; ▸ the parts set aside for an unfinished one | menu | the order's page (No.), Produce (New order) |
| Buy | do | quote, order, approval, receiving of one purchase | menu; Purchase report → New purchase; Stock report / Prices / Reorder suggestions → Order; Produce → Order … | — |
| Purchase report | see | follow purchases: where each is, who it waits for; ▸ its lines | menu; Companies → Purchases (filtered) | the purchase's page (No.), Buy (New purchase) |
| Prices | see | compare suppliers' prices; ▸ a price's notes | menu | Quote (New price), Add note to a quote (Add note), Buy (Order) |
| Quote | do | write down a supplier's prices (the same store Buy's quote step writes) | Prices → New price | — |
| Add note to a quote | do | note on a price, or take it out of use | Prices → Add note | — |
| Reorder suggestions | see | what is at or below its reorder level, and order it | menu | Buy (Order), Produce (Make) |
| Sale | do | quote, order, approval, delivery of one sale | menu; Sales report → New sale; Stock report → Sell | — |
| Sales report | see | follow sales: where each is, who it waits for; ▸ its lines | menu; Companies → Sales (filtered) | the sale's page (No.), Sale (New sale) |
| Companies | see | find a customer or supplier | menu | Company (New company, Edit), Sales report / Purchase report (Sales, Purchases) |
| Company | do | change a company: who it is, contacts, addresses, terms | Companies → New company, Edit | — |

Every row button and "New …" button opens its page already filled from the row (the product's `task.html?template=&fill=`); only the
people who may start the target see it (the product's rule).

### Split or kept together — one reason each

- **Companies split into Companies (list) and Company (form):** the form, the list and the company's orders on one page competed
  for attention and the page did not say what it was for.
- **A company's orders leave the company:** Sales report and Purchase report already list orders with their state; the row buttons
  Sales / Purchases open them filtered, so the orders have one home.
- **Item keeps its rare groups on the same page, closed:** they are the same item saved with one Save; a second page would need a
  second save and a place to remember — closed sections with a summary are simpler.
- **Item loses its Structure diagram:** a report under a form made the page ask "am I editing or looking?"; the structure has its
  home on Stock report.
- **Production report loses its Structure section:** the list and a diagram filled by a button were two pages in one; an order's
  parts are on the order's page.
- **Warehouses keeps the list and its form together (in a dialog):** four fields over a short list — a separate page would add a
  click and a page for nothing; the list is primary, the dialog appears only on New / Edit.
- **A warehouse's counts sit under its row (▸):** a count belongs to one warehouse; a separate counts list would be a menu item
  for a handful of rows.
- **Buy and Sale stay one page per order (all steps):** the steps are one piece of work; the page shows the step's own work first
  and folds the rest.
- **Receiving and delivery keep the earlier receipts and deliveries on the page:** they are this order's own history and answer
  "what came already?" while typing what came today.
- **Produce keeps the parts check under the order fields:** it is a read-only summary that helps choose the quantity and the
  alternate — it belongs to filling the form.
- **Add note to a quote shows the price and its earlier notes:** read-only help for writing the note.
- **Item history is its own page, not part of Stock report:** a second list on the stock page would compete with the first.
- **Quote and Add note to a quote leave the menu:** both are about a price that Prices already shows; opened from there they come
  filled and need no searching.
- **Reorder suggestions is its own page, not a Stock report filter:** it has other columns (on order, suggested, supplier) and a
  different person (the buyer) using it daily.

### One home for each view

- **An item's structure (what it is made of, with stock):** Stock report, a row opened — each part a row with its own numbers and its
  own ▸. That is where people ask "can we make it, what is missing"; the numbers live there already. The Item page keeps only the
  recipe's lines to edit (input, not a view). The Production report's item mode goes.
- **An order's structure (what one production order took):** the order's own page, "Parts taken for this order" — fixed when the
  order was sent (`ProductionItemPart`). While the order is not finished its Production report row opens onto the same parts, as the
  report does today. The Production report's diagram goes.
- **Where an order is:** its row in its report (pill + current step + whom it waits for, as text) and its own page (the product's
  header and the step's sentence). Its flow and step history: the product's View flow page only.
- **A warehouse's counts:** under its row on Warehouses.
- `<bpm-diagram>` is then used by no package page (it stays a product piece for anyone).

## Voice and Tone

- English, plain, short; sentence case. The person is "you" in the step's sentence ("Your step: …"); others by name.
- The product's words: **process**, **Process No.**, **Started by**; never "request". The package's own: Quote, Order, Approval,
  Receiving / Delivery, Closed; Ready, Embedded, Reserved, Total; Low, Short; In part.
- A state is said the same way everywhere (DESIGN.md table). "Waits for" + names, not roles, when the backend knows the people;
  a role or position when nobody is known yet.
- Empty lists say what they list and what to change ("No purchases match. Change the supplier, the item or Show above."); errors
  say what failed and offer Try again.
- No filler: no greetings, no decorative dates, no eyebrows of our own, no ornamental titles.

## Component Patterns

- **Where it is (order pages):** what the product's task page gives every process — the header (process name, step, Process No.,
  "View flow →") — and, first in the card, the step's sentence in the product's warning note, written for the person who acts ("Your
  step: …"); a reader who cannot act sees the product's own note of whom it waits for (see N3, N10). After a "Send back", the sentence
  is the approver's reason, quoted, with who and when. No flow drawing and no step display of any kind on the page: "View flow →" opens
  the product's flow page with the drawing and the step history.
- **Closed sections:** the product's collapsible section; `page.js` folds them on first draw and remembers what the person opened while
  the page is redrawn (N8). The title's summary is worked out from the fields' values (counts, the default recipe, the main contact).
  A section with a required field left empty, or holding a validation error, opens by itself and says so in its summary.
- **Lines (a table field):** a row's item is chosen by code or name (shows both); typed cells are boxes, worked-out cells are tint;
  "+ Add line" under the table; × removes a row (the last row clears instead). A finished line (nothing remaining) takes no input.
  Tab moves cell to cell; Enter in the last cell of the last row adds a row. Pasting several rows from a sheet fills several rows
  (the product's table editor already does).
- **Totals:** worked out by the process code from the lines as they are typed (Lines, Discount, Net, Tax, Total); never typed. No
  Tax row where the company has no tax in use and no line has one (Decided, Q21).
- **Row buttons:** at the right edge of every row, sticky while the list scrolls sideways; filled in the destination group's colour to
  start new work, white to open. Clicking a row opens it (▸) when it has rows under it; a process number opens that process's page.
  Stock report keeps Edit and History on the row and puts Count, Make, Order and Sell (whichever apply) behind the product's "⋯" menu
  (a `.btn-link` "⋯" opening the page's `.context-menu`, as Backlog's sprint "⋯"; the entries are its plain rows) — N14.
- **Start buttons ("New …"):** at the right of the page header, where Home has "Start new process"; open the do page empty (N6).
- **Find row (the package's own reports only):** changing one of the report's fields fills its list again after 300 ms (the
  package's `page.js` → `page.refreshLists()`); the product's Refresh stays. Dates are one "Period" choice (Last 30 days, Last 3
  months, This year, All time, Custom); Custom shows From and To under it, the others hide them. The product's own searches and filters
  are not touched.
- **Remove from use:** last on a record page; ticking it opens the product's confirm bar in place with what is affected (stock,
  open orders), "Keep it in use" and "Remove from use" (red, the last confirmation). Saving without confirming keeps it in use.
  Where removing is not possible (a warehouse with stock, the default warehouse), the line says why and there is no box.
- **Warehouse dialog:** a `<dialog>` inside the page with the warehouse's fields; Save runs the page's `save` command (as Companies'
  Save does today) and fills the list again; Cancel closes without saving; Esc = Cancel.

## State Patterns

| Where | Loading | Empty | Error | Other |
|---|---|---|---|---|
| A list (`<bpm-tree>`) | "Loading <things>…" row after 300 ms (N5) | the list's own sentence (N5) | "The list could not be read: <reason>." + Try again (N5) | a row opened with nothing under it: "No notes yet." etc. |
| Where it is (a process's page) | the product's | — | — | the person who acts: "Your step: …"; a reader who cannot act: the product's note of whom it waits for, no "Your step" (N3, N10) |
| A do page | the product's | a new record: empty fields, defaults filled | the product's form error under the fields; the field's own message | a submitted step: the product's frozen view (page.js does not run) |
| An order that ended | — | — | — | the last step's page, read-only (the product's header names that step; View flow shows it done) — the product has no separate "rejected" end; the report's pill says Closed (green) or Rejected (slate) |
| A short part / line | — | — | — | always amber "Short N" with the row tinted amber, never red. A part: Produce also can't be sent — the product's red note under the parts says why and offers to order. A sale or delivery line: a warning only, it stops nothing |

Every pill state is in DESIGN.md. Quiet when normal: no pill for stock that is fine, a valid price, a record in use.

## Pages

For each: what a person sees first, the one main action, and the states worth naming. The mock-ups show each one.

### Products

- **Item** — *First:* picture, code, name, unit, for sale. *Main action:* Save (the product's button). *Closed sections:* Stock and
  tracking (tracking None / Lot / Serial, lot prefix, shelf life, reorder level and reorder quantity per warehouse with Ready now,
  barcodes, other units);
  Price, tax and size (tax rate, a price per price list, weight, length × width × height); Recipes (the recipes, one default — "Make
  default" on another —, loss %, time per piece, the chosen recipe's parts with per piece, scrap %, needed per piece); Alternates
  (item, either way / only in place of this one); Suppliers (supplier, their code, lead time, minimum order); Brand, model and files.
  Then Remove from use (guarded). *Edit:* choosing an existing code fills everything (today's lookup). *States:* a new item has empty
  summaries ("None"); a removed item shows "Removed from use" in slate next to its name and can be put back by unticking.
- **Stock report** — *First:* the Find row (Search, Show, Warehouse) and the items; New item at the right of the header. *Main action:*
  find the item; then a row button. *▸:* the item's parts, each with its own numbers and ▸ (multi-level). *Columns:* code, picture,
  name, unit, Ready, Embedded, Reserved, Total (bold, = the three), Where (ready per warehouse, e.g. "Main 380 · Production floor 32"),
  state (Short or Low, both amber, with its reason), row buttons Edit · History · "⋯" — the product's menu holding Count, Make (has a
  recipe), Order (has a supplier), Sell (for sale), whichever apply (N14). *Show:* All items, For sale, Not for sale, Low or short.
  *Warehouse:* every number becomes that warehouse's.
- **Item history** — *First:* the item (filled) and its movements, newest first. *Main action:* read; a number opens its process.
  *Columns:* No., when, what happened, quantity (signed), Ready after (the item's ready quantity in every warehouse right after the
  movement — worked out on read, back from what is ready now, never stored), warehouse, by. *Show:* Every movement, In, Out, Counts.
  Plain words, no colours.
- **Warehouses** — *First:* the warehouses with their last count's state. *Main action:* Count on a row (or Edit / New warehouse).
  *▸:* that warehouse's counts, newest first, in a small table of their own (Count, Started, Started by, Lines, Where it is — N13).
  *Dialog:* name, type, default (ticking it moves the default here, said in a sentence), address; Remove from use only when nothing is
  kept there.
- **Count** — *Count step (start):* the step's sentence, the warehouse (filled), the sheet (item, Book — worked out, Counted — typed,
  Difference — worked out, Reason — typed, optional). Lines that differ turn amber; a line left empty is not counted; under the sheet
  "Lines · Counted · Differ". *Main action:* Send. *Approve step:* the step's sentence, the same sheet read-only, "Only lines that
  differ" ticked (a page-only box, not sent), the change in one line, the reason box. *Actions:* Approve (the stock is corrected by
  the differences), Send back for recount (refused without the approver's reason; the counter gets the sheet back with the reason as
  the step's sentence).

### Production

- **Produce** — *Order step:* the step's sentence, Item (lookup: code, name, picture), Recipe (the item's recipes, the default
  chosen), Quantity (in the item's unit), a facts line (Ready now, reorder level, what open sales need), and "Parts it will take"
  (needed with scrap, ready, Short N in amber with the line amber, Use instead — the part's alternates with their ready). If a part is
  short with nothing chosen instead, the product's red note says the order can't be sent and offers "Order N <part> →" (Buy, filled).
  *Main action:* Send. *Production step (the order's page):* the step's sentence, the facts (item, recipe, ordered), the progress bar,
  Runs (# , started, finished, by, good, scrap, performance, quality; Start run / Finish run are the page's buttons — commands — that
  record a run and never move the step; one run open at a time), "Parts taken for this order" (the order's structure). *Actions:*
  Done, Cancel (Cancel asks first: "The parts go back to the shelf."). *Done with fewer made than ordered* (still open, question 10 —
  drawn with the lead's working answer): with runs recorded, Done puts their good pieces on the shelf and closes the order; with no run
  recorded, Done puts the whole ordered quantity on the shelf, as today.
- **Production report** — *First:* the Find row (Item, Period, Show) and the orders, not finished first; New order at the right of the
  header. *Columns:* No., item, ordered, made, scrap, started, finished, product lot, performance, Where it is. *▸* (an order not
  finished, as the report does today): the parts set aside for it, in the list's own columns (code, name, the quantity taken under
  Ordered); a made or cancelled order does not open. *Show:* Not finished, Made, Cancelled, All.

### Buying

- **Buy** — *Steps (on View flow, not on the page):* Quote → Order → Approve (Approve; Send back to Order; Reject ends it) → Receive
  goods (Receive part loops through "More to come"; Receive and close ends it). *Quote step:* the supplier, currency, lines with the
  prices asked; the step's sentence "Write the prices the supplier gave, then make it an order." Those prices go to Prices — the same
  supplier prices the Quote page writes: one store, two ways in. *Order step:* party + currency, "More details" closed (contact, payment term,
  their reference, valid until — filled from the supplier), the lines (item, quantity, unit price, disc. %, tax — chosen from the
  company's taxes, the item's default filled —, amount), the
  totals. *Main action:* Send for approval. After a send back the sentence is the approver's reason. *Approve step:* the same,
  read-only, and the reason box (D). *Actions:* Approve, Send back, Reject (the last two refused without a reason). *Receive goods
  step:* the receiving lines first (ordered, received, remaining — worked out; received now — filled with what remains, changed
  where less came —, supplier lot, expiry — typed, lot and expiry only for items that need them), "Received before", then the party and the order folded (prices stay inside the closed
  "Order lines and prices"; hiding them from warehouse staff is a permission matter for later), then the reason box (D). *Actions:*
  Receive part, Receive and close (with something still remaining it is refused without a short reason; with nothing remaining it
  asks for none). *Ended:* the last step's page read-only; View flow shows the last step done; the report says Closed (green) or
  Rejected (slate).
- **Purchase report** — *First:* the Find row (Supplier, Item, Period, Show) and the purchases, newest first, not closed first; New
  purchase at the right of the header. *Columns:* No. (links to the purchase's page), supplier, started, lines, amount (total with
  tax, its own currency), Where it is (text: pill + current step + whom it waits for). *▸:* the purchase's lines, as the report does
  today, in the list's own columns (code, name, quantity under Lines, the line's amount before tax under Amount). *Show:* Not closed
  (default), Quote, Waiting for approval, Ordered, Received in part, Closed, Rejected, All.
- **Prices** — *First:* the Find row (Search, Currency, Only valid ✓) and the prices sorted by currency, item, price; New price at the
  right of the header.
  *Columns:* item, supplier, unit price with currency, for quantity, valid until (the date, and under it "Ends in N days" within 7
  days or "Expired" when Only valid is off), notes count, Add note · Order. *▸:* the price's notes.
- **Quote** — *First:* supplier, currency, valid until; then the price lines (item, unit price, for quantity) and the note. *Main
  action:* Save. Opened from Prices → New price. It writes the same supplier prices as Buy's Quote step (one store).
- **Add note to a quote** — *First:* the quote (filled), the price it is about (facts), the notes so far, the note box. *Main
  action:* Save. "Take this price out of use" is last and asks first.
- **Reorder suggestions** — *First:* the Find row (Search, Warehouse, Supplier) and the items at or below their level: short first,
  then low (both amber), then those open orders already cover. *Columns:* item, warehouse, ready, on order (with the order's number),
  level, suggested, supplier (lowest valid price, then shortest lead time), lead time, state, Order (or Make for an item made here) —
  no price column, so the list fits at 1024 px. *Suggested:* the item's reorder quantity for that warehouse, raised to the supplier's
  minimum order when below it ("min. order N" under it); open sales are not counted; no reorder quantity on the item: "—" (the buyer
  types it on Buy). Order opens Buy with supplier, item, suggested quantity and the supplier's price filled.

### Sales

- **Sale** — Buy's twin. *Order step:* customer + currency, "Delivery and terms" closed (contact, billing and shipping address,
  payment term, their order No., valid until — filled from the customer), lines with the unit price from the customer's price list
  (changeable), disc. %, tax (as Buy's), amount, and Ready (read-only help, "Short N" in amber and the line amber when it can't be delivered
  in full today — a warning only, it does not stop the order); totals. *Approve:* as Buy. *Deliver step:* the delivery lines first
  (ordered, delivered, remaining, ready — "Short N" in amber —, delivered now, serial numbers as chips — "N of N", scan or type —),
  "Delivered before", the rest folded, the reason box (D). *Actions:* Deliver part, Deliver and close (with something still to go it
  is refused without a short reason).
- **Sales report** — the Purchase report with Customer: the same "Where it is", ▸ the sale's lines.
- **Companies** — *First:* the Find row (Search, Show, Owner) and the companies; New company at the right of the header. *Columns:* code, name, kind, owner
  (picture + name), phone, e-mail, open orders, Edit · Sales (customers) · Purchases (suppliers). *Show:* Customers and suppliers,
  Customers, Suppliers, Removed from use.
- **Company** — *First:* code, name, owner, phone, e-mail, customer / supplier. *Closed:* Contacts (name, title, e-mail, phone, main
  contact, left), Addresses (billing / shipping / other; a changed address becomes a new line), Terms and prices (payment term, price
  list), Registration and group (tax number, tax office, website, parent company). Remove from use last. *Main action:* Save.

## Interaction Primitives

- A whole list row opens its ▸ rows (the product's rule); its links and buttons keep their own click.
- Keyboard: every control is reachable with Tab in reading order; ▸ is a button (Enter / Space); a closed section's title is a button
  (Enter / Space); the dialog traps focus and Esc cancels; the confirm bar's first button is "Keep" (the safe one).
- The product's focus ring (orange) everywhere; no custom one.
- No hover-only information: summaries, states and "waits for" are always written out.
- Numbers typed in the user's way (a comma or a point) are read by the backend; shown back in the product's format.

## Accessibility Floor

- Text ≥ 4.5:1 everywhere (the state inks 4.84–6.69:1 on their tints, ≥ 5.6:1 on white; muted text 5.74:1); input lines ≥ 3:1
  against what they sit on.
- A state is never colour alone: the pill always carries its word (the product's pill); "Short" is amber and says "Short N".
- States in lists are text ("Where it is": the pill, the step and whom it waits for).
- The Stock report row's "⋯" is the product's: a button named for its row ("More for DK-140"), `aria-haspopup="menu"`; its entries
  are menu items, the first takes the focus, Escape or a click outside closes it (`dom.ts` → `showMenu`).
- Closed sections use the product's collapsible title (`tabindex`, Enter / Space) and say open / closed to assistive technology
  (`aria-expanded`).
- Light theme only (`color-scheme: light`).

## Key Flows

**Elif buys oak tops (Buy, Purchase report).** 1. Reorder suggestions shows Oak top 140 × 70 low; she presses Order — Buy opens with
Larkspur Wood Supplies and the item filled. 2. She writes the quote's prices and makes it an order; adds wood glue and hardwax oil;
the totals follow her typing. 3. She sends it for approval. 4. Next morning Purchase report shows 1045 *Waiting for approval · Priya
Nair* — then *Sent back*; the page opens on her step with Priya's sentence quoted on top: "Ask Larkspur for 7% on the oak tops." 5.
She changes it, sends again. **Climax:** two days later the row reads *Received in part · Receive goods · waits for Daniel Moore*,
without opening the purchase; ▸ shows its three lines, and its number opens the purchase (View flow there for every step).

**Daniel counts the main warehouse (Warehouses, Count).** 1. On Warehouses he presses Count on Main warehouse: the sheet comes with
its items and their book quantities. 2. He types what he finds; three lines turn amber with their differences; he writes why. 3. He
sends. **Climax:** Priya opens the task and sees only the three lines that change the stock, with Daniel's reasons, and approves — the
Main warehouse row turns green *Approved*.

**Marco sells desks he does not fully have (Sale).** 1. Stock report shows Standing desk 160 × 80 *Short 2* (amber); he still chooses
Sell in the row's "⋯" menu for Harborview Hotels Group. 2. On the order the line says Ready 4 *Short 2* — the order can still be sent. 3. After approval Daniel
delivers 4 with their serial numbers and the desks of the other line. **Climax:** Sales report reads *Delivered in part · Deliver ·
waits for Daniel Moore*, and Reorder suggestions already offers Make for the missing desks — one click to Produce, filled.

## Responsive & Platform

- At 720 px and under (and in the phone app's web view) the product stacks every grid; the totals take the full width; line tables
  scroll sideways inside their frame with the row buttons still sticky at the right.
- At 1024 px every list fits without sideways scrolling, Stock report (Edit · History · "⋯") and Reorder suggestions (no price
  column) included; looked at in the mock-ups on 2026-11-24.
- The phone app draws the action buttons in its own bar (the product's bridge); nothing in the package depends on where they are.

## Needs from the product

Things the package cannot do with today's parts. **14 remain** (2026-11-24): the earlier N13 (the product's Flow card on a process's
page) was removed when the owner kept the flow on View flow only; the earlier N14 was cut down to what is still needed and is now N13;
N14 is new (the Stock report row's "⋯" menu). Each says why and what happens without it. Nothing here changes an existing component's
look, and nothing here asks the product to change its existing searches or filters (the quick search, Administration's and every other
screen's search and filter rows); each is an addition to be decided.

1. **N1 · One stylesheet for the whole package.** A module-level CSS file (e.g. `App.Processes/Inventory/Styles/trade.css`, served
   like `page.css`) that every page of the package links or `@import`s. *Why:* the few `.trade-*` rules (about 30 lines: the draft
   tone, the closed section's summary, the lines' additions, the totals, the row buttons' colours — DESIGN.md's table) are shared by
   17 pages; without it each `page.css` repeats them (an SSOT break).
2. **N2 · States in lists.** `<bpm-tree>` / `<bpm-list>` draw a cell value shaped `{ text, tone, detail }` as the product's own
   `<bpm-status>` pill (its tone, the page's word) with the product's `history-note` line under it (like a file value is drawn as a
   thumbnail today), and mark each cell with its column (`td[data-col]`). The tones are the product's, plus the package's draft (N1).
   *Without it:* every "Where it is" column is plain text.
3. **N3 · Read commands for readers.** A command that only reads may run for anyone who may read the process, not only for the
   person who can act now (an SDK flag, e.g. `[Command("received", ForReaders = true)]`; the contract only grows). *Why:* "Received
   before", the runs and the parts taken come from commands; today the initiator, the managers and the watchers would not see them.
4. **N4 · Table fields that can carry a document's lines.** (a) choose a record per row (item by code or name; README "Later:
   picking a record per row"); (b) columns the process code works out, read-only inside an editable table; (c) number columns
   right-aligned with the unit after the number; (d) a row that takes no input (a finished line). *Without it:* a package custom
   component (`component="trade-lines"`, allowed today) — but every lines table (order, receive, deliver, count, recipe parts,
   contacts) would be rebuilt in the package.
5. **N5 · List states.** An `empty="…"` text per `<bpm-tree>` / `<bpm-list>` (as `<bpm-diagram>` has), a "Loading …" row after
   300 ms, and on failure the command's message with Try again in the list's place (today: "Nothing to show" for every list, and
   "This list is not available here." replacing it).
6. **N6 · Start buttons on a page.** A report's "New item" / "New purchase" / "New company" / "New price" (and Produce's "Order 3
   Lift motor 24 V →") declared like `[RowAction]` but without a row, so only those who may start the target see it; a report's is
   drawn at the right of the page header (where Home has "Start new process"), Produce's in its note — never inside a search or filter
   row. *Without it:* plain links in `page.html` that everyone sees and that fail for those who may not start.
7. **N7 · A report opened only from a row.** Item history must not be a menu item; today a report cannot be a background process
   (`CK_TplWorkflows_Kind`). *Without it:* Item history becomes a Products menu item (13 items).
8. **N8 · Sections closed by default.** `data-collapsible="closed"` on a section. *Without it:* `page.js` folds them and remembers
   what the person opened across the page's redraws (it runs again on every redraw).
9. **N9 · After a record form, back to the list.** Item, Company, Quote and Add note end at once; today the person lands on the
   finished process's page. Going back to the list they came from with a short "Saved." keeps them in their work. Also the header
   reads "Start new process" over an existing item's form; "Item" alone would be truer for a record.
10. **N10 · The page knows whether the viewer can act** (`BpmPage.canAct` in `bpm-page.d.ts`), so "Your step: …" is shown only to the
    person who acts.
11. **N11 · Who a waiting step waits for, readable by process code.** The reports' "waits for Priya Nair" needs the product's answer
    (`AssigneeResolver`), read-only through the SDK. *Without it:* the step's assignment label only ("Purchasing
    manager").
12. **N12 · A nested table for recipes** (a recipe and its parts) — or a package custom component `trade-recipes`; also the Count
    sheet's prefill per warehouse uses the existing "a lookup fills a table".
13. **N13 · A warehouse row that opens onto its counts; number headings over their numbers.** `<bpm-tree>` child rows share the
    parent's columns, which is right for an order's lines and an item's parts; a warehouse's counts are another kind of row (Count,
    Started, Started by, Lines, Where it is). A child row that spans the columns and holds a small product `.table` with its own
    headings. Also: a number column's heading aligned with its numbers (today a heading is left-aligned over right-aligned numbers).
    *Without it:* a warehouse's counts sit under headings that do not describe them (or Warehouses opens no counts), and number
    headings stay left.
14. **N14 · Row buttons behind the product's "⋯" menu in `<bpm-tree>`.** Stock report keeps Edit and History on the row and puts
    Count, Make, Order and Sell (each by its `When`) behind one "⋯" — the product's existing menu: a `.btn-link` "⋯" with
    `aria-haspopup="menu"` that opens the page's `.context-menu` under it (`components.css`; `dom.ts` → `showMenu`, as Backlog's sprint
    "⋯" and Chat's channel "⋯"). The design is the product's; what is missing is `<bpm-tree>` drawing a list's chosen row actions
    there (e.g. a flag on `[RowAction]`) instead of as buttons. *Without it:* the row keeps all five buttons (Edit, History, Count,
    Make or Order, Sell), the crowding the owner asked to remove.

Not needed from the product (buildable today): a package report filling its list again when one of its own Find fields changes
(`page.on("change")` + `page.refreshLists()` in the package's `page.js`; the product's searches are untouched), the warehouse
dialog (`<dialog>` + a `save` command, as Companies' Save), closed sections (with N8's workaround), the parts check and the totals
(commands / computed fields), the row-button colours (page CSS).

## Decided (owner, 2026-11-24)

- **Q1 · Item:** the Structure diagram leaves the Item page; an item's structure is on Stock report (▸). Confirmed as drawn.
- **Q2 · Production report:** the Structure section, the "Order No." field and the row's Structure button go. Confirmed as drawn.
- **Q3 · Companies:** the form becomes its own background **Company** page, opened by Edit / New company (reverses 2026-10-09). Confirmed.
- **Q4 · Companies:** the orders under the form go; Sales / Purchases on its row open the reports filtered. Confirmed as drawn.
- **Q5 · Quote** and **Add note to a quote** leave the menu and open from Prices, already filled (background on existing installs). Confirmed.
- **Q6 · Order reports:** reversed — a row's ▸ keeps opening onto the order's lines, as today; never onto its steps.
- **Q7 · Dates:** one **Period** choice (Last 30 days, Last 3 months, This year, All time, **Custom**); Custom shows From and To.
- **Q8 · Count:** counts what is on the shelf (Ready), many lines per sheet, Book worked out; typing Total goes. Confirmed as drawn.
- **Q9 · Stock report:** per-warehouse numbers are a **Where** column and the **Warehouse** filter; ▸ shows parts only. Confirmed.
- **Q11 · Suggested quantity:** the item's reorder quantity, raised to the supplier's minimum order; open sales are not counted.
- **Q12 · Count reasons:** the approver's reason is required to send back; a note on a differing line is optional for the counter.
- **Q13 · Receive and close / Deliver and close with something remaining:** asks for a short reason (required then).
- **Q14 · Prices on receiving:** stay inside the closed section; hiding them from warehouse staff is a permission matter for later.
- **Q15 · The menu:** Warehouses and Reorder suggestions in, Quote and Add note to a quote opened from Prices — 12 items. Accepted.
- **Q16 · Supplier prices:** the Quote page and Buy's quote step write the same prices — one store (Prices), two ways in.
- **Q17 · Group colours** on the start buttons: they stay.
- **Q18 · Item history:** a running "Ready after" column, worked out on read, never stored.
- **Q19 · "Short" on a sale line:** a warning only; the order can be sent. "Short" is the amber warning everywhere, never red.
- **Q20 · The flow:** only on the product's View flow page; the decision of 2026-11-15 stands. Package pages carry no flow and no steps.

- **Q21 · Taxes (owner, 2026-11-25):** the company defines its own taxes — any number, each a name it types and a rate up to four
  decimals ("KDV %20", "GST 5%", "Sales tax 8.875%") — on a Taxes page (Products); the package builds in no country's tax and the
  screens never say "VAT": the lines' column and the totals' row say "Tax" and show the tax's own name. One list for buying and
  selling; a line may have none; a company with no tax in use sees no Tax row in the totals (worked out, no setting). A line keeps a
  link to its tax and nothing else, by its Id; a tax a line uses never changes (another name or rate is a new tax; the old one is
  taken out of use and its lines keep it). Choosing an item fills its default tax once; an emptied Tax stays empty and means no
  tax. One tax per line for now; several on one line (parts of a tax, tax on tax) later. The lines' Tax column stays when no tax is
  in use: the product cannot hide a table column.
- **Q22 · Receiving and delivering filled in (owner, 2026-11-25):** Received now / Delivered now start with what remains of each
  line (a delivery never with more than is Ready); a whole delivery is one press, a short one a change of the lines that differ.

Also decided with them: Reorder suggestions drops its "Last price" column (it fits at 1024 px); Stock report keeps Edit and History
on the row and moves Count, Make, Order and Sell into the product's "⋯" menu (N14).

## Still open

- **Q10 · Done with fewer made than ordered** (Produce). Drawn with the lead's working answer, not yet confirmed by the owner: if runs were
  recorded, Done puts their good pieces on the shelf and closes the order; if none were recorded, Done puts the whole ordered
  quantity on the shelf, as today.

## What this design did not do

- First drafted without a browser. On 2026-11-24 the mock-ups were looked at in Chrome (served from this folder on 127.0.0.1) at
  1440 and 1024 px, and every part was brought back to the product's design (DESIGN.md's table); the package's own step strip, pill,
  band, panels and bars were removed.
- On 2026-11-24 (later) the owner's decisions above were applied: the Flow card left every page and every opened report row, report
  rows open onto lines again, "Short" became amber everywhere, the menu and the reasons were drawn. Looked at again on
  http://127.0.0.1:8765/mockups.html in Chrome at 1440 and 1024 px by measuring the page (sideways scroll, number alignment, gaps);
  Chrome's screenshots did not work in that session.
- No product, process or database file was changed.
