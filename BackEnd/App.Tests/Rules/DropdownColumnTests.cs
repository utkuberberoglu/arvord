using App.Application.Features.Designer;
using App.Application.Features.Engine;
using App.Application.Features.PageDesigner;
using App.Application.Features.Processes;
using App.Domain.Entities;
using App.Sdk;
using CleanApp.API.Extensions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using System.Text.Json;

namespace App.Tests.Rules
{
    /// <summary>
    /// A grid's Dropdown column (2026-12-04; docs/processes/form-and-fields.md, choices-and-values.md "A Dropdown column"): a
    /// record chosen in each row, its Id kept. The form class's row class holds it as a Reference with its read-only Id, as a
    /// top-level Dropdown; the designer writes its choices as a top-level Dropdown's, bound to the column, without a read-only
    /// value (a column has no step modes); the written texts compile together. A row's cell is stored as { id, text }, read back
    /// as the Reference, and taken from a fill; text typed and not chosen is no record.
    /// </summary>
    public sealed class DropdownColumnTests
    {
        private const string LinesId = "3d9a5f44-6b7a-4e8d-9f0a-9b8c7d6e5f43";
        private const string ItemId = "4e0b6a55-7c8b-4f9e-8a1b-0c9d8e7f6a54";
        private const string SupplierId = "5f1c7b66-8d9c-4a0f-9b2c-1d0e9f8a7b65";
        private static readonly Guid ProcessId = Guid.Parse("7c1e5a20-4b6d-4f3a-9e8b-1d2c3b4a5f60");
        private static readonly Guid Lines = Guid.Parse(LinesId), Item = Guid.Parse(ItemId), Supplier = Guid.Parse(SupplierId);
        private static readonly Reference Acme = new(Guid.Parse("1f6b8d24-3c5e-4a7f-9b0d-6e2c4a8f1b93"), "Acme");

        private static TemplateWorkflowField Field(Guid id, string code, string type, int order, Guid? table = null) =>
            new() { Id = id, Templateworkflowid = ProcessId, Code = code, Label = code, Datatype = type, Sortorder = order, Parentfieldid = table };

        private static readonly TemplateWorkflowField[] Fields =
        [
            Field(Lines, "Lines", FieldDataTypes.Table, 0),
            Field(Item, "Item", FieldDataTypes.Text, 0, Lines),
            Field(Supplier, "Supplier", FieldDataTypes.Reference, 1, Lines)
        ];

        private static readonly Dictionary<Guid, TemplateWorkflowField> ById = Fields.ToDictionary(f => f.Id);

        // ---- What the designer writes ----------------------------------------------------------------

        [Fact]
        public void The_row_class_holds_the_column_as_a_record_with_its_id_and_its_choices_are_bound_to_the_column()
        {
            Assert.True(FieldDataTypes.ColumnTypes.Contains(FieldDataTypes.Reference));
            var members = FormCode.Members(Fields);
            Assert.Contains(string.Join("\n",
                $"    [Field(\"{Supplier}\")]",
                "    public Reference? Supplier { get; set; }",
                "    /// <summary>\"Supplier\": the chosen record's Id.</summary>",
                "    public Guid? SupplierId => Supplier?.Id;"), members, StringComparison.Ordinal);

            var file = ProcessCodeNames.Column("Lines", "Supplier");
            Assert.Equal("LinesSupplier", file);
            var names = new ProcessClassNames("App.Processes.Orders", "OrdersProcess", "OrdersFormData", file);
            var choices = DataCode.Picker(names, DataCatalog.Find("User")!, Supplier, "Supplier", ["FirstName", "LastName"], [], "Lines");
            Assert.Contains("/// The choices of \"Supplier\" in each row of \"Lines\": User rows, searched as the person types.", choices, StringComparison.Ordinal);
            Assert.Contains($"[Lookup(\"{Supplier}\")] // the column's Id: \"Supplier\" in \"Lines\"", choices, StringComparison.Ordinal);
            Assert.Contains("LinesSupplierChoices(LookupRequest<OrdersFormData> request)", choices, StringComparison.Ordinal);
            Assert.Contains(".Where(r => !r.IsDeleted)", choices, StringComparison.Ordinal);
            Assert.Contains($".Take({DataCode.ChoicesShown}) // the first {DataCode.ChoicesShown} that match what is typed", choices, StringComparison.Ordinal);
            Assert.DoesNotContain("FieldDefault", choices, StringComparison.Ordinal); // a column has no read-only value
            Assert.Equal("User", LookupCode.Tables(choices)[Supplier]); // what the designer reads back: the table it picks from

            // The form class, the process class and the choices compile together, on App.Sdk alone.
            var form = FormCode.Write(FormCode.NewFile(names.Namespace, names.FormName, "Orders"), names.FormName, members).Text!;
            var process = $"using App.Sdk;\nnamespace {names.Namespace}\n{{\n    [Process(\"{ProcessId}\")]\n"
                + $"    public sealed partial class {names.ClassName} : ProcessDefinition<{names.FormName}> {{ }}\n}}\n";
            Assert.Empty(CompileErrors(form, process, choices));
        }

        // ---- What a row's cell holds (FormValues) ------------------------------------------------------

        [Fact]
        public void A_rows_record_is_stored_read_back_and_filled_and_typed_text_is_no_record()
        {
            var values = FormValues.Parse(null);
            var sent = JsonSerializer.SerializeToElement(new object[]
            {
                new Dictionary<string, object?> { [ItemId] = "Bolt", [SupplierId] = new { id = Acme.Id, text = Acme.Text } },
                new Dictionary<string, object?> { [ItemId] = "Nut", [SupplierId] = "Acme" }
            });

            var errors = values.Accept(new Dictionary<Guid, string> { [Lines] = FieldModes.Editable }, ById, new Dictionary<Guid, JsonElement> { [Lines] = sent });

            // Typed, not chosen: refused by row and column, the rest of the row kept.
            Assert.Equal(new[] { "\"Lines\" row 2: \"Supplier\" must be chosen from the list." }, errors);
            var rows = values.Get(Lines)!.Value;
            Assert.Equal($$"""{"id":"{{Acme.Id:D}}","text":"Acme"}""", rows[0].GetProperty(SupplierId).GetRawText());
            Assert.False(rows[1].TryGetProperty(SupplierId, out _));
            // The code's row class reads it back as the record, its Id beside it.
            var code = new CompiledProcess { FormType = typeof(OrderForm), Fields = new Dictionary<Guid, System.Reflection.PropertyInfo> { [Lines] = typeof(OrderForm).GetProperty(nameof(OrderForm.Lines))! } };
            var lines = ((OrderForm)values.ToForm(code)).Lines!;
            Assert.Equal((Acme, (Guid?)Acme.Id), (lines[0].Supplier, lines[0].SupplierId));
            Assert.Null(lines[1].Supplier);

            // A fill: rows the code gives ([Defaults], a choice's Fill of the grid, a row button's), and one cell (FillColumn).
            Assert.True(values.TrySet(ById[Lines], new List<OrderLine> { new() { Item = "Pen", Supplier = Acme } }, ById));
            Assert.Equal($$$"""[{"{{{ItemId}}}":"Pen","{{{SupplierId}}}":{"id":"{{{Acme.Id:D}}}","text":"Acme"}}]""", values.Get(Lines)!.Value.GetRawText());
            var cell = FormValues.Parse(null);
            Assert.True(cell.TrySet(ById[Supplier], Acme));
            Assert.Equal(Acme.Id, cell.Get(Supplier)!.Value.GetProperty("id").GetGuid());
            Assert.False(FormValues.Parse(null).TrySet(ById[Supplier], "Acme"));
        }

        public sealed class OrderForm
        {
            [Field(LinesId)] public List<OrderLine>? Lines { get; set; }
        }

        public sealed class OrderLine
        {
            [Field(ItemId)] public string? Item { get; set; }
            [Field(DropdownColumnTests.SupplierId)] public Reference? Supplier { get; set; }
            public Guid? SupplierId => Supplier?.Id;
        }

        // The errors of compiling these texts as process code is compiled: on App.Sdk, with the process project's usings.
        private static List<string> CompileErrors(params string[] texts)
        {
            var trees = texts.Select(t => CSharpSyntaxTree.ParseText(t))
                .Append(CSharpSyntaxTree.ParseText("global using global::System; global using global::System.Collections.Generic; global using global::System.Linq;"));
            var references = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!).Split(Path.PathSeparator)
                .Where(p => !Path.GetFileNameWithoutExtension(p).Equals("App.Processes", StringComparison.OrdinalIgnoreCase))
                .Append(typeof(Reference).Assembly.Location)
                .DistinctBy(p => Path.GetFileName(p), StringComparer.OrdinalIgnoreCase)
                .Select(p => (MetadataReference)MetadataReference.CreateFromFile(p));
            var compilation = CSharpCompilation.Create("Written", trees, references,
                new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: NullableContextOptions.Enable));
            return compilation.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error).Select(d => d.ToString()).ToList();
        }
    }
}
