# Current limits

What the product does not do yet, and what to do meanwhile. If one of these stops you, tell the product's team.

- **No working-days count.** The SDK has no method for the working days between two dates. The business calendar is readable
  (`BusinessCalendar`, `BusinessCalendarHour`, `BusinessCalendarHoliday` through `Context.Query<T>()`); the count is yours to
  write. Step timers count working time without code. See [dates](dates.md#working-days).
- **No company "today" in the SDK.** `Context.UtcNow` is UTC; the company's day comes from the business calendar's time zone
  ([dates](dates.md#now-and-today)).
- **"Go to code…" does not list every use of a field.** Right click a field in the Page designer → Go to code… lists its
  choices (`[Lookup]`), its read-only value (`[FieldDefault]`), its form property, each line of a step's Post-work that
  writes it to this process's row ("Write"), the first other line of each code file that names it as
  `request.Form.<Property>` or `form.<Property>` ("Write" in `Saves/`, "Code" elsewhere), a `[RowAction]` / `[StartButton]`
  of any process whose `Fill` names it as written in the attribute ("Code"), and on every page of the process its place in
  `page.html`, its rule in `page.css` ("Style"), the first `page.js` line holding its code as a string ("Script") and the
  first `page.css` line outside the designer's block naming it ("Code") - not a use through a lambda (`f => f.DayCount`) or a
  variable of your own (`var f = request.Form; f.DayCount`), a name `page.js` puts together (`"Day" + "Count"`), nor a later
  line of the same file. A string in `page.js` that only looks like the code (a word "days" for a field `Days`) is listed too.
  The same list, after a field is deleted, names what is left to change ([deleting a field](form-and-fields.md#deleting-a-field));
  the C# it misses shows in the error strip, since it no longer compiles. Search the process folder for the property name.
- **"Write to a table" is narrow.** It writes into this process's own tables only - one row per process (its Id is the
  process's), in the Post-work of the steps chosen for each field, or a new row on one action - and on a step one field (or
  one ready value) per column. The ready values are two: the person who started and now; the person acting is not one (a
  timer or a schedule acts too). A grid's rows go into a table of their own, one table that holds whose rows they are (a
  Reference to `WorkflowInstance`) per grid, the same steps for all its columns, and no ready value is offered for them (set
  one in the loop yourself). The record chosen in a Dropdown goes into one of this process's tables, another process's or a
  shared table, one Dropdown per table, no ready value; files, any other write to another process's or a shared table and an
  outcome (a constant, not a field) are written by your code ([writing to a table](writing-to-a-table.md)).
- **Another process's tables in the designer go by their class names.** The designer offers another process's table only
  while its class name is no other table's the process sees (its own, a shared or a product table, or another process's of the
  same name) - such a table is used in code by its full name; "+ New table" and Edit table point a column to this process's,
  the shared and the product's tables only (another process's is pointed to in the class, `[References(typeof(...))]`); a
  list on a class holds its own process's rows only. "Used by" and the lines Edit table follows in other processes are read
  from their code as written: code a development machine does not have (on a server) is not seen, except a table of theirs
  pointing to it ([data tables](data-tables.md#using-another-processs-table)).
- **A Dropdown's column is known from its choices' code.** The designer reads the table a Dropdown picks from in its
  `[Lookup]` method (the one `Query<T>()` table); choices from anywhere else (the organization view, a list in code, two
  tables) leave it unknown, and then every Id column is offered - the designer cannot refuse another table's column then,
  the database does.
- **A step added to the flow later writes nothing by itself.** A field's steps are the ones ticked in its "Write to a table…"
  (right click the field); a new step gets a field's line only when you tick it there. The designer reads the steps from
  the code, so a block moved or changed by hand counts only as far as its lines are still as it writes them.
- **The designer changes a Post-work only where it is safe.** A step's `[StepExit]` that returns `StepResult.Continue()`
  before its end, does not end with that return, is one expression, does not parse or names its Id through a constant is
  not changed: the designer's message gives the lines to add by hand ([writing to a table](writing-to-a-table.md#your-own-post-work)).
- **"Edit table…" changes only what is safe.** A column's type changes only from Number to Decimal; a column becomes
  required only when every row has a value, a text shorter only when no value is longer; a reference points to another
  table only while it holds no Id; the key of a navigation or a list, and one of several columns of a `[Unique]` on the class,
  are changed in the class by hand; another process's table in that process's designer, a shared module's in its module's
  code. Its checks see your database only: on another one its migration may stop (undone and reported) until the rows there
  are fixed. Only the designer's own lines follow a renamed or removed column (here and in the processes that use the
  table); every other line naming it is listed - a `[DataList]`'s `Columns` names and a page's
  `<bpm-list columns="...">` are words, not code, and are not ([data tables](data-tables.md#edit-table)).
- **A required number column refuses 0 on a new row.** `<Table>Record.Save` takes 0 (as 0001-01-01, an empty Guid, "") for
  "not filled"; where 0 is a real value, change that column's line in `Save`.
- **No screen shows an action's or a step's Id.** Take it from a file the designer wrote (an action's: click the action in
  the Flow designer → Code → Add), or read the design ([worked example](example-leave-request.md#where-each-id-comes-from)).
- **Grid columns** can be Text, Number, Decimal, Date, Date & time, Checkbox or Dropdown - not Files. A column cannot be
  hidden or made read-only on its own; only `ComputedColumn` narrows one ([page rules](page-rules.md)). A
  [Dropdown column](form-and-fields.md#a-dropdown-column) has no read-only value (`[FieldDefault]` runs only for a field a step
  shows read-only), fills no top-level field from the Grid's dialog (write `.Fill` / `.FillColumn` in its choices), and in the
  Grid's dialog a column does not become a Dropdown or stop being one - delete it and add another. A grid's rows are written
  to a table on the steps ticked for the whole grid ([a grid's rows](writing-to-a-table.md#a-grids-rows)); a column's own
  modes per step are not there yet.
- **A grid row's Id is only as good as what keeps it.** The product's page keeps it; a custom component on a grid written to a
  table must keep each row's `id` and send it back, or every row it sends is new - its table row taken out and a new one
  added (`App.Sdk/web/bpm-component.d.ts`). The designer cannot tell whether a component does.
- **Designs stay in their database.** A design (steps, fields, pages' HTML) lives in the database of the installation where it
  was made, and the product has no export or import of a design. Code finds its design by GUID, so code and design must go
  to another installation together.
- **No test kit for process code.** There is no product harness to run a process's code in tests yet; try a process on a
  development machine.
