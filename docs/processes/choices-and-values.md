# Choices and read-only values

**I want to:** let a person choose a value from a list the code gives, or give a field a value nobody types.

## Choices: `[Lookup("<field-guid>")]`

`public IEnumerable<LookupItem<TForm>> Name(LookupRequest<TForm> request)` - one per field. It answers the choices of that
field while the person types: `request.Query` is the text typed so far (empty: show the first choices), `request.Form` the
values typed so far on the page.

Each choice is `new LookupItem<TForm>(value, text, detail)`:

- `value` is what the field keeps: for a Dropdown field a `Reference` (the record's Id and the text it read as at that
  moment - kept as it was even if the record is renamed later); for other fields a value of the field's type.
- `text` is what the list shows; `detail` an optional second line.
- `.Fill(f => f.OtherField, value)` fills another field when the choice is taken. Only fields the person may edit on this
  step are filled.
- `.FillColumn<Row>(r => r.Column, value)` - for a choice on a Grid's column - fills another column of the same row.

The Page designer writes such a method for you: drop **Dropdown** on the page, choose the table under **Records from**
(this process's tables, then the other processes' - "Leave request › LeaveType" -, the shared tables, the product's), the
columns it is **Shown by**, and what it **also
fills**. It writes `Fields/<Code>.cs` once; from then on the file is yours (the
[worked example](example-leave-request.md#4-the-fields) shows one). The method searches what is typed in SQL, leaves out the
deleted rows of a table that has an `IsDeleted` column (the product's people, positions, departments...), and takes the
first 50 that match - type more to narrow it:

```csharp
var typed = request.Query;
return request.Context.Query<User>()
    .Where(r => !r.IsDeleted)
    .Where(r => (r.FirstName + " " + r.LastName).Contains(typed))
    .OrderBy(r => r.FirstName).ThenBy(r => r.LastName)
    .Take(50) // the first 50 that match what is typed
    .Select(r => new { r.Id, r.FirstName, r.LastName })
    .ToList()
    .Select(r => new LookupItem<TravelRequestFormData>(new Reference(r.Id, r.FirstName + " " + r.LastName), r.FirstName + " " + r.LastName));
```

The table its choices come from is also what the designer reads to know which column a Dropdown may be
[written to](writing-to-a-table.md#binding-a-field-to-a-column): keep one `Query<T>()` table in the method, or the designer
offers every Id column. A Dropdown that chooses **the record a form changes** ([the record chosen in a
Dropdown](writing-to-a-table.md#the-record-chosen-in-a-dropdown)) offers every record instead: the designer writes its choices
again without the `.Where(r => !r.IsDeleted)` line - the records removed from use come last, `.OrderBy(r => r.IsDeleted)`,
marked `r.IsDeleted ? "Removed from use" : null` as their detail - and without its read-only value. You can also write one by
hand:

```csharp
using App.Sdk;

namespace App.Processes.TravelRequest
{
    [Process("00000000-0000-0000-0000-000000000401")]
    public sealed partial class TravelRequestProcess : ProcessDefinition<TravelRequestFormData>
    {
        /// <summary>Who travels: a person of the initiator's department, found by name; their e-mail comes with them.</summary>
        [Lookup("00000000-0000-0000-0000-000000000402")]
        public IEnumerable<LookupItem<TravelRequestFormData>> TravellerChoices(LookupRequest<TravelRequestFormData> request)
        {
            var context = request.Context;
            if (context.Initiator.DepartmentId is not Guid department)
                return [];
            return context.Organization.PeopleInDepartment(department)
                .Where(p => p.Name.Contains(request.Query, StringComparison.OrdinalIgnoreCase))
                .OrderBy(p => p.Name)
                .Select(p => new LookupItem<TravelRequestFormData>(new Reference(p.Id, p.Name), p.Name, p.PositionName)
                    .Fill(f => f.TravellerEmail, p.Email));
        }

        /// <summary>A cost line's kind: three fixed choices; choosing one puts a usual amount in the row.</summary>
        [Lookup("00000000-0000-0000-0000-000000000406")]
        public IEnumerable<LookupItem<TravelRequestFormData>> CostKindChoices(LookupRequest<TravelRequestFormData> request) =>
            new[] { ("Hotel", 120m), ("Train", 60m), ("Meals", 40m) }
                .Where(k => k.Item1.Contains(request.Query, StringComparison.OrdinalIgnoreCase))
                .Select(k => new LookupItem<TravelRequestFormData>(k.Item1, k.Item1)
                    .FillColumn<TravelRequestFormData.CostsRow>(r => r.Amount, k.Item2));
    }
}
```

## A Dropdown column

A Grid's column can be a **Dropdown** too ([grid columns](form-and-fields.md#a-dropdown-column)): each row's cell is a record
chosen by name, its Id kept. Its choices are a `[Lookup]` bound to the **column's** GUID, answering `Reference` values as a
Dropdown field's do. In the Grid's dialog, type **Dropdown**, **Records from** and **Shown by** make the designer write them
once, `Fields/<Grid><Column>.cs` - the same code as above, named for the row:

```csharp
/// <summary>
/// The choices of "Supplier" in each row of "Lines": Company rows, searched as the person types.
/// Written by the page designer; yours to change.
/// </summary>
[Lookup("00000000-0000-0000-0000-000000000105")] // the column's Id: "Supplier" in "Lines"
public IEnumerable<LookupItem<ExpensesFormData>> LinesSupplierChoices(LookupRequest<ExpensesFormData> request)
{
    var typed = request.Query;
    return request.Context.Data.Query<Company>()
        .Where(r => !r.IsDeleted)
        .Where(r => r.Name.Contains(typed))
        .OrderBy(r => r.Name)
        .Take(50) // the first 50 that match what is typed
        .Select(r => new { r.Id, r.Name })
        .ToList()
        .Select(r => new LookupItem<ExpensesFormData>(new Reference(r.Id, r.Name), r.Name));
}
```

No read-only value is written for a column (a column has no step modes, so a `[FieldDefault]` on it would never run). Its
choices may fill the row's other columns (`.FillColumn<ExpensesFormData.LinesRow>(r => r.Unit, r.Unit)` - add the column to the
`Select`), and another column's choice may fill it with a record: `.FillColumn<LinesRow>(r => r.Supplier, new Reference(id,
name))`. Only a record fills it - text is not a choice. In code the row's record is `request.Form.Lines[i].Supplier` and its Id
`.SupplierId`.

## Read-only values: `[FieldDefault("<field-guid>")]`

`public <the field's type> Name(PageRequest<TForm> request)` - one per field. On a step where the field is **read-only**
and still empty, the product calls it and writes the answer on the server (a page never sends a read-only value). Return
null to leave it empty. With `Refresh = true` it is written again on every step where the field is read-only, not only while
it is empty - for "the person acting now"; what the step's action saves is kept with that step.

```csharp
using App.Sdk;

namespace App.Processes.TravelRequest
{
    public sealed partial class TravelRequestProcess
    {
        /// <summary>The initiator's department, as it is when the field is first shown read-only.</summary>
        [FieldDefault("00000000-0000-0000-0000-000000000404")]
        public string? DepartmentValue(PageRequest<TravelRequestFormData> request) =>
            request.Context.Initiator.DepartmentName;

        /// <summary>Who is acting on the step now: written again on every step.</summary>
        [FieldDefault("00000000-0000-0000-0000-000000000405", Refresh = true)]
        public string? HandledByValue(PageRequest<TravelRequestFormData> request) =>
            request.Context.Actor.Name;
    }
}
```

The Page designer writes these too: in the **Add** dialog choose **Read from a table** and either a table's column (the row
found by an Id column equal to the person who started, the person acting, or the record chosen in a Dropdown; "the first
row" only in this process's own tables) or **A person** (who started, who acts now, the manager of who started, or the
person chosen in a Dropdown - their name, e-mail, position, department or a column of the User table). The field becomes
read-only on every step, and `Fields/<Code>.cs` is written once. A Dropdown made with the designer gets a `[FieldDefault]`
too (not one that chooses the record a form changes): where it is read-only and empty, it takes the first record that is not
deleted - and a Dropdown of people (the `User` table) the person who started, never the first one by name:

```csharp
[FieldDefault("00000000-0000-0000-0000-000000000402")] // the field's Id: "Traveller"
public Reference? TravellerValue(PageRequest<TravelRequestFormData> request)
{
    var person = request.Context.Initiator;
    return new Reference(person.Id, person.Name);
}
```

## Who started and who acts: the person pieces

The **Add** list has two items for the people a process already knows - drag one onto the page:

| Item | The field | When it is written |
| --- | --- | --- |
| **👤 Started by** | the person who started the process | once, at the start: every step shows the same person |
| **👤 Acting person** | the person acting on the step | again on every step: while the step is open the page shows whoever opens it; what the step's action saves is who took it |

The dialog asks only the label (the item's name at first) and, if you want, **Write to a table**. The field is a
**Reference** - the person's name shows on the page, their Id is kept in the form - read-only on every step; nobody types it.
So it is used like a Dropdown's value: `request.Form.StartedBy?.Id` (or the form class's `StartedById`), right click →
**Write to a table…** into a column that points to `User` (only such a column is offered), **Go to code…**, step modes
(hide it where it should not show), delete. On the canvas and in Preview its box is read-only and says whose name it will
show - there is no real person while you design.

The designer writes `Fields/<Code>.cs` once; the code is yours:

```csharp
/// <summary>
/// "Started by": the person who started the process - their name shows on the page, their Id is kept in the form.
/// Written once, at the start (where the field is read-only and still empty): every step shows the same person.
/// Written by the page designer; yours to change.
/// </summary>
[FieldDefault("00000000-0000-0000-0000-000000000409")] // the field's Id: "Started by"
public Reference? StartedByValue(PageRequest<TravelRequestFormData> request)
{
    var person = request.Context.Initiator;
    return new Reference(person.Id, person.Name);
}

/// <summary>
/// "Acting person": the person acting on the step - their name shows on the page, their Id is kept in the form. Written
/// again on every step: while the step is open the page shows whoever opens it; its action saves who took it.
/// Written by the page designer; yours to change.
/// </summary>
[FieldDefault("00000000-0000-0000-0000-000000000410", Refresh = true)] // the field's Id: "Acting person"
public Reference? ActingPersonValue(PageRequest<TravelRequestFormData> request)
{
    var person = request.Context.Organization.FindPerson(request.Context.Actor.Id); // nobody when a timer, a schedule or sub-processes act
    return person is null ? null : new Reference(person.Id, person.Name); // nobody: the field keeps the person it had
}
```

**Acting person, exactly:** each step's page shows the person looking at it while the step is open (the one who would act);
when the action is taken the field becomes the person who took it, and that step's Post-work - "Write to a table…" ticked
on that step, e.g. `leave.ApproverId` on Request Check - writes their Id. A done step's page keeps who acted there. A
**timer**, a **schedule** or **"Sub-processes"** act too and are no person: the code gives nothing, so the field keeps the
person it had - the one who acted before, or empty when nobody did - and a column that points to `User` never gets an Id
that is not a person's. When a step a timer can take must not write the person before, check
`request.Context.Organization.FindPerson(request.Context.Actor.Id) is null` in that step's Post-work.

**A piece or a ready value?** To keep who started in a table without showing it, use the table's
[ready value](writing-to-a-table.md#ready-values-a-value-without-a-field) "The person who started" - no field. To show the
person on the page (and write them too), use the piece. Who acts has no ready value: use **Acting person**. The manager of
who started is not a piece: a position can have several managers, so which one is yours to say in code
(`request.Context.Organization.ManagersOf(...)`).

## The form these samples use

```csharp
using App.Sdk;

namespace App.Processes.TravelRequest
{
    public sealed class TravelRequestFormData
    {
        // bpm:form-fields begin - rewritten by the page designer when the fields change; your own members go outside this block
        /// <summary>"Traveller" (Reference).</summary>
        [Field("00000000-0000-0000-0000-000000000402")]
        public Reference? Traveller { get; set; }
        /// <summary>"Traveller": the chosen record's Id.</summary>
        public Guid? TravellerId => Traveller?.Id;

        /// <summary>"Traveller email" (Text).</summary>
        [Field("00000000-0000-0000-0000-000000000403")]
        public string? TravellerEmail { get; set; }

        /// <summary>"Department" (Text).</summary>
        [Field("00000000-0000-0000-0000-000000000404")]
        public string? Department { get; set; }

        /// <summary>"Handled by" (Text).</summary>
        [Field("00000000-0000-0000-0000-000000000405")]
        public string? HandledBy { get; set; }

        /// <summary>"Costs" (Table): one CostsRow per row.</summary>
        [Field("00000000-0000-0000-0000-000000000407")]
        public List<CostsRow>? Costs { get; set; }

        /// <summary>A row of "Costs".</summary>
        public sealed class CostsRow
        {
            /// <summary>"Kind" (Text).</summary>
            [Field("00000000-0000-0000-0000-000000000406")]
            public string? Kind { get; set; }

            /// <summary>"Amount" (Decimal).</summary>
            [Field("00000000-0000-0000-0000-000000000408")]
            public decimal? Amount { get; set; }
        }
        // bpm:form-fields end
    }
}
```

## Good to know

- Choices, read-only values, page rules and validation only read: `Context.Data` refuses writes here.
- A choice's `Fill` and a `[FieldDefault]` answer go through the field's stored form. For a **Date** field give a `DateTime`
  (the form property's type) or a `DateOnly`: only its day is kept, whatever the time of day.
- Choices are asked for again as the person types, so keep the query small (filter and take in SQL, as the designer's code
  does with `Where` and `Take(50)` before `ToList`). The product shows the list as your method answers it: it cuts nothing
  itself.
