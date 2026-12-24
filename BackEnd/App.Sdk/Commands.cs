using System.Globalization;

namespace App.Sdk
{
    // Named commands (SDK 1.2; 1.3 merged queries into them): the one way a page's script reaches the
    // process's C# code. page.js calls them by name - page.command("projects", { q }) - and only by
    // name: no SQL or table name ever comes from the browser. The process's C# code answers:
    //
    //   [Command("projects")] public object Projects(CommandRequest<TForm> request)
    //
    // A command may read and write (the process developer decides); its writes share one transaction
    // and are kept only when it finishes without failing. It returns anything that serializes to JSON
    // (a list of models, one model, a number...) or a CommandResult: CommandResult.Ok(data), or
    // CommandResult.Fail("message") to refuse - nothing it wrote is kept and page.js gets the message.

    /// <summary>Marks a named command of the process's pages; the name is what page.js calls.</summary>
    [AttributeUsage(AttributeTargets.Method, Inherited = false)]
    public sealed class CommandAttribute(string name) : Attribute
    {
        public string Name { get; } = name;

        /// <summary>
        /// SDK 1.17: the command only reads. It runs without writing (a write fails it, for everyone), and on a task page
        /// anyone who may see the process may run it - its initiator, the people above, earlier actors, its watchers -
        /// not only the person who can act on the task now. For what a page shows (where the process is, its history).
        /// </summary>
        public bool ReadOnly { get; set; }
    }

    /// <summary>
    /// A list page of the process's data (SDK 1.14), in the menu next to its process (in the process's group): the method answers its rows, read straight
    /// from the tables. Signature as a command's: <c>public &lt;rows&gt; Name(CommandRequest&lt;TForm&gt; request)</c>
    /// (read only; Form is empty, the context has no request). Args: "filter" (one of Filters, empty: the first),
    /// "q" (the search box) and "parent" (a row's Id when it is opened: its rows below - a tree). Each row has an Id;
    /// HasChildren: it can be opened. Who sees the list: whoever may start this process, and administrators.
    ///
    ///   [DataList("&lt;list-guid&gt;", "Stock", Columns = "Code,Name,Ready,Total",
    ///             Labels = "Code,Name,Ready for sale,Total", Filters = "All,For sale,Not for sale")]
    ///   public object Stock(CommandRequest&lt;ItemCardFormData&gt; request) { ... }
    /// </summary>
    [AttributeUsage(AttributeTargets.Method, Inherited = false)]
    public sealed class DataListAttribute(string listId, string title) : Attribute
    {
        public Guid ListId { get; } = Guid.Parse(listId);
        public string Title { get; } = title;
        /// <summary>The rows' properties shown, in order, comma separated.</summary>
        public string Columns { get; set; } = "";
        /// <summary>The columns' headings, in the same order (empty: the property names).</summary>
        public string Labels { get; set; } = "";
        /// <summary>The filters offered (comma separated); the chosen one arrives as Args["filter"].</summary>
        public string Filters { get; set; } = "";
    }

    /// <summary>
    /// A button on each row of a [DataList] or of a report's [Command] (its rows in a &lt;bpm-tree&gt;) (SDK 1.14): it starts
    /// another process with its start form already filled from the row - from a report to the work (Stock report → Count
    /// for this item). Put it next to [DataList] or [Command], once per button. Fill: "Field=RowProperty" pairs separated by ';' (the target form's property names); a table's column is
    /// "Table.Column=RowProperty" (one row). A filled field that lists choices ([Lookup]) is taken as chosen, so what comes
    /// with the choice is filled too. When: a yes/no row property; the button shows only where it is true. Only whoever may
    /// start the target process sees the button.
    ///
    ///   [RowAction(typeof(StockCountProcess), "Count", Fill = "Counts.ItemCode=Code")]
    /// </summary>
    [AttributeUsage(AttributeTargets.Method, AllowMultiple = true, Inherited = false)]
    public sealed class RowActionAttribute(Type process, string label) : Attribute
    {
        public Type Process { get; } = process;
        public string Label { get; } = label;
        public string Fill { get; set; } = "";
        public string When { get; set; } = "";
    }

    /// <summary>
    /// A button on the process's pages that starts another process (SDK 1.17) - a report's "New item" - as [RowAction] is on
    /// a row: put it on the [Process] class, once per button. Only whoever may start the target process now sees it. Fill:
    /// "Field=ThisFormField" pairs separated by ';' - the target form's property, then this form's field whose value on the
    /// page goes in it; a table's column is "Table.Column=ThisFormField" (one row). A filled field that lists choices
    /// ([Lookup]) is taken as chosen, as for a row button.
    ///
    ///   [StartButton(typeof(ItemCardProcess), "New item")]
    ///   [StartButton(typeof(PurchaseProcess), "New purchase", Fill = "Supplier=Supplier")]
    /// </summary>
    [AttributeUsage(AttributeTargets.Class, AllowMultiple = true, Inherited = false)]
    public sealed class StartButtonAttribute(Type process, string label) : Attribute
    {
        public Type Process { get; } = process;
        public string Label { get; } = label;
        public string Fill { get; set; } = "";
    }

    /// <summary>What a named command gets: the arguments page.js sent, the values typed so far, the context.</summary>
    public sealed class CommandRequest<TForm>(TForm form, IFlowContext context, IReadOnlyDictionary<string, object?> args) where TForm : class
    {
        public TForm Form { get; } = form;
        public IFlowContext Context { get; } = context;
        /// <summary>page.js's arguments: strings, numbers (decimal), booleans or null.</summary>
        public IReadOnlyDictionary<string, object?> Args { get; } = args;

        /// <summary>An argument as the type asked for; default when missing or not convertible.</summary>
        public T? Arg<T>(string name) => Arguments.Read<T>(Args, name);
    }

    /// <summary>A command's answer when it may refuse: done (with data for page.js), or refused with a message for the user.</summary>
    public sealed class CommandResult
    {
        private CommandResult(bool failed, string? message, object? data)
        {
            Failed = failed;
            Message = message;
            Data = data;
        }

        public bool Failed { get; }
        public string? Message { get; }
        public object? Data { get; }

        public static CommandResult Ok(object? data = null) => new(false, null, data);

        /// <summary>Nothing the command wrote is saved; page.js gets the message.</summary>
        public static CommandResult Fail(string message) => new(true, message, null);
    }

    internal static class Arguments
    {
        public static T? Read<T>(IReadOnlyDictionary<string, object?> args, string name)
        {
            if (!args.TryGetValue(name, out var value) || value is null)
                return default;
            if (value is T typed)
                return typed;
            var target = Nullable.GetUnderlyingType(typeof(T)) ?? typeof(T);
            try
            {
                if (target == typeof(Guid))
                    return (T)(object)Guid.Parse(Convert.ToString(value, CultureInfo.InvariantCulture)!);
                if (target == typeof(DateTime))
                    return (T)(object)DateTime.Parse(Convert.ToString(value, CultureInfo.InvariantCulture)!, CultureInfo.InvariantCulture);
                return (T)Convert.ChangeType(value, target, CultureInfo.InvariantCulture);
            }
            catch (Exception)
            {
                return default;
            }
        }
    }
}
