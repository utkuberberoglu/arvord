using System.Linq.Expressions;
using System.Reflection;

namespace App.Sdk
{
    // Page hooks (SDK 1.1, added without changing anything from 1.0). A process's page shows its
    // fields; these methods let the process code decide, from the data, what the page does:
    //
    //   [FieldStates] public void States(PageRequest<TForm> request)       - narrow what a step shows
    //   [Defaults]    public void Defaults(PageRequest<TForm> request)     - fill the first request
    //   [Lookup("<field-guid>")]
    //                 public IEnumerable<LookupItem<TForm>> Items(LookupRequest<TForm> request)
    //   [Validate]    public void Validate(ValidationRequest<TForm> request) - refuse bad values
    //
    // Fields are named with a lambda on the form (f => f.Amount): the [Field] GUID behind the property
    // is what the core uses, so renaming a property never breaks a page.

    /// <summary>
    /// Marks the method that narrows how the current step shows the fields, from the data
    /// (<c>public void Name(PageRequest&lt;TForm&gt; request)</c>). It can only narrow what the step's
    /// settings allow (hide, make read-only, require); it runs on every page load and change.
    /// </summary>
    [AttributeUsage(AttributeTargets.Method, Inherited = false)]
    public sealed class FieldStatesAttribute : Attribute;

    /// <summary>
    /// Marks the method that fills the form before the first request is sent
    /// (<c>public void Name(PageRequest&lt;TForm&gt; request)</c>): set request.Form's properties.
    /// </summary>
    [AttributeUsage(AttributeTargets.Method, Inherited = false)]
    public sealed class DefaultsAttribute : Attribute;

    /// <summary>
    /// Marks the method that checks the values when an action is taken
    /// (<c>public void Name(ValidationRequest&lt;TForm&gt; request)</c>): call request.Error(...).
    /// </summary>
    [AttributeUsage(AttributeTargets.Method, Inherited = false)]
    public sealed class ValidateAttribute : Attribute;

    /// <summary>
    /// Marks the method that lists the choices of one field (a list or a search box); the GUID is
    /// the field's Id. Signature:
    /// <c>public IEnumerable&lt;LookupItem&lt;TForm&gt;&gt; Name(LookupRequest&lt;TForm&gt; request)</c>.
    /// </summary>
    [AttributeUsage(AttributeTargets.Method, Inherited = false)]
    public sealed class LookupAttribute(string fieldId) : Attribute
    {
        public Guid FieldId { get; } = Guid.Parse(fieldId);
    }

    /// <summary>
    /// SDK 1.5. Marks the method that gives one field its value where nobody fills it: on a step
    /// where the field is read-only and still empty, the core calls it and writes the answer on the
    /// server (for a record-picking field: the Reference, its Id and text, typically read with
    /// FirstOrDefault). The GUID is the field's Id. Signature:
    /// <c>public &lt;the field's type&gt; Name(PageRequest&lt;TForm&gt; request)</c>; null leaves it empty. A Date field
    /// takes a DateTime or a DateOnly and keeps its day.
    /// </summary>
    [AttributeUsage(AttributeTargets.Method, Inherited = false)]
    public sealed class FieldDefaultAttribute(string fieldId) : Attribute
    {
        public Guid FieldId { get; } = Guid.Parse(fieldId);

        /// <summary>
        /// SDK 1.6. True: written again on every step where the field is read-only, not only while it
        /// is empty (e.g. "the person acting now"); what the step's action saves is kept.
        /// </summary>
        public bool Refresh { get; set; }
    }

    /// <summary>How a field is narrowed on the current step (see <see cref="PageRequest{TForm}"/>).</summary>
    public enum FieldState
    {
        Hidden,
        ReadOnly,
        Required,
        /// <summary>Read-only, its value set by the code (a total, a count): the value the user sends is ignored.</summary>
        Computed
    }

    /// <summary>What [FieldStates] and [Defaults] get: the form (set properties to fill or compute), the context, and the narrowing calls.</summary>
    public sealed class PageRequest<TForm>(TForm form, IFlowContext context) where TForm : class
    {
        private readonly Dictionary<Guid, FieldState> states = new();

        public TForm Form { get; } = form;
        public IFlowContext Context { get; } = context;

        public void Hide(Expression<Func<TForm, object?>> field) => states[FieldIds.Of(field)] = FieldState.Hidden;
        public void ReadOnly(Expression<Func<TForm, object?>> field) => Narrow(FieldIds.Of(field), FieldState.ReadOnly);
        public void Require(Expression<Func<TForm, object?>> field) => Narrow(FieldIds.Of(field), FieldState.Required);

        /// <summary>The field shows the value this method sets on the form, read-only.</summary>
        public void Computed(Expression<Func<TForm, object?>> field) => Narrow(FieldIds.Of(field), FieldState.Computed);

        /// <summary>
        /// SDK 1.17: a column of an editable table shows the value this method sets in each row, read-only there (what the
        /// user types in it is ignored); the rest of the row stays editable. Name it on the table's row class:
        /// request.ComputedColumn&lt;LineRow&gt;(r =&gt; r.Total). Set the values on request.Form's rows.
        /// </summary>
        public void ComputedColumn<TRow>(Expression<Func<TRow, object?>> column) where TRow : class =>
            Narrow(FieldIds.Of(column), FieldState.Computed);

        /// <summary>For the core: what was asked, by field GUID.</summary>
        public IReadOnlyDictionary<Guid, FieldState> States => states;

        // Hidden wins over everything; otherwise the last call counts.
        private void Narrow(Guid id, FieldState state)
        {
            if (!states.TryGetValue(id, out var current) || current != FieldState.Hidden)
                states[id] = state;
        }
    }

    /// <summary>What a [Lookup] method gets: the search text (empty: the first choices), the form so far and the context.</summary>
    public sealed class LookupRequest<TForm>(TForm form, IFlowContext context, string query) where TForm : class
    {
        public TForm Form { get; } = form;
        public IFlowContext Context { get; } = context;
        public string Query { get; } = query;
    }

    /// <summary>
    /// One choice: the value stored in the field, the text shown, an optional detail, and other
    /// fields to fill when it is chosen (e.g. choosing a person fills their department).
    /// </summary>
    public sealed class LookupItem<TForm>(object value, string text, string? detail = null) where TForm : class
    {
        private readonly Dictionary<Guid, object?> fills = new();

        public object Value { get; } = value;
        public string Text { get; } = text;
        public string? Detail { get; } = detail;

        public LookupItem<TForm> Fill(Expression<Func<TForm, object?>> field, object? value)
        {
            fills[FieldIds.Of(field)] = value;
            return this;
        }

        /// <summary>
        /// SDK 1.17, for a [Lookup] on a table's column (one choice per row): another column of the same row to fill when it
        /// is chosen, named on the row class - .FillColumn&lt;LineRow&gt;(r =&gt; r.ItemName, item.Name).
        /// </summary>
        public LookupItem<TForm> FillColumn<TRow>(Expression<Func<TRow, object?>> column, object? value) where TRow : class
        {
            fills[FieldIds.Of(column)] = value;
            return this;
        }

        /// <summary>For the core: the fields to fill, by field GUID.</summary>
        public IReadOnlyDictionary<Guid, object?> Fills => fills;
    }

    /// <summary>What [Validate] gets when an action is taken: the values and the context (ActionId).</summary>
    public sealed class ValidationRequest<TForm>(TForm form, IFlowContext context, string? comment) where TForm : class
    {
        private readonly List<(Guid? Field, string Message)> errors = new();

        public TForm Form { get; } = form;
        public IFlowContext Context { get; } = context;
        [Obsolete("Steps have no comment since SDK 1.9 (2026-10-03); always null.")]
        public string? Comment { get; } = comment;

        /// <summary>A problem with one field (plain English, one sentence); the action is refused.</summary>
        public void Error(Expression<Func<TForm, object?>> field, string message) => errors.Add((FieldIds.Of(field), message));

        /// <summary>A problem with the request as a whole; the action is refused.</summary>
        public void Error(string message) => errors.Add((null, message));

        /// <summary>For the core: the problems found.</summary>
        public IReadOnlyList<(Guid? Field, string Message)> Errors => errors;
    }

    /// <summary>The [Field] GUID behind a form property named with a lambda.</summary>
    internal static class FieldIds
    {
        public static Guid Of<TForm>(Expression<Func<TForm, object?>> field)
        {
            var body = field.Body is UnaryExpression { NodeType: ExpressionType.Convert } convert ? convert.Operand : field.Body;
            if (body is MemberExpression { Member: PropertyInfo property } && property.GetCustomAttribute<FieldAttribute>() is { } marker)
                return marker.FieldId;
            throw new ArgumentException($"{field} is not a form field (a property with [Field(\"...\")]).", nameof(field));
        }
    }
}
