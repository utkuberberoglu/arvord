using App.Application.Texts;
using App.Application.Features.Processes;
using App.Domain.Entities;
using System.Globalization;
using System.Text.Json;

namespace App.Application.Features.Engine
{
    /// <summary>
    /// A process's form data: field GUID -> value, stored as JSON in WorkflowInstances.FormData.
    /// Values are kept in one normal form per data type (Date "yyyy-MM-dd", DateTime "yyyy-MM-ddTHH:mm:ssZ" in UTC,
    /// numbers as JSON numbers), so a field's code name or label can change without touching the data.
    /// <para>
    /// <b>A grid row's Id (SDK 1.18, plan "Many rows from one form" phase 2) - the rules, in this one place.</b> Only a grid whose
    /// row class has a [RowId] Guid property (RowIdOf; CompiledProcess.RowIdTables) carries one: each stored row is then
    /// <c>{ "id": "&lt;guid&gt;", "&lt;column-guid&gt;": value, ... }</c> - RowIdKey, which a column's key (a GUID) never is. A grid
    /// without it stores, reads and writes its rows exactly as before (no "id" is ever written, one sent is dropped).
    /// 1. <b>Taken from a page</b> (Accept - a start form, a task, a preview, ?fill=): a row keeps the Id it was sent with only
    /// when the form taken into already holds a row of that Id in that grid (this process's stored rows) and only its first time
    /// in the rows sent; every other row - a new one, an Id this grid never had (another process's, made up), a repeat - gets a
    /// new Id. The browser is never trusted with an Id.
    /// 2. <b>Set by process code</b> (FromForm: an action, a Post-work, a Pre-work, [FieldStates] taking a table back): the Id as
    /// the code left it - any Id; an empty one, or one a row above it in the list has already, gets a new Id, written back on
    /// the row object, so the code that runs next (the step's Post-work after the action's code) sees it.
    /// 3. <b>A list from elsewhere</b> (FromForm with newRowIds - a sub-process's start form, [Defaults] -, and TrySet - a
    /// lookup's Fill of the whole list): every row a new Id; the objects given are not changed. (?fill= and a row or start
    /// button's Fill come in through rule 1 on a form with no rows yet: new Ids too.)
    /// Reading (ToForm) gives each row its stored Id; a row stored before its grid had [RowId] reads Guid.Empty and gets its Id
    /// by rule 1 or 2 the next time it is taken.
    /// </para>
    /// </summary>
    public sealed class FormValues
    {
        private readonly Dictionary<Guid, JsonElement> values;

        private FormValues(Dictionary<Guid, JsonElement> values) => this.values = values;

        public static FormValues Parse(string? json)
        {
            if (string.IsNullOrWhiteSpace(json))
                return new FormValues(new Dictionary<Guid, JsonElement>());
            var raw = JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(json) ?? new();
            var parsed = new Dictionary<Guid, JsonElement>();
            foreach (var (key, value) in raw)
                if (Guid.TryParse(key, out var id))
                    parsed[id] = value.Clone();
            return new FormValues(parsed);
        }

        // Letters are stored as they are ("Berberoğlu", not "Berberoğlu"; owner, 2026-12-02): the stored JSON is read
        // by people and by SQL (the WorkflowInstanceValues views). Rows written before keep their escapes - the same value.
        private static readonly JsonSerializerOptions Stored = new() { Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

        public string ToJson() =>
            JsonSerializer.Serialize(values.ToDictionary(v => v.Key.ToString("D"), v => v.Value), Stored);

        public JsonElement? Get(Guid fieldId) => values.TryGetValue(fieldId, out var value) ? value : null;

        /// <summary>These fields only, each present (a field without a value as null): what a submitted step keeps.</summary>
        public FormValues Only(IEnumerable<Guid> fieldIds) =>
            new(fieldIds.Distinct().ToDictionary(id => id, id => Get(id)?.Clone() ?? JsonSerializer.SerializeToElement<object?>(null)));

        /// <summary>A copy to try values on (the page rules decide on the submitted values before they are taken).</summary>
        public FormValues Clone() => new(values.ToDictionary(v => v.Key, v => v.Value.Clone()));

        /// <summary>The step's own modes (field -> ReadOnly/Editable/Required; missing = hidden).</summary>
        public static Dictionary<Guid, string> ModesOf(TemplateWorkflowStep step) =>
            step.TemplateWorkflowStepFields.ToDictionary(r => r.Templateworkflowfieldid, r => r.Mode);

        /// <summary>
        /// Takes the submitted values of the fields the step may edit; everything else is ignored.
        /// Returns the messages for the user (empty when all is well).
        /// </summary>
        public List<string> Accept(TemplateWorkflowStep step, IReadOnlyDictionary<Guid, TemplateWorkflowField> fields, IReadOnlyDictionary<Guid, JsonElement>? submitted,
            IReadOnlySet<Guid>? rowIdTables = null) =>
            Accept(ModesOf(step), fields, submitted, null, rowIdTables);

        /// <summary>
        /// Takes the submitted values of the fields editable in these modes (the step's own, narrowed by
        /// the process code's [FieldStates]); hidden, read-only and computed fields keep their value.
        /// computedColumns (SDK 1.17): table columns the code computes - their submitted cells are not taken. rowIdTables (SDK
        /// 1.18; CompiledProcess.RowIdTables): the grids whose rows carry an Id - rule 1 of the class's summary.
        /// </summary>
        public List<string> Accept(IReadOnlyDictionary<Guid, string> modes, IReadOnlyDictionary<Guid, TemplateWorkflowField> fields, IReadOnlyDictionary<Guid, JsonElement>? submitted,
            IReadOnlySet<Guid>? computedColumns = null, IReadOnlySet<Guid>? rowIdTables = null)
        {
            var errors = new List<string>();
            foreach (var (fieldId, mode) in modes.Where(m => FieldModes.CanEdit(m.Value)))
            {
                if (!fields.TryGetValue(fieldId, out var field) || field.Isdeleted)
                    continue;
                if (submitted is not null && submitted.TryGetValue(field.Id, out var raw))
                {
                    if (field.Datatype == FieldDataTypes.Table)
                    {
                        var rowErrors = new List<string>();
                        // The Ids this grid's stored rows have: the only ones a row sent may keep.
                        var known = rowIdTables?.Contains(field.Id) == true ? RowIds(Get(field.Id)) : null;
                        values[field.Id] = TableRows(field, fields, raw, rowErrors, computedColumns, known);
                        errors.AddRange(rowErrors);
                    }
                    else if (!TryConvert(field.Datatype, raw, out var value))
                    {
                        errors.Add(Text.Of("engine.fieldNotValid", new { field = field.Label, expectation = Expectation(field.Datatype) }));
                        continue;
                    }
                    else
                        values[field.Id] = Normalize(field.Datatype, value);
                }
                if (mode == FieldModes.Required && IsEmpty(Get(field.Id)))
                    errors.Add(Text.Of("engine.fieldRequired", new { field = field.Label }));
            }
            return errors;
        }

        // ---- Form objects of process code ---------------------------------------------------------

        /// <summary>A new form object of the process code, filled from the values (a table: a list of row objects).</summary>
        public object ToForm(CompiledProcess code)
        {
            var form = Activator.CreateInstance(code.FormType!)!;
            foreach (var (fieldId, property) in code.Fields)
            {
                var stored = Get(fieldId);
                if (stored is JsonElement element && TryRead(element, property.PropertyType, out var value))
                    property.SetValue(form, value);
            }
            return form;
        }

        // ---- Tables: an array of rows, each row column GUID -> value (the column's normal form) --------

        /// <summary>The key a grid row's Id is stored under in its row (SDK 1.18): never a column's, whose keys are GUIDs.</summary>
        public const string RowIdKey = "id";

        /// <summary>
        /// The [RowId] property of a grid's row class (SDK 1.18): one public Guid property with a setter; null when it has none -
        /// its rows carry no Id - or when it is not that one Guid (ProcessCatalog names the mistake).
        /// </summary>
        public static System.Reflection.PropertyInfo? RowIdOf(Type rowType)
        {
            var marked = rowType.GetProperties().Where(p => p.IsDefined(typeof(App.Sdk.RowIdAttribute), false)).ToList();
            return marked is [var only] && only.PropertyType == typeof(Guid) && only.CanRead && only.CanWrite ? only : null;
        }

        // The Ids of stored rows (a grid's value), those that are one.
        private static HashSet<Guid> RowIds(JsonElement? stored)
        {
            var ids = new HashSet<Guid>();
            if (stored is { ValueKind: JsonValueKind.Array } rows)
                foreach (var row in rows.EnumerateArray())
                    if (StoredId(row) is Guid id)
                        ids.Add(id);
            return ids;
        }

        private static Guid? StoredId(JsonElement row) =>
            row.ValueKind == JsonValueKind.Object && row.TryGetProperty(RowIdKey, out var id) && id.ValueKind == JsonValueKind.String
                && Guid.TryParse(id.GetString(), out var parsed) && parsed != Guid.Empty
                ? parsed
                : null;

        // A row as stored: its Id first (a grid whose rows carry one), then its cells.
        private static Dictionary<string, JsonElement> WithId(Guid? id, Dictionary<string, JsonElement> cells)
        {
            if (id is not Guid rowId)
                return cells;
            var row = new Dictionary<string, JsonElement> { [RowIdKey] = JsonSerializer.SerializeToElement(rowId.ToString("D")) };
            foreach (var (key, cell) in cells)
                row[key] = cell;
            return row;
        }

        // Rows as submitted: empty rows dropped, every cell converted by its column's type; errors say
        // row and column ("Expenses" row 2: "Amount" must be a number). A computed column's cells are left out (skipped).
        // known (a grid whose rows carry an Id): the Ids of its stored rows - a row keeps the Id it was sent with only when it is
        // one of them and only once; any other row gets a new one (rule 1).
        private static JsonElement TableRows(TemplateWorkflowField table, IReadOnlyDictionary<Guid, TemplateWorkflowField> fields, JsonElement raw, List<string> errors,
            IReadOnlySet<Guid>? skipped = null, IReadOnlySet<Guid>? known = null)
        {
            var columns = fields.Values.Where(c => c.Parentfieldid == table.Id && !c.Isdeleted && skipped?.Contains(c.Id) != true).ToList();
            var rows = new List<Dictionary<string, JsonElement>>();
            var given = new HashSet<Guid>();
            if (raw.ValueKind == JsonValueKind.Array)
            {
                var number = 0;
                foreach (var submittedRow in raw.EnumerateArray())
                {
                    number++;
                    if (submittedRow.ValueKind != JsonValueKind.Object)
                        continue;
                    var row = new Dictionary<string, JsonElement>();
                    foreach (var column in columns)
                    {
                        if (!submittedRow.TryGetProperty(column.Id.ToString(), out var cell) && !submittedRow.TryGetProperty(column.Id.ToString("D").ToUpperInvariant(), out cell))
                            continue;
                        if (!TryConvert(column.Datatype, cell, out var value))
                            errors.Add(Text.Of("engine.cellNotValid", new { table = table.Label, number, column = column.Label, expectation = Expectation(column.Datatype) }));
                        else if (value is not null)
                            row[column.Id.ToString("D")] = Normalize(column.Datatype, value);
                    }
                    if (row.Count == 0)
                        continue;
                    if (known is null)
                        rows.Add(row);
                    else
                    {
                        var id = StoredId(submittedRow) is Guid sent && known.Contains(sent) && given.Add(sent) ? sent : NewRowId(given);
                        rows.Add(WithId(id, row));
                    }
                }
            }
            else if (raw.ValueKind is not (JsonValueKind.Null or JsonValueKind.Undefined))
                errors.Add(Text.Of("engine.tableNotRows", new { table = table.Label }));
            return JsonSerializer.SerializeToElement(rows);
        }

        // A new row Id, not one of those given in the same list.
        private static Guid NewRowId(HashSet<Guid> given)
        {
            var id = Guid.NewGuid();
            given.Add(id);
            return id;
        }

        // A List<Row> from stored rows: each Row property with [Field("column-guid")] gets its cell, and the [RowId] property its Id.
        private static bool TryReadRows(JsonElement element, Type listType, out object? value)
        {
            value = null;
            if (element.ValueKind != JsonValueKind.Array)
                return element.ValueKind is JsonValueKind.Null or JsonValueKind.Undefined;
            var rowType = listType.GetGenericArguments()[0];
            var list = (System.Collections.IList)Activator.CreateInstance(listType)!;
            var cells = RowProperties(rowType);
            var rowId = RowIdOf(rowType);
            foreach (var stored in element.EnumerateArray())
            {
                var row = Activator.CreateInstance(rowType)!;
                foreach (var (columnId, property) in cells)
                    if (stored.ValueKind == JsonValueKind.Object && stored.TryGetProperty(columnId.ToString("D"), out var cell) && TryRead(cell, property.PropertyType, out var cellValue))
                        property.SetValue(row, cellValue);
                if (rowId is not null && StoredId(stored) is Guid id)
                    rowId.SetValue(row, id);
                list.Add(row);
            }
            value = list;
            return true;
        }

        // Stored rows from a List<Row> the process code set (column types from the fields). A row class with [RowId]: each row's
        // Id as the code left it, an empty or repeated one a new Id written back on the row (rule 2); newIds: every row a new Id,
        // the rows given unchanged (rule 3).
        private static JsonElement NormalizeRows(System.Collections.IEnumerable rows, IReadOnlyDictionary<Guid, TemplateWorkflowField> fields, bool newIds = false)
        {
            var result = new List<Dictionary<string, JsonElement>>();
            var given = new HashSet<Guid>();
            foreach (var row in rows)
            {
                if (row is null)
                    continue;
                var cells = new Dictionary<string, JsonElement>();
                foreach (var (columnId, property) in RowProperties(row.GetType()))
                    if (fields.TryGetValue(columnId, out var column) && property.GetValue(row) is { } cellValue)
                        cells[columnId.ToString("D")] = Normalize(column.Datatype, cellValue);
                Guid? id = null;
                if (RowIdOf(row.GetType()) is { } rowId)
                {
                    if (newIds)
                        id = NewRowId(given);
                    else
                    {
                        var kept = (Guid)rowId.GetValue(row)!;
                        id = kept != Guid.Empty && given.Add(kept) ? kept : NewRowId(given);
                        if (id != kept)
                            rowId.SetValue(row, id);
                    }
                }
                result.Add(WithId(id, cells));
            }
            return JsonSerializer.SerializeToElement(result);
        }

        private static List<(Guid ColumnId, System.Reflection.PropertyInfo Property)> RowProperties(Type rowType) =>
            rowType.GetProperties()
                .Select(p => (Property: p, Marker: p.GetCustomAttributes(typeof(App.Sdk.FieldAttribute), false).FirstOrDefault() as App.Sdk.FieldAttribute))
                .Where(x => x.Marker is not null && x.Property.CanWrite)
                .Select(x => (x.Marker!.FieldId, x.Property))
                .ToList();

        /// <summary>Takes back what an action handler set on the form (computed fields).</summary>
        public void FromForm(CompiledProcess code, object form, IReadOnlyDictionary<Guid, TemplateWorkflowField> fields, bool newRowIds = false) =>
            FromForm(code, form, fields, code.Fields.Keys, newRowIds);

        /// <summary>
        /// Takes back only these fields from the form (defaults, computed values). newRowIds: the form came from elsewhere (a
        /// sub-process's start form, [Defaults]) - every grid row gets a new Id (rule 3); otherwise rule 2.
        /// </summary>
        public void FromForm(CompiledProcess code, object form, IReadOnlyDictionary<Guid, TemplateWorkflowField> fields, IEnumerable<Guid> only, bool newRowIds = false)
        {
            foreach (var fieldId in only)
                if (code.Fields.TryGetValue(fieldId, out var property) && fields.TryGetValue(fieldId, out var field))
                    values[fieldId] = field.Datatype == FieldDataTypes.Table
                        ? property.GetValue(form) is System.Collections.IEnumerable rows ? NormalizeRows(rows, fields, newRowIds) : Normalize(field.Datatype, null)
                        : Normalize(field.Datatype, property.GetValue(form));
        }

        /// <summary>
        /// Sets one value as the backend decided it (a [FieldDefault] answer, a lookup's value and fills), in the field's normal
        /// form; false when it does not fit the field.
        /// </summary>
        public bool TrySet(TemplateWorkflowField field, object? value, IReadOnlyDictionary<Guid, TemplateWorkflowField>? fields = null)
        {
            // A table from process code (a lookup's fill): its List<Row>, each row by its columns' GUIDs. fields: the
            // columns' types; without them a table is not set. A list from elsewhere: its rows get new Ids (rule 3).
            if (field.Datatype == FieldDataTypes.Table)
            {
                if (value is null)
                    values[field.Id] = Normalize(field.Datatype, null);
                else if (fields is not null && value is System.Collections.IEnumerable rows && value is not string)
                    values[field.Id] = NormalizeRows(rows, fields, newIds: true);
                else
                    return false;
                return true;
            }
            // A Date from process code is the form property's type, a DateTime: it keeps its day, as FromForm writes it. As
            // JSON its time of day ("2026-11-28T00:00:00") is not a day, and the value was dropped (until 2026-12-01).
            if (field.Datatype == FieldDataTypes.Date && value is DateTime day)
            {
                values[field.Id] = Normalize(field.Datatype, day);
                return true;
            }
            var element = JsonSerializer.SerializeToElement(value);
            if (!TryConvert(field.Datatype, element, out var converted))
                return false;
            values[field.Id] = Normalize(field.Datatype, converted);
            return true;
        }

        // ---- Conversion ------------------------------------------------------------------------

        private static bool TryConvert(string dataType, JsonElement raw, out object? value)
        {
            value = null;
            if (raw.ValueKind is JsonValueKind.Null or JsonValueKind.Undefined)
                return true;
            if (raw.ValueKind == JsonValueKind.String && string.IsNullOrWhiteSpace(raw.GetString()))
                return true;

            switch (dataType)
            {
                case FieldDataTypes.Text:
                    value = raw.ValueKind == JsonValueKind.String ? raw.GetString()!.Trim() : raw.ToString();
                    return true;
                case FieldDataTypes.Number:
                    if (raw.ValueKind == JsonValueKind.Number && raw.TryGetInt64(out var number)
                        || raw.ValueKind == JsonValueKind.String && long.TryParse(raw.GetString(), NumberStyles.Integer, CultureInfo.InvariantCulture, out number))
                    {
                        value = number;
                        return true;
                    }
                    return false;
                case FieldDataTypes.Decimal:
                    if (raw.ValueKind == JsonValueKind.Number && raw.TryGetDecimal(out var amount)
                        || raw.ValueKind == JsonValueKind.String && decimal.TryParse(raw.GetString(), NumberStyles.Number, CultureInfo.InvariantCulture, out amount))
                    {
                        value = amount;
                        return true;
                    }
                    return false;
                case FieldDataTypes.Date:
                    if (raw.ValueKind == JsonValueKind.String
                        && DateTime.TryParseExact(raw.GetString(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date))
                    {
                        value = date;
                        return true;
                    }
                    return false;
                // A moment (2026-11-28): the page sends it in UTC ("...Z") from the person's own clock; one without a zone
                // (process code, a table's column) is UTC already, as every time in the product.
                case FieldDataTypes.DateTime:
                    if (raw.ValueKind == JsonValueKind.String && Moment(raw.GetString()) is { } moment)
                    {
                        value = moment;
                        return true;
                    }
                    return false;
                case FieldDataTypes.Bool:
                    if (raw.ValueKind is JsonValueKind.True or JsonValueKind.False)
                    {
                        value = raw.GetBoolean();
                        return true;
                    }
                    if (raw.ValueKind == JsonValueKind.String && bool.TryParse(raw.GetString(), out var flag))
                    {
                        value = flag;
                        return true;
                    }
                    return false;
                case FieldDataTypes.Reference:
                    if (ReadReference(raw) is { } chosen)
                    {
                        value = chosen;
                        return true;
                    }
                    return false;
                case FieldDataTypes.Files:
                    if (ReadFiles(raw) is { } files)
                    {
                        value = files;
                        return true;
                    }
                    return false;
                default:
                    return false;
            }
        }

        // A chosen record as page.js, a lookup or the process code gives it: { id, text } (any letter case).
        private static App.Sdk.Reference? ReadReference(JsonElement raw)
        {
            if (raw.ValueKind != JsonValueKind.Object)
                return null;
            string? Property(string name) => raw.EnumerateObject()
                .Where(p => p.Name.Equals(name, StringComparison.OrdinalIgnoreCase))
                .Select(p => p.Value.ValueKind == JsonValueKind.String ? p.Value.GetString() : p.Value.ToString())
                .FirstOrDefault();
            return Guid.TryParse(Property("id"), out var id) ? new App.Sdk.Reference(id, Property("text") ?? string.Empty) : null;
        }

        // Files as the page, a lookup or the process code gives them: [{ id, name, url? }] (the link is not kept).
        private static List<App.Sdk.FileRef>? ReadFiles(JsonElement raw)
        {
            if (raw.ValueKind != JsonValueKind.Array)
                return null;
            var files = new List<App.Sdk.FileRef>();
            foreach (var item in raw.EnumerateArray())
            {
                if (item.ValueKind != JsonValueKind.Object)
                    return null;
                string? Property(string name) => item.EnumerateObject()
                    .Where(p => p.Name.Equals(name, StringComparison.OrdinalIgnoreCase) && p.Value.ValueKind == JsonValueKind.String)
                    .Select(p => p.Value.GetString())
                    .FirstOrDefault();
                if (!Guid.TryParse(Property("id"), out var id))
                    return null;
                if (files.All(f => f.Id != id))
                    files.Add(new App.Sdk.FileRef(id, Property("name") ?? string.Empty));
            }
            return files;
        }

        /// <summary>
        /// A stored value as a screen gets it: as it is, except a Files field's, which goes as FileRefs - each written with a
        /// short-lived link (the screen sending it has decided the viewer sees it). The one place for it: pages and lookups.
        /// </summary>
        public static object? ForScreen(string dataType, JsonElement value) =>
            value.ValueKind is JsonValueKind.Null or JsonValueKind.Undefined ? null
            : dataType == FieldDataTypes.Files ? ReadFiles(value)
            : value;

        private static JsonElement Normalize(string dataType, object? value) => value switch
        {
            List<App.Sdk.FileRef> files => JsonSerializer.SerializeToElement(files.Select(f => new { id = f.Id, name = f.Name })),
            null => JsonSerializer.SerializeToElement<object?>(null),
            DateTime date when dataType == FieldDataTypes.Date => JsonSerializer.SerializeToElement(date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)),
            DateTime moment when dataType == FieldDataTypes.DateTime => JsonSerializer.SerializeToElement(MomentText(moment)),
            DateOnly day => JsonSerializer.SerializeToElement(day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)),
            App.Sdk.Reference chosen => JsonSerializer.SerializeToElement(new { id = chosen.Id, text = chosen.Text }),
            _ => JsonSerializer.SerializeToElement(value, value.GetType())
        };

        // Stored values are already normal; this only turns them into the property's CLR type.
        private static bool TryRead(JsonElement element, Type propertyType, out object? value)
        {
            value = null;
            if (element.ValueKind is JsonValueKind.Null or JsonValueKind.Undefined)
                return true;
            var type = Nullable.GetUnderlyingType(propertyType) ?? propertyType;
            if (type == typeof(List<App.Sdk.FileRef>))
            {
                value = ReadFiles(element);
                return value is not null;
            }
            if (type.IsGenericType && type.GetGenericTypeDefinition() == typeof(List<>) && element.ValueKind == JsonValueKind.Array)
                return TryReadRows(element, type, out value);
            try
            {
                // A Date's "yyyy-MM-dd", or a DateTime's moment ("...Z": UTC, as process code gets every time).
                if (type == typeof(DateTime))
                    value = DateTime.TryParseExact(element.GetString(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var day) ? day
                        : Moment(element.GetString()) ?? throw new FormatException("Not a date.");
                else if (type == typeof(DateOnly))
                    value = DateOnly.ParseExact(element.GetString()!, "yyyy-MM-dd", CultureInfo.InvariantCulture);
                else if (type == typeof(App.Sdk.Reference))
                    value = ReadReference(element);
                else
                    value = element.Deserialize(type);
                return true;
            }
            catch (Exception)
            {
                return false;
            }
        }

        /// <summary>
        /// A moment as UTC (Kind Utc): text with a zone ("...Z", "+03:00") is turned to UTC; without one it is UTC already. Null
        /// when it is not a moment.
        /// </summary>
        public static DateTime? Moment(string? text) =>
            DateTimeOffset.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AllowWhiteSpaces, out var moment)
                ? DateTime.SpecifyKind(moment.UtcDateTime, DateTimeKind.Utc)
                : null;

        /// <summary>A moment's stored text: UTC to the second, "2026-11-28T09:30:00Z" (a time without a kind is UTC).</summary>
        public static string MomentText(DateTime moment) =>
            (moment.Kind == DateTimeKind.Local ? moment.ToUniversalTime() : moment).ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture);

        private static bool IsEmpty(JsonElement? value) =>
            value is null
            || value.Value.ValueKind is JsonValueKind.Null or JsonValueKind.Undefined
            || value.Value.ValueKind == JsonValueKind.Array && value.Value.GetArrayLength() == 0
            || value.Value.ValueKind == JsonValueKind.String && string.IsNullOrWhiteSpace(value.Value.GetString());

        private static string Expectation(string dataType) => dataType switch
        {
            FieldDataTypes.Number => Text.Of("engine.mustBeWholeNumber"),
            FieldDataTypes.Decimal => Text.Of("engine.mustBeNumber"),
            FieldDataTypes.Date => Text.Of("engine.mustBeDate"),
            FieldDataTypes.DateTime => Text.Of("engine.mustBeDateTime"),
            FieldDataTypes.Bool => Text.Of("engine.mustBeYesNo"),
            FieldDataTypes.Reference => Text.Of("engine.mustBeChosen"),
            FieldDataTypes.Files => Text.Of("engine.mustBeFiles"),
            _ => Text.Of("engine.isNotValid")
        };
    }
}
