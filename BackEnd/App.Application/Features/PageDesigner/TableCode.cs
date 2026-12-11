using App.Application.Features.Designer;
using System.Text;

namespace App.Application.Features.PageDesigner
{
    /// <summary>
    /// The C# of a new process table (Data panel → "+ Add table"): a [DataModel] class with a new GUID,
    /// its Id and the columns chosen in the dialog (SDK 1.7 attributes). Written once into
    /// Models/&lt;Name&gt;.cs; from then on the class is the developer's - the API makes the table from it.
    /// </summary>
    public static class TableCode
    {
        /// <summary>The column types the dialog offers, and the C# type each one is.</summary>
        public static readonly IReadOnlyDictionary<string, string> Types = new Dictionary<string, string>
        {
            ["Text"] = "string",
            ["Number"] = "int",
            ["Decimal"] = "decimal",
            ["Date"] = "DateTime",
            ["YesNo"] = "bool",
            ["Reference"] = "Guid",
        };

        public static string Write(ProcessClassNames names, string table, IReadOnlyList<TableColumnRequest> columns, Func<string, string> referenceType)
        {
            var process = names.ClassName.EndsWith("Process", StringComparison.Ordinal) ? names.ClassName[..^"Process".Length] : names.ClassName;
            var code = new StringBuilder();
            code.AppendLine("using App.Sdk;");
            code.AppendLine();
            code.AppendLine($"namespace {names.Namespace}");
            code.AppendLine("{");
            code.AppendLine("    /// <summary>");
            code.AppendLine($"    /// The table process.{process}_{table}, made from this class: add a property and the table gets the column.");
            code.AppendLine("    /// A column may be empty when its type has \"?\" (int?, string?). Other settings: [MaxLength], [Precision],");
            code.AppendLine("    /// [Index], [Unique], [Required], and [References(typeof(...))] on a Guid ...Id column.");
            code.AppendLine("    /// To rename, change or remove a column, use Edit table (Data panel → right-click the table): it changes this class");
            code.AppendLine("    /// and writes the migration that changes the table on every database.");
            code.AppendLine("    /// </summary>");
            code.AppendLine($"    [DataModel(\"{Guid.NewGuid()}\")]");
            code.AppendLine($"    public sealed class {table}");
            code.AppendLine("    {");
            code.AppendLine("        public Guid Id { get; set; }");
            foreach (var column in columns)
                code.AppendLine("        " + Property(column, referenceType));
            code.AppendLine("    }");
            code.AppendLine("}");
            return code.ToString();
        }

        /// <summary>
        /// A column as a property line of its class - the one form for "+ New table" and for a column "Edit table…" adds
        /// (2026-11-27): [References] for a reference, [MaxLength] for text with a length; NULL follows "?" (Required: none).
        /// </summary>
        public static string Property(TableColumnRequest column, Func<string, string> referenceType)
        {
            var attributes = new List<string>();
            if (column.Type == "Reference" && column.References is string target)
                attributes.Add($"References(typeof({referenceType(target)}))");
            if (column.Type == "Text" && column.Length is int length)
                attributes.Add($"MaxLength({length})");
            var type = Types[column.Type!];
            var required = column.Required == true;
            var declared = type == "string" ? (required ? "string" : "string?") : (required ? type : type + "?");
            var initial = type == "string" && required ? " = \"\";" : string.Empty;
            var prefix = attributes.Count > 0 ? $"[{string.Join(", ", attributes)}] " : string.Empty;
            return $"{prefix}public {declared} {column.Name} {{ get; set; }}{initial}";
        }

        /// <summary>The dialog's type of a column's C# type (without Nullable&lt;&gt;; the reverse of Types); null: one the dialog does not offer (an enum, long, double).</summary>
        public static string? TypeOf(Type type) =>
            Types.FirstOrDefault(t => t.Value == ClrName(type)).Key;

        private static string ClrName(Type type) =>
            type == typeof(string) ? "string" : type == typeof(int) ? "int" : type == typeof(decimal) ? "decimal" : type == typeof(DateTime) ? "DateTime"
            : type == typeof(bool) ? "bool" : type == typeof(Guid) ? "Guid" : type.FullName ?? type.Name;
    }
}
