# Pages

**I want to:** lay out how a step looks, style it, or add behaviour that runs in the browser.

## The folder of a page

```text
<Process>/Pages/Default/        the page every step shares (page.config.json: "step": null)
<Process>/Pages/<Step>/         a step's own page (page.config.json names the step's Id)
    page.html                   the layout
    page.css                    this page's style
    page.js                     this page's script
    page.config.json            which process and which step
```

The Page designer writes them. **All steps** edits the shared page; **Select step** shows one step, and a layout change
there asks whether it goes to all steps or only this step (which gives the step a page of its own). A field's mode per step
is set with a right click ([page rules](page-rules.md)).

`page.html` and `page.css` are part of a design version: a run shows the page of the version it started on. `page.js`, like
the C# code, is not versioned: the current one runs for every run. The page of a step already done is drawn from the values
it kept; no process code and no `page.js` runs there.

## page.html

Plain HTML. The designer edits it and keeps any HTML it does not know.

```html
<section class="bpm-section" data-bpm-section data-columns="2">
  <h2 class="bpm-section-title">Leave</h2>
  <div class="bpm-grid">
    <bpm-field name="LeaveType"></bpm-field>
    <bpm-field name="DayCount"></bpm-field>
    <bpm-field name="StartDate"></bpm-field>
    <bpm-field name="EndDate"></bpm-field>
  </div>
</section>
<section class="bpm-section" data-bpm-section data-columns="1" data-collapsible="closed" id="history">
  <h2 class="bpm-section-title">Earlier leaves</h2>
  <div class="bpm-grid">
    <bpm-list command="leaveHistory" columns="No,Type,From,Days,Outcome"
              labels="Process No.,Leave type,From,Days,Outcome" empty="No leaves yet."></bpm-list>
  </div>
</section>
```

- `<bpm-field name="<Code>">` places a field (its code, the C# property name). A field the step hides never reaches the
  page; a field the page does not place is added at the end.
- A section: `<section class="bpm-section" data-bpm-section data-columns="N">`, an optional `h2.bpm-section-title`, and a
  `div.bpm-grid` for its content. `data-span` on an item spans columns; `data-collapsible="closed"` starts a section folded.
- `<bpm-list>` and `<bpm-tree>` show a command's rows ([commands and lists](commands-and-lists.md)).
- The designer's other pieces are plain HTML too: headings, notes, images, links, spacers, rows, tabs.
- A value that lives **only on this page** (the Add dialog's first choice) is an input the page never sends; `page.js` reads
  it.

## page.css

Every rule starts with `.bpm-page-root` (the page's own box), so it applies only to this page. Use the product's design
tokens (`var(--color-primary)`, `var(--space-md)`...; `FrontEnd/css/tokens.css`). The designer writes its own rules between
`/* bpm:designer begin` and `end */`; write yours outside that block. A rule there belongs to one element of the page (its
`data-bpm-id`): when the designer takes the element off the page - you remove it, or its field is deleted - the rule goes
too.

When a field is deleted, the designer takes its `<bpm-field>` out of every page of the process (the shared one and each
step's own) and its rule out of each `page.css` block. Your CSS outside the block and your `page.js` are not changed: a line
naming the field there (`[name="StartDate"]`, `page.field("StartDate")`) is listed for you to change, because a field added
later with the same code would take it over ([deleting a field](form-and-fields.md#deleting-a-field)).

A stylesheet several pages of a folder share goes in `<Folder>/Styles/<name>.css`; it is served at
`/processes/styles/<Folder>/<name>.css`, and a `page.css` imports it at its top with that address.

## Every page works on a phone

People open the same page on a computer, in a phone's browser and in the company's phone app. **Every page is made for all
of them from the start, without anybody asking for it.** The smallest width it must work at is 360px.

What the product does by itself, on a screen of 720px or less: a section's grid and a row become one column (a `data-span`
no longer counts), and a list or a tree wider than the page scrolls sideways inside its own box. A page made only of the
Page designer's pieces needs nothing more.

What your own `page.css`, `page.js` and components must do:

- **The page itself never scrolls sideways.** No fixed width wider than 320px: `minmax(0, 1fr)`, `max-width`, `100%`. What
  cannot get narrower (a wide table, a drawing) scrolls in a box of its own (`overflow-x: auto`).
- **Columns only where there is room.** Write the one-column layout first and add columns above a width. Beside the menu a
  page is narrower than the window, so ask the page's own width: `container-type: inline-size` on `.bpm-page-root`, then
  `@container (min-width: 761px) { ... }`.
- **A finger is enough.** What is pressed is at least 40px high on a touch screen (`@media (pointer: coarse)`), and nothing
  is only a hover: what a hover shows is on the page too, or is not needed to do the work.
- **What the person came for is first.** In one column the order is the order in `page.html`: the fields to fill and what
  decides the step stand above what is only read.
- **Check it before it is done**, at 360px and at a computer's width (the browser's device toolbar): nothing cut, nothing
  over another thing, every button within reach.

`BackEnd/App.Processes/LeaveRequest/Pages/Default/page.css` (the sample process of a first install) does all of this: a
calendar beside the fields, under them, or with one month instead of two.

## page.js

```js
// The contract: BackEnd/App.Sdk/web/bpm-page.d.ts
/** @param {import("../../../../App.Sdk/web/bpm-page").BpmPage} page */
export default function (page) {
  // A hint only for the person who can act.
  const hint = page.root.querySelector("[data-hint]");
  if (hint) hint.hidden = !page.canAct;

  // Unfold the history once both dates are given.
  const history = page.section("history");
  if (history && page.field("StartDate")?.value && page.field("EndDate")?.value) history.collapse(false);
}
```

The function runs **every time the page is drawn** - when it opens, and each time it is drawn again (after a change, when
the process has page rules) - so running it twice must do the same as running it once. A failure in it is logged and
ignored: the page and the form still work.

| `page.` | Does |
| --- | --- |
| `root` | the page's own element (`.bpm-page-root`) |
| `canAct` | whether the viewer can act on this step now (always true on a start form) |
| `field(name)` | a field by its code, or null where the step does not show it; `.value` reads what will be sent, and can be set (the server checks it when sent) |
| `section(id)` | a section by its `id`: `show(visible)`, `collapsible(on)`, `collapse(folded)` |
| `command(name, args)` | runs the process's `[Command("name")]` with the values typed so far; a promise of its answer, rejected with the message of `CommandResult.Fail` |
| `on("change", listener)` | a value on the page changed |
| `refreshLists()` | fills the page's lists again |

## What belongs in page.js, and what never does

page.js is for how the page looks and for fetching data through the process's commands: showing or folding a section,
drawing what a command answered, a hint for the person who acts.

Never in page.js: a rule or a calculation whose result counts - validation, hiding data, a value that is saved, the next
step, who may do what. A process moves on with no browser open (a timer, a person acting days later), and what a browser
sends can be changed by its user; the server decides. Hide a field with the step's mode or `[FieldStates]` - hiding it
in page.js still sends it - and compute a value with `Computed` ([page rules](page-rules.md)). No SQL and no table name
ever goes from page.js: it calls commands by name.

A field can be drawn by a component of your own (a Web Component in `<Folder>/Components/<name>.js`, named with
`component="<name>"` on the `<bpm-field>`); its contract is `BackEnd/App.Sdk/web/bpm-component.d.ts`. It draws and edits one
field's value and decides nothing.
