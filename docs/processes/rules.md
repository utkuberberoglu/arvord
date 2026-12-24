# Rules

Each rule with the one-line reason for it. The first group is decided for every process built on the product; the second
follows from how the product works.

## Decided

**Do**

1. **Reference only `App.Sdk` from process code.** It is the contract that stays the same across product updates; the
   product's other assemblies change without notice, and the build of `App.Processes` references `App.Sdk` alone.
2. **Link by Id, never by name** - a `Guid` column with `[References]`, a Dropdown field, an Id compared in code. Names
   change and two records can share one; an Id never changes and is never given to anything else.
3. **Write every text a person sees in English** - refusal messages, validation errors, list headings, page text. The
   product's screens are English and your texts appear among them.
4. **Keep times in UTC** - `Context.UtcNow`, UTC moments in `DateTime` columns, a Date field as a day without a time
   ([dates](dates.md)). Each person sees a moment in their own clock; only UTC compares the same everywhere.
5. **Put rules and calculations in the backend (C#), never in `page.js`.** A process moves on with no browser open, and what
   a browser sends can be changed by its user; `page.js` only shows.
6. **Decide in code what is written to a business table, and when** (this process's row in the steps' Post-work, through
   `Saves/<Table>Record.cs`; `[Action]` methods). The product only generates the starting code, visible in your folder, and never copies form data
   to a table by itself: the form data is the process's own record (to run it and to open its pages and steps later), the
   table is the company's business data ([writing to a table](writing-to-a-table.md)).
7. **Write an outcome a report needs as a column yourself.** A process has no "accepted" or "rejected" status: its status
   is Running, Completed or Cancelled, nothing else.
8. **Make a destructive table change with a migration file written for both databases** - the Data panel's **Edit
   table…** writes it with the class for a rename, a change or a removal ([data tables](data-tables.md#edit-table)); for
   anything else, one plain `.sql` in SQL both run, or a `.sqlserver.sql` and a `.postgresql.sql`
   ([data tables](data-tables.md#migration-files)). The product only adds to tables by itself, and it runs on SQL Server or
   PostgreSQL.
9. **Report a problem of the tool - a designer, the engine, the SDK - instead of working around it in one process.** The
   fix belongs to every process; a workaround in one hides the problem from the rest and may break when it is fixed.
10. **Make every page work on a phone, unasked** - one column, no sideways scrolling of the page, nothing that needs a
    hover ([pages](pages.md#every-page-works-on-a-phone)). People act on their tasks from the phone app with the same page.

**Do not**

11. **Edit between `// bpm:form-fields begin` and `// bpm:form-fields end`.** The Page designer rewrites that block every
    time the fields change. (Likewise, keep your CSS outside page.css's `bpm:designer` block, and keep a `Saves/` file's
    `// bpm:fields` line - and a step's Post-work block's `// bpm:fields <Table>` line - while you want the designer to add
    lines above it.)

## Follows from how the product works

12. **Take every design Id from the designer, and never reuse one.** Code is bound by GUID; an Id that is not the element's
    binds to nothing, and two methods for one Id make the process unavailable.
13. **Keep no state in fields of the process class.** One instance serves every call, at the same time.
14. **Refuse with the SDK's answers, not with exceptions** - `ActionResult.Reject`, `StepResult.Reject`,
    `CommandResult.Fail`, `request.Error`, each one plain sentence. An exception is shown as "The process code failed"
    and logged as a fault.
15. **Never change a migration that has run.** It is recorded by name and never runs again; write a new one.
16. **Do not write the product's tables.** Only the product writes them; process code reads them with
    `Context.Query<T>()`.
17. **Check with a build, not only with the live compile.** `dotnet build BackEnd/App.Processes/App.Processes.csproj`
    references `App.Sdk` alone; the in-memory compile on a development machine sees more and can pass code a server build
    refuses.
18. **Keep page rules quick and without side effects.** `[FieldStates]` runs on every page draw and every change; choices
    run as the person types.
